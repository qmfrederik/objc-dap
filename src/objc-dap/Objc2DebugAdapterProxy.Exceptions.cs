using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.Threading;
using Objc.Dap.Protocol;
using Objc.Dap.Runtime;
using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Json.Serialization.Metadata;

namespace Objc.Dap
{
    // Makes Objective-C exceptions understandable to the client.
    //
    // lldb-dap does not know about the exception object, so a stop caused by an exception says very little:
    // - Windows: `Exception 0xe06d7363 encountered at address 0x7ffd0b34817e`, which is the code SEH uses for C++
    //   exceptions, which is how libobjc2 raises Objective-C exceptions (eh_win32_msvc.cc).
    // - Objective-C Throw exception breakpoint: `breakpoint 1.1`.
    // - Linux, uncaught: `signal SIGABRT`, if the process aborts. gnustep-base's uncaught exception handler calls
    //   exit() instead, unless it was built with DEBUG or CRASH_ON_ABORT=YES is set, and then there is no stop at all.
    // The exceptionInfo request has no name or reason either, and the stack starts with the frames of the runtime which
    // raise the exception, which clients show as the place the debuggee stopped, as a disassembly.
    //
    // What this does about it:
    // - A stop caused by an exception or a signal is held back while the proxy looks for the NSException: the first
    //   argument of objc_exception_throw at the throw breakpoint, the exception record libobjc2 raised on Windows (see
    //   Objc2Runtime.TryFindThrownObject), and the callee-saved registers of objc_exception_throw on Linux. If it is
    //   found, the stopped event and the exceptionInfo response are completed with its name and reason. Otherwise they
    //   are passed on unchanged.
    // - The frames of the runtime which raise exceptions are marked as subtle, so clients focus the frame which threw.
    public partial class Objc2DebugAdapterProxy
    {
        private const string ThrowFunctionName = "objc_exception_throw";

        // Enough to look past the frames of the runtime and the C library at the top of the stack.
        private const int ExceptionStackLevels = 64;

        private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(10);

        // The functions that raise an exception, and the ones that follow when nothing handles it. None of them are of
        // any interest when looking for the cause of an exception. glibc's internal names are the ones lldb shows when
        // the debugging symbols of glibc are available.
        private static readonly HashSet<string> ExceptionMachineryFunctions = new HashSet<string>(StringComparer.Ordinal)
        {
            ThrowFunctionName,
            "objc_exception_rethrow",
            "_objc_unexpected_exception",
            "_objc_unhandled_exception_filter",
            "callUncaughtHandler",
            "_NSFoundationUncaughtExceptionHandler",
            "_terminate",
            "RtlRaiseException",
            "RaiseException",
            "KiUserExceptionDispatch",
            "_CxxThrowException",
            "_Unwind_RaiseException",
            "__cxa_throw",
            "abort",
            "__GI_abort",
            "raise",
            "__GI_raise",
            "gsignal",
            "pthread_kill",
            "__pthread_kill",
            "__GI___pthread_kill",
            "__pthread_kill_implementation",
            "__pthread_kill_internal",
        };

        // The answers to the requests which the proxy sent to lldb-dap itself, by sequence number.
        private readonly ConcurrentDictionary<int, TaskCompletionSource<Response>> pendingResponses = new ConcurrentDictionary<int, TaskCompletionSource<Response>>();

        // The exceptions threads are stopped at, by thread ID.
        private readonly ConcurrentDictionary<int, ObjcExceptionStop> exceptionStops = new ConcurrentDictionary<int, ObjcExceptionStop>();

        // The thread of the exceptionInfo requests, by sequence number.
        private readonly ConcurrentDictionary<int, int> exceptionInfoRequests = new ConcurrentDictionary<int, int>();

        private sealed record ObjcExceptionStop(Objc2ExceptionInfo Exception, string StackTrace)
        {
            public string Name => this.Exception.Name ?? this.Exception.ClassName;

            public string Summary => string.IsNullOrEmpty(this.Exception.Reason) ? this.Name : $"{this.Name}: {this.Exception.Reason}";
        }

        // Returns true if the response answered a request of the proxy, and must not be passed on.
        private bool TryCompletePendingResponse(Response response)
        {
            if (!this.pendingResponses.TryRemove(response.RequestSequence, out var pending))
            {
                return false;
            }

            pending.TrySetResult(response);
            return true;
        }

        private void TrackExceptionInfoRequest(ExceptionInfoRequest request)
        {
            if (request.Arguments != null)
            {
                this.exceptionInfoRequests[request.Sequence] = request.Arguments.ThreadId;
            }
        }

        private static bool IsPossibleExceptionStop(StoppedEvent stopped) =>
            stopped.Body.ThreadId != null && stopped.Body.Reason is "exception" or "signal";

        // Holds the event back, and passes it on, completed with the exception if it is found, once that is known.
        private void ResolveExceptionStop(StoppedEvent stopped, byte[] original, AsyncQueue<Message?> target)
        {
            // This runs on the thread which reads the messages of lldb-dap, which must keep running to deliver the
            // answers to the requests below.
            _ = Task.Run(async () =>
            {
                Message? message = null;

                try
                {
                    var stop = await this.TryFindExceptionStopAsync(stopped.Body.ThreadId!.Value);

                    if (stop != null)
                    {
                        this.exceptionStops[stopped.Body.ThreadId!.Value] = stop;
                        stopped.Body.Description = $"Paused on Objective-C exception {stop.Name}";
                        stopped.Body.Text = stop.Summary;
                        message = this.CreateMessage(stopped, DebugAdapterSerializerContext.Default.Event);
                    }
                }
                catch (Exception ex)
                {
                    this.logger.LogWarning(ex, "Could not find the Objective-C exception the debuggee stopped at: {Message}", ex.Message);
                }

                if (message == null)
                {
                    this.exceptionStops.TryRemove(stopped.Body.ThreadId!.Value, out _);

                    var owner = this.memoryPool.Rent(original.Length);
                    var memory = owner.Memory.Slice(0, original.Length);
                    original.CopyTo(memory);
                    message = new Message(owner, memory, stopped.Type, stopped);
                }

                target.Enqueue(message);
            });
        }

        // Returns null if the thread is not stopped at an Objective-C exception.
        private async Task<ObjcExceptionStop?> TryFindExceptionStopAsync(int threadId)
        {
            var stackTrace = await this.SendRequestAsync<StackTraceRequest, StackTraceResponse>(
                new StackTraceRequest()
                {
                    Command = StackTraceRequest.CommandName,
                    Arguments = new StackTraceArguments() { ThreadId = threadId, StartFrame = 0, Levels = ExceptionStackLevels },
                },
                DebugAdapterSerializerContext.Default.StackTraceRequest);

            var frames = stackTrace.Success ? stackTrace.Body?.StackFrames : null;
            var throwIndex = frames == null ? -1 : Array.FindIndex(frames, f => GetFunctionName(f) == ThrowFunctionName);

            if (frames == null || throwIndex < 0)
            {
                this.logger.LogDebug("Thread {ThreadId} is not stopped in {Function}.", threadId, ThrowFunctionName);
                return null;
            }

            var exception = Objc2Object.Null;

            // At the start of objc_exception_throw, which is where the Objective-C Throw breakpoint stops, the
            // exception is the first argument.
            if (throwIndex == 0 && await this.EvaluateAddressAsync("$arg1", frames[0].Id) is nuint argument and not 0)
            {
                exception = this.runtime.ReadObject(argument);
            }

            // Otherwise the exception is being raised (Windows), or the process is aborting because nothing caught it
            // (Linux).
            if (!this.runtime.IsException(exception))
            {
                exception = OperatingSystem.IsWindows()
                    ? await this.TryFindRaisedExceptionAsync(threadId, frames, throwIndex)
                    : await this.TryReadExceptionFromRegistersAsync(frames[throwIndex]);
            }

            var info = this.runtime.TryReadException(exception);
            return info == null ? null : new ObjcExceptionStop(info, FormatStackTrace(frames));
        }

        // On Windows, the exception record which libobjc2 raised is on the stack, between the innermost frame and the
        // caller of objc_exception_throw. $sp is the stack pointer of the frame it is evaluated in.
        private async Task<Objc2Object> TryFindRaisedExceptionAsync(int threadId, StackFrame[] frames, int throwIndex)
        {
            var start = await this.EvaluateAddressAsync("$sp", frames[0].Id);
            var end = throwIndex + 1 < frames.Length ? await this.EvaluateAddressAsync("$sp", frames[throwIndex + 1].Id) : null;
            this.logger.LogDebug("Looking for the thrown object on the stack of thread {ThreadId} between 0x{Start:X} and 0x{End:X}.", threadId, start, end);

            return start != null && end != null && this.runtime.TryFindThrownObject(start.Value, end.Value, out var thrown)
                ? thrown
                : Objc2Object.Null;
        }

        // On Linux, objc_exception_throw still needs the thrown object once the unwinder returns, to pass it to the
        // uncaught exception handler, so it keeps it in a callee-saved register, which lldb recovers for its frame.
        // Which one depends on how libobjc2 was compiled, so all of them are tried.
        private async Task<Objc2Object> TryReadExceptionFromRegistersAsync(StackFrame throwFrame)
        {
            foreach (var register in CalleeSavedRegisters)
            {
                if (await this.EvaluateAddressAsync($"${register}", throwFrame.Id) is nuint value
                    && this.runtime.TryReadExceptionObject(value) is Objc2Object exception)
                {
                    return exception;
                }
            }

            return Objc2Object.Null;
        }

        // The registers which a function keeps across the calls it makes, in the System V AMD64 ABI. Only amd64 is
        // supported for now; other architectures need their own list, e.g. x19 to x28 on arm64 (AAPCS64).
        private static readonly string[] CalleeSavedRegisters = ["rbx", "rbp", "r12", "r13", "r14", "r15"];

        // Returns null if the expression is not a number.
        private async Task<nuint?> EvaluateAddressAsync(string expression, int frameId)
        {
            var response = await this.SendRequestAsync<EvaluateRequest, EvaluateResponse>(
                new EvaluateRequest()
                {
                    Command = EvaluateRequest.CommandName,
                    Arguments = new EvaluateArguments()
                    {
                        Expression = expression,
                        FrameId = frameId,
                        Context = EvaluateArguments.WatchContext,
                    },
                },
                DebugAdapterSerializerContext.Default.EvaluateRequest);

            var result = response.Success ? response.Body?.Result.Trim() : null;

            if (string.IsNullOrEmpty(result))
            {
                return null;
            }

            var parsed = result.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
                ? ulong.TryParse(result.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var hexadecimal) ? hexadecimal : (ulong?)null
                : ulong.TryParse(result, NumberStyles.None, CultureInfo.InvariantCulture, out var decimalValue) ? decimalValue : (ulong?)null;

            return parsed is ulong value ? (nuint)value : null;
        }

        private async Task<TResponse> SendRequestAsync<TRequest, TResponse>(TRequest request, JsonTypeInfo<TRequest> jsonTypeInfo)
            where TRequest : Request
            where TResponse : Response
        {
            request.Sequence = Interlocked.Increment(ref this.sequence);

            var pending = new TaskCompletionSource<Response>(TaskCreationOptions.RunContinuationsAsynchronously);
            this.pendingResponses[request.Sequence] = pending;

            try
            {
                this.ServerQueue.Enqueue(this.CreateMessage(request, jsonTypeInfo));
                var response = await pending.Task.WaitAsync(ProbeTimeout);

                return response as TResponse
                    ?? throw new InvalidOperationException($"The response to the {request.Command} request is not what was expected.");
            }
            finally
            {
                this.pendingResponses.TryRemove(request.Sequence, out _);
            }
        }

        // Without the module, which lldb-dap may put in front of it.
        private static string GetFunctionName(StackFrame frame)
        {
            var name = frame.Name;
            return name.Substring(name.LastIndexOf('`') + 1);
        }

        private static bool IsExceptionMachinery(StackFrame frame) => ExceptionMachineryFunctions.Contains(GetFunctionName(frame));

        private static string FormatStackTrace(StackFrame[] frames)
        {
            var stackTrace = new StringBuilder();

            foreach (var frame in frames.Where(f => !IsExceptionMachinery(f)))
            {
                stackTrace.Append("   at ").Append(GetFunctionName(frame));

                // Frames without source have the module and the symbol where the path would be.
                if (frame.Source?.Path is { Length: > 0 } path && !path.Contains('`'))
                {
                    stackTrace.Append(" in ").Append(path).Append(':').Append(frame.Line.ToString(CultureInfo.InvariantCulture));
                }

                stackTrace.AppendLine();
            }

            return stackTrace.ToString();
        }

        // Returns true if a frame was marked.
        private static bool MarkExceptionMachinery(StackTraceResponse response)
        {
            var marked = false;

            foreach (var frame in response.Body?.StackFrames ?? [])
            {
                if (!IsExceptionMachinery(frame))
                {
                    continue;
                }

                frame.PresentationHint = StackFrame.SubtleHint;

                if (frame.Source != null)
                {
                    frame.Source.PresentationHint = Source.DeemphasizeHint;
                }

                marked = true;
            }

            return marked;
        }

        // Returns true if the response was completed with the exception the thread is stopped at.
        private bool TryDescribeException(ExceptionInfoResponse response)
        {
            if (!this.exceptionInfoRequests.TryRemove(response.RequestSequence, out var threadId)
                || !response.Success
                || response.Body == null
                || !this.exceptionStops.TryGetValue(threadId, out var stop))
            {
                return false;
            }

            response.Body.ExceptionId = stop.Name;
            response.Body.Description = stop.Exception.Reason;
            response.Body.Details = new ExceptionDetails()
            {
                Message = stop.Exception.Reason,
                TypeName = stop.Exception.ClassName,
                StackTrace = stop.StackTrace,
            };

            return true;
        }
    }
}
