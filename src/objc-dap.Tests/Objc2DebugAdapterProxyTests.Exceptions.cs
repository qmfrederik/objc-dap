using Microsoft.VisualStudio.Shared.VSCodeDebugProtocol.Messages;
using Newtonsoft.Json;
using Objc.Dap;
using System.Text.RegularExpressions;

namespace ObjcDap.Tests
{
    // How Objective-C exceptions are reported. This is what the native lldb-dap of macOS (Apple's LLDB) does, which is
    // the behavior to match for GNUstep. These are conformance tests: they only run on macOS, against the native
    // lldb-dap without objc-dap in between, and are opt-in with --filter-trait "Category=MacOSConformance".
    //
    // Not asserted, because they change from run to run or with the layout of the source file: addresses, thread IDs and
    // line numbers.
    public partial class Objc2DebugAdapterProxyTests
    {
        private const string ThrowsExceptionSource = "SimpleTarget_ThrowsException.m";

        // lldb prints the exception object it found, with the reason of the exception but not its name.
        private static readonly Regex ExceptionMessage = new Regex(@"^\(NSException \*\) exception = 0x[0-9a-f]+ ""Something went wrong""\n$");

        [MacOSFact]
        [MacOSConformance]
        public async Task SimpleTarget_UncaughtException_StopsAtSigabrt()
        {
            using (var client = new DapClient<DebugAdapterProxy>(outputHelper, useNativeLldbDap: true))
            {
                var task = client.RunAsync(TestContext.Current.CancellationToken);

                // Nothing catches the exception, and no exception breakpoint is set: Foundation prints the exception
                // and the process aborts.
                var stopped = await client.LaunchProgramAndRunToExceptionAsync(
                    program: "SimpleTarget_ThrowsException",
                    programArgs: null,
                    exceptionFilters: [],
                    cancellationToken: TestContext.Current.CancellationToken);

                var exceptionInfo = GetExceptionInfo(client, stopped);

                // The stop is reported as an exception, not as a signal, and says nothing about the exception.
                Assert.Equal(StoppedEvent.ReasonValue.Exception, stopped.Reason);
                Assert.Equal("signal SIGABRT", stopped.Description);
                Assert.Null(stopped.Text);
                Assert.True(stopped.AllThreadsStopped);

                Assert.Equal("signal", exceptionInfo.ExceptionId);
                Assert.Equal("signal SIGABRT", exceptionInfo.Description);
                Assert.Equal(ExceptionBreakMode.Always, exceptionInfo.BreakMode);

                // Unlike for the Objective-C Throw breakpoint, lldb does find the NSException: it adds the throw-time
                // stack, as text. The name of the exception is not part of it.
                Assert.Matches(ExceptionMessage, exceptionInfo.Details.Message);
                Assert.Null(exceptionInfo.Details.TypeName);
                Assert.NotNull(exceptionInfo.Details.StackTrace);
                Assert.Contains("libobjc.A.dylib`objc_exception_throw", exceptionInfo.Details.StackTrace);
                Assert.Matches($@"SimpleTarget_ThrowsException`ThrowException at {Regex.Escape(ThrowsExceptionSource)}:\d+:\d+", exceptionInfo.Details.StackTrace);
                Assert.Matches($@"SimpleTarget_ThrowsException`main\(.*\) at {Regex.Escape(ThrowsExceptionSource)}:\d+:\d+", exceptionInfo.Details.StackTrace);
                Assert.DoesNotContain("MyException", exceptionInfo.Details.StackTrace);

                client.Host.SendRequestSync(new DisconnectRequest());

                await task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            }
        }

        [MacOSFact]
        [MacOSConformance]
        public async Task SimpleTarget_ObjcThrowBreakpoint_StopsAtObjcExceptionThrow()
        {
            using (var client = new DapClient<DebugAdapterProxy>(outputHelper, useNativeLldbDap: true))
            {
                var task = client.RunAsync(TestContext.Current.CancellationToken);

                // The program catches the exception, so it only stops because of the Objective-C Throw breakpoint.
                var stopped = await client.LaunchProgramAndRunToExceptionAsync(
                    program: "SimpleTarget_ThrowsException",
                    programArgs: ["caught"],
                    exceptionFilters: ["objc_throw"],
                    cancellationToken: TestContext.Current.CancellationToken);

                var exceptionInfo = GetExceptionInfo(client, stopped);

                Assert.Equal(StoppedEvent.ReasonValue.Exception, stopped.Reason);
                Assert.Equal("Objective-C Throw", stopped.Description);
                Assert.Null(stopped.Text);
                Assert.True(stopped.AllThreadsStopped);

                // The exception ID is the filter, not the name of the exception.
                Assert.Equal("objc_throw", exceptionInfo.ExceptionId);
                Assert.Equal("Objective-C Throw", exceptionInfo.Description);
                Assert.Equal(ExceptionBreakMode.Always, exceptionInfo.BreakMode);

                // lldb finds the NSException, but there is no stack trace and no type name.
                Assert.Matches(ExceptionMessage, exceptionInfo.Details.Message);
                Assert.Null(exceptionInfo.Details.TypeName);
                Assert.Null(exceptionInfo.Details.StackTrace);
                Assert.DoesNotContain("MyException", JsonConvert.SerializeObject(exceptionInfo));

                client.Host.SendRequestSync(new DisconnectRequest());

                await task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            }
        }

        private static ExceptionInfoResponse GetExceptionInfo(DapClient<DebugAdapterProxy> client, StoppedEvent stopped)
        {
            Assert.NotNull(stopped.ThreadId);

            return client.Host.SendRequestSync(new ExceptionInfoRequest() { ThreadId = stopped.ThreadId!.Value });
        }
    }
}
