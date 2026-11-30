using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.Shared.VSCodeDebugProtocol;
using Microsoft.VisualStudio.Shared.VSCodeDebugProtocol.Messages;
using Nerdbank.Streams;
using Objc.Dap;
using Objc.Dap.Runtime;
using System.Diagnostics;
using System.IO.Abstractions;
using System.Text;
using Variable = Microsoft.VisualStudio.Shared.VSCodeDebugProtocol.Messages.Variable;
namespace ObjcDap.Tests
{
    internal class DapClient<T> : IDisposable
        where T: DebugAdapterProxy
    {
        private readonly ITestOutputHelper outputHelper;
        private readonly MonitoringStream clientStream;
        private readonly MonitoringStream clientOutputStream;
        private readonly Stream? serverStream;
        private readonly MonitoringStream? errorStream;
        private readonly DebugProtocolHost host;
        private readonly ServiceProvider? provider;
        private readonly Process? nativeProcess;

        public DapClient(ITestOutputHelper testOutputHelper, bool useNativeLldbDap = false)
        {
            this.outputHelper = testOutputHelper;

            if (useNativeLldbDap)
            {
                var path = Environment.GetEnvironmentVariable("LLDB_DAP_PATH")
                    ?? throw new InvalidOperationException("Set LLDB_DAP_PATH to the native lldb-dap executable.");
                this.nativeProcess = Process.Start(new ProcessStartInfo(path)
                {
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                }) ?? throw new InvalidOperationException($"Could not start {path}.");
                this.nativeProcess.ErrorDataReceived += (_, e) =>
                {
                    if (e.Data is not null)
                    {
                        this.outputHelper.WriteLine("[DAP Error] " + e.Data);
                    }
                };
                this.nativeProcess.BeginErrorReadLine();
                this.clientStream = new MonitoringStream(this.nativeProcess.StandardOutput.BaseStream);
                this.clientOutputStream = new MonitoringStream(this.nativeProcess.StandardInput.BaseStream);
            }
            else
            {
                (var rawClientStream, this.serverStream) = FullDuplexStream.CreatePair();
                this.clientStream = new MonitoringStream(rawClientStream);
                this.clientOutputStream = this.clientStream;
                this.errorStream = new MonitoringStream(Stream.Null);
            }

            this.clientStream.DidReadAny += (sender, e) =>
            {
                Debug.WriteLine("[DAP Input] " + Encoding.UTF8.GetString(e));
                this.outputHelper.WriteLine("[DAP Input] " + Encoding.UTF8.GetString(e));
            };

            this.clientOutputStream.DidWriteAny += (sender, e) =>
            {
                Debug.WriteLine("[DAP Output] " + Encoding.UTF8.GetString(e));
                this.outputHelper.WriteLine("[DAP Output] " + Encoding.UTF8.GetString(e));
            };

            this.host = new DebugProtocolHost(this.clientOutputStream, this.clientStream, registerStandardHandlers: false);

            if (this.nativeProcess is not null)
            {
                return;
            }

            this.errorStream!.DidWriteAny += (sender, e) =>
            {
                Debug.WriteLine("[DAP Error] " + Encoding.UTF8.GetString(e));
                this.outputHelper.WriteLine("[DAP Error] " + Encoding.UTF8.GetString(e));
            };

            var services = new ServiceCollection();
            services.AddLogging(s => s.AddXUnit(this.outputHelper));
            services.AddSingleton<DebugAdapterProxy, T>();
            services.AddSingleton<IProcessLauncher, SystemProcessLauncher>();
            services.AddSingleton<Objc2Runtime>();
            services.AddSingleton<VariableReferenceStore>();
            services.AddSingleton(ProcessMemoryReader.Create());
            services.AddSingleton<LldbDapLocator>();
            services.AddSingleton(new LldbDapLocatorOptions()
            {
                LldbDapPathEnvironmentVariable = Environment.GetEnvironmentVariable("LLDB_DAP_PATH"),
            });
            services.AddSingleton<LldbDapOptions>(sp => sp.GetRequiredService<LldbDapLocator>().Locate());
            services.AddSingleton<IFileSystem, FileSystem>();
            services.AddSingleton<PortableExecutableImportsReader>();
            services.AddSingleton<PythonLocator>();
            services.AddSingleton(new DebugAdapterOptions()
            {
                Input = this.serverStream!,
                Output = this.serverStream!,
                Error = this.errorStream,
            });

            this.provider = services.BuildServiceProvider();

            this.Proxy = this.provider.GetRequiredService<DebugAdapterProxy>();
        }

        public DebugAdapterProxy? Proxy { get; private set; }
        public DebugProtocolHost Host => this.host;

        public Task RunAsync(CancellationToken cancellationToken)
        {
            if (this.nativeProcess is not null)
            {
                this.host.Run();
                return this.WaitForNativeLldbAsync(cancellationToken);
            }

            var task =
                this.Proxy!.RunAsync(cancellationToken)
                .ContinueWith(_ =>
                {
                    this.clientStream.Dispose();
                    host.Stop();
                },
                cancellationToken);
            host.Run();

            return task;
        }

        private async Task WaitForNativeLldbAsync(CancellationToken cancellationToken)
        {
            try
            {
                await this.nativeProcess!.WaitForExitAsync(cancellationToken);
                if (this.nativeProcess.ExitCode != 0)
                {
                    throw new InvalidOperationException($"Native lldb-dap exited with code {this.nativeProcess.ExitCode}.");
                }
            }
            finally
            {
                this.host.Stop();
            }
        }

        public Task<TEvent> WaitForEventAsync<TEvent>()
            where TEvent : DebugEvent, new()
        {
            TaskCompletionSource<TEvent> eventReceived =
                    new TaskCompletionSource<TEvent>(
                        TaskCreationOptions.RunContinuationsAsynchronously);

            this.Host.RegisterEventType<TEvent>(e =>
            {
                eventReceived.SetResult(e);
            }); 

            return eventReceived.Task;
        }

        public Task<StoppedEvent> LaunchProgramAndRunToBreakpointAsync(string program, string file, int line, CancellationToken cancellationToken)
            => this.LaunchProgramAndRunToBreakpointAsync(program, file, line, null, cancellationToken);

        public async Task<StoppedEvent> LaunchProgramAndRunToBreakpointAsync(string program, string file, int line, IReadOnlyList<string>? programArgs, CancellationToken cancellationToken)
        {
            var initializeResponse = this.Host.SendRequestSync(
                new InitializeRequest()
                {
                    AdapterID = "objc-dap",
                    LinesStartAt1 = true,
                    ColumnsStartAt1 = true,
                    PathFormat = InitializeArguments.PathFormatValue.Path,
                });

            // Launch the debugger.
            var initialized = this.WaitForEventAsync<InitializedEvent>();

            this.Host.SendRequest(
                new ObjcLaunchRequest()
                {
                    Args = {
                        Program = TestAssets.GetTargetPath(program),
                        ProgramArgs = programArgs,
                        StopOnEntry = false,
                        // Don't disable ASLR. Disabling it requires the
                        // personality() syscall, which is blocked in the default Docker seccomp profile.
                        DisableAslr = false,
                        // Prevents lldb from blocking on debuginfod lookups when the server is unreachable.
                        InitCommands = OperatingSystem.IsLinux() ? new[] { "settings clear plugin.symbol-locator.debuginfod.server-urls" } : null,
                    }
                },
                (a) => { },
                cancellationToken: TestContext.Current.CancellationToken);

            await initialized.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
            var breakpointResponse = this.Host.SendRequestSync(
                new SetBreakpointsRequest()
                {
                    Source = new Source()
                    {
                        Path = TestAssets.GetSourcePath(file),
                    },
                    Breakpoints = new List<SourceBreakpoint>()
                    {
                            new SourceBreakpoint() { Line = line },
                    }
                });

            // Send the configuration done request and wait for the program to stop at the breakpoint.
            var stopped = this.WaitForEventAsync<StoppedEvent>();

            this.Host.SendRequestSync(new ConfigurationDoneRequest());

            var stoppedDetails = await stopped.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            return stoppedDetails;
        }

        public async Task<List<Variable>> GetStackVariablesAsync(int threadId, CancellationToken cancellationToken)
        {
            var stackTraceResponse = this.Host.SendRequestSync(
                new StackTraceRequest()
                {
                    ThreadId = threadId,
                });

            var scopesResponse = this.Host.SendRequestSync(
                new ScopesRequest()
                {
                    FrameId = stackTraceResponse.StackFrames[0].Id,
                });

            var variablesResponse = this.Host.SendRequestSync(
                new VariablesRequest()
                {
                    VariablesReference = scopesResponse.Scopes[0].VariablesReference,
                });

            return variablesResponse.Variables;
        }

        public void Dispose()
        {
            if (this.nativeProcess is not null && !this.nativeProcess.HasExited)
            {
                this.nativeProcess.Kill(entireProcessTree: true);
            }

            this.errorStream?.Dispose();
            this.serverStream?.Dispose();
            this.clientStream.Dispose();
            if (this.clientOutputStream != this.clientStream)
            {
                this.clientOutputStream.Dispose();
            }
            this.provider?.Dispose();
            this.nativeProcess?.Dispose();
        }
    }
}
