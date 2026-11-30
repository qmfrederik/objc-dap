using Microsoft.VisualStudio.Shared.VSCodeDebugProtocol.Messages;
using Objc.Dap;

namespace ObjcDap.Tests
{
    // How Objective-C exceptions are reported.
    //
    // These are conformance tests, which run on every platform. On Windows and Linux they run through objc-dap, and on
    // macOS against the native lldb-dap (Apple's LLDB), without objc-dap in between. All of them share
    // AssertExceptionIsDiagnosable: the part of the behavior which lets the user diagnose what happened, and which the
    // DAP specification asks for. objc-dap may report more than lldb-dap, but never less, and its tests also assert that.
    //
    // Not asserted, because they change from run to run or with the layout of the source file: addresses, thread IDs and
    // line numbers.
    public partial class Objc2DebugAdapterProxyTests
    {
        private const string ThrowsExceptionSource = "SimpleTarget_ThrowsException.m";

        [Fact]
        [Conformance]
        public async Task SimpleTarget_ThrowsException_UnhandledExceptionIsDescribed()
        {
            // Nothing catches the exception, and no exception breakpoint is set: lldb stops because the exception
            // was raised (Windows) or the program aborted (Linux, macOS). The target links GNUstep on every platform,
            // whose uncaught exception handler only aborts, instead of calling exit(), with CRASH_ON_ABORT.
            await RunExceptionScenarioAsync(
                programArgs: null,
                exceptionFilters: [],
                environment: ["CRASH_ON_ABORT=YES"],
                lldbDapAddsStackTrace: true);
        }

        [Fact]
        [Conformance]
        public async Task SimpleTarget_ThrowsException_ThrownExceptionIsDescribed()
        {
            // The program catches the exception, so it only stops because of the Objective-C Throw breakpoint. lldb-dap
            // does not add the stack of the throw to this stop.
            await RunExceptionScenarioAsync(
                programArgs: ["caught"],
                exceptionFilters: ["objc_throw"],
                environment: null,
                lldbDapAddsStackTrace: false);
        }

        private async Task RunExceptionScenarioAsync(IReadOnlyList<string>? programArgs, IReadOnlyList<string> exceptionFilters, IReadOnlyList<string>? environment, bool lldbDapAddsStackTrace)
        {
            if (OperatingSystem.IsMacOS())
            {
                using (var client = new DapClient<DebugAdapterProxy>(outputHelper, useNativeLldbDap: true))
                {
                    await RunExceptionScenarioAsync(client, programArgs, exceptionFilters, environment, expectStackTrace: lldbDapAddsStackTrace, isObjcDap: false);
                }
            }
            else
            {
                using (var client = new DapClient<Objc2DebugAdapterProxy>(outputHelper))
                {
                    await RunExceptionScenarioAsync(client, programArgs, exceptionFilters, environment, expectStackTrace: true, isObjcDap: true);
                }
            }
        }

        private static async Task RunExceptionScenarioAsync<T>(DapClient<T> client, IReadOnlyList<string>? programArgs, IReadOnlyList<string> exceptionFilters, IReadOnlyList<string>? environment, bool expectStackTrace, bool isObjcDap)
            where T : DebugAdapterProxy
        {
            var task = client.RunAsync(TestContext.Current.CancellationToken);

            var stopped = await client.LaunchProgramAndRunToExceptionAsync(
                program: "SimpleTarget_ThrowsException",
                programArgs: programArgs,
                exceptionFilters: exceptionFilters,
                environment: environment,
                cancellationToken: TestContext.Current.CancellationToken);

            var exceptionInfo = AssertExceptionIsDiagnosable(client, stopped, expectStackTrace);

            if (isObjcDap)
            {
                AssertIsMyException(client, stopped, exceptionInfo);
            }

            client.Host.SendRequestSync(new DisconnectRequest());

            await task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        }

        // What the user needs to diagnose the exception, whichever debug adapter reports it. The exception name is not
        // part of it: lldb-dap does not report it.
        private static ExceptionInfoResponse AssertExceptionIsDiagnosable<T>(DapClient<T> client, StoppedEvent stopped, bool expectStackTrace)
            where T : DebugAdapterProxy
        {
            Assert.Equal(StoppedEvent.ReasonValue.Exception, stopped.Reason);
            Assert.True(stopped.AllThreadsStopped);
            Assert.NotNull(stopped.ThreadId);

            var exceptionInfo = client.Host.SendRequestSync(new ExceptionInfoRequest() { ThreadId = stopped.ThreadId!.Value });

            Assert.False(string.IsNullOrEmpty(exceptionInfo.ExceptionId));
            Assert.Equal(ExceptionBreakMode.Always, exceptionInfo.BreakMode);

            // The reason of the exception. lldb-dap wraps it in the output of the expression which found the exception.
            Assert.Contains("Something went wrong", exceptionInfo.Details.Message);

            if (expectStackTrace)
            {
                // The stack where the exception was thrown, which has the function and the source of the program.
                Assert.Contains("ThrowException", exceptionInfo.Details.StackTrace);
                Assert.Contains(ThrowsExceptionSource, exceptionInfo.Details.StackTrace);
            }

            return exceptionInfo;
        }

        // What objc-dap adds to lldb-dap: it names the exception, and keeps the frames of the runtime out of the way.
        private static void AssertIsMyException<T>(DapClient<T> client, StoppedEvent stopped, ExceptionInfoResponse exceptionInfo)
            where T : DebugAdapterProxy
        {
            Assert.Equal("MyException: Something went wrong", stopped.Text);
            Assert.Contains("MyException", stopped.Description);

            Assert.Equal("MyException", exceptionInfo.ExceptionId);
            Assert.Equal("Something went wrong", exceptionInfo.Description);
            Assert.Equal("Something went wrong", exceptionInfo.Details.Message);
            Assert.Equal("NSException", exceptionInfo.Details.TypeName);
            Assert.DoesNotContain("objc_exception_throw", exceptionInfo.Details.StackTrace);

            // The frames of the runtime which raise the exception are not where the user wants to look.
            var frames = client.Host.SendRequestSync(new StackTraceRequest() { ThreadId = stopped.ThreadId!.Value }).StackFrames;
            var throwFrame = Assert.Single(frames, f => f.Name.EndsWith("objc_exception_throw"));
            Assert.Equal(StackFrame.PresentationHintValue.Subtle, throwFrame.PresentationHint);
            Assert.Equal(Source.PresentationHintValue.Deemphasize, throwFrame.Source?.PresentationHint);

            var userFrame = Assert.Single(frames, f => f.Name == "ThrowException");
            Assert.NotEqual(StackFrame.PresentationHintValue.Subtle, userFrame.PresentationHint);
            Assert.True(frames.ToList().IndexOf(throwFrame) < frames.ToList().IndexOf(userFrame));
        }
    }
}
