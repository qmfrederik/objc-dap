using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.VisualStudio.Shared.VSCodeDebugProtocol.Messages;
using Moq;
using Objc.Dap;
using System.ComponentModel;
using System.Diagnostics;
using System.IO.Pipelines;
using System.Text.Json;

namespace ObjcDap.Tests
{
    public class DebugAdapterProxyTests
    {
        private readonly ITestOutputHelper outputHelper;

        public DebugAdapterProxyTests(ITestOutputHelper outputHelper)
        {
            this.outputHelper = outputHelper ?? throw new ArgumentNullException(nameof(outputHelper));
        }

        [Fact]
        public async Task Connect_InvalidPath_Fails()
        {
            var services = new ServiceCollection();
            services.AddLogging(s => s.AddXUnit(this.outputHelper));
            services.AddSingleton<IProcessLauncher, SystemProcessLauncher>();
            services.AddSingleton<DebugAdapterProxy>();
            services.AddSingleton(new DebugAdapterOptions()
            {
                Input = Stream.Null,
                Output = Stream.Null,
                Error = Stream.Null,
            });
            services.AddSingleton(new LldbDapOptions()
            {
                LldbDapPath = new FileInfo("C:\\InvalidPath\\invalid-executable.exe"),
            });
            using var provider = services.BuildServiceProvider();
            var proxy = provider.GetRequiredService<DebugAdapterProxy>();

            await Assert.ThrowsAsync<Win32Exception>(() => proxy.RunAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task StartFails_IsLogged()
        {
            var launcher = new Mock<IProcessLauncher>();
            launcher
                .Setup(l => l.Start(It.IsAny<ProcessStartInfo>()))
                .Throws(new Win32Exception("The system cannot find the file specified."));

            var logger = new FakeLogger<DebugAdapterProxy>();
            var proxy = CreateProxy(launcher.Object, Stream.Null, logger);

            await Assert.ThrowsAsync<Win32Exception>(() => proxy.RunAsync(TestContext.Current.CancellationToken));

            Assert.Contains(
                logger.Collector.GetSnapshot(),
                e => e.Level == LogLevel.Error && e.Exception is Win32Exception && e.Message.Contains("Failed to start") && e.Message.Contains(FakeLldbDap.FullName));
        }

        [Fact]
        public async Task Start_LogsToolPathsAndVersions()
        {
            var launcher = new Mock<IProcessLauncher>();
            launcher.Setup(l => l.Start(It.IsAny<ProcessStartInfo>())).Returns(new FakeProcess());

            var logger = new FakeLogger<DebugAdapterProxy>();

            // A client which has gone away, which makes the proxy stop lldb-dap.
            var proxy = CreateProxy(launcher.Object, Stream.Null, logger, FakePython3);

            await proxy.RunAsync(TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

            var messages = logger.Collector.GetSnapshot().Select(e => e.Message).ToList();
            Assert.Contains(messages, m => m.Contains(FakeLldbDap.FullName) && m.Contains("(version "));
            Assert.Contains(messages, m => m.Contains(FakePython3.FullName) && m.Contains("(version "));
        }

        [Fact]
        public async Task Start_MissingTool_IsLoggedBeforeLaunch()
        {
            var launcher = new Mock<IProcessLauncher>();
            launcher
                .Setup(l => l.Start(It.IsAny<ProcessStartInfo>()))
                .Throws(new Win32Exception("The system cannot find the file specified."));

            var logger = new FakeLogger<DebugAdapterProxy>();
            var proxy = CreateProxy(launcher.Object, Stream.Null, logger, new FileInfo("python3-missing.dll"), new FileInfo("lldb-dap-missing"));

            await Assert.ThrowsAsync<Win32Exception>(() => proxy.RunAsync(TestContext.Current.CancellationToken));

            var records = logger.Collector.GetSnapshot();
            Assert.Collection(
                records,
                r =>
                {
                    Assert.Equal(LogLevel.Information, r.Level);
                    Assert.Contains("objc-dap version", r.Message);
                },
                r =>
                {
                    Assert.Equal(LogLevel.Warning, r.Level);
                    Assert.Contains("lldb-dap at", r.Message);
                    Assert.Contains("lldb-dap-missing", r.Message);
                },
                r =>
                {
                    Assert.Equal(LogLevel.Warning, r.Level);
                    Assert.Contains("python3-missing.dll", r.Message);
                },
                r => Assert.Equal(LogLevel.Error, r.Level));
        }

        [Fact]
        public async Task Start_WithoutPython_LogsPythonNotFound()
        {
            var launcher = new Mock<IProcessLauncher>();
            launcher.Setup(l => l.Start(It.IsAny<ProcessStartInfo>())).Returns(new FakeProcess());

            var logger = new FakeLogger<DebugAdapterProxy>();
            var proxy = CreateProxy(launcher.Object, Stream.Null, logger, withPython3: false);

            await proxy.RunAsync(TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

            Assert.Contains(logger.Collector.GetSnapshot(), e => e.Message.Contains("Python 3 library not found"));
        }

        [Theory]
        [InlineData(0, LogLevel.Information)]
        [InlineData(3, LogLevel.Warning)]
        public async Task LldbDapExits_IsLogged(int exitCode, LogLevel expectedLevel)
        {
            var process = new FakeProcess();
            var launcher = new Mock<IProcessLauncher>();
            launcher.Setup(l => l.Start(It.IsAny<ProcessStartInfo>())).Returns(process);

            var logger = new FakeLogger<DebugAdapterProxy>();

            // A client which sends the Initialize request, and never goes away.
            var (client, server) = Nerdbank.Streams.FullDuplexStream.CreatePair();
            var proxy = CreateProxy(launcher.Object, server, logger);

            var run = proxy.RunAsync(TestContext.Current.CancellationToken);
            await DebugAdapterProxyHandshakeTests.WriteMessageAsync(client, DebugAdapterProxyHandshakeTests.InitializeRequest);

            // lldb-dap exits after the handshake. When it exits before that, the client gets an error response instead.
            await process.WriteOutputAsync(DebugAdapterProxyHandshakeTests.InitializeResponse);
            process.Exit(exitCode);
            await run.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

            Assert.Contains(logger.Collector.GetSnapshot(), e => e.Level == expectedLevel && e.Message.Contains($"lldb-dap exited with exit code {exitCode}"));
        }

        [Fact]
        public async Task LldbDapStoppedByProxy_IsLogged()
        {
            var process = new FakeProcess();
            var launcher = new Mock<IProcessLauncher>();
            launcher.Setup(l => l.Start(It.IsAny<ProcessStartInfo>())).Returns(process);

            var logger = new FakeLogger<DebugAdapterProxy>();

            // A client which has gone away, which makes the proxy stop lldb-dap.
            var proxy = CreateProxy(launcher.Object, Stream.Null, logger);

            await proxy.RunAsync(TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

            Assert.Contains(logger.Collector.GetSnapshot(), e => e.Message.Contains("lldb-dap exited with exit code"));
        }

        [Fact]
        public async Task MessageWhichCannotBeProcessed_IsLogged()
        {
            var process = new FakeProcess();
            var launcher = new Mock<IProcessLauncher>();
            launcher.Setup(l => l.Start(It.IsAny<ProcessStartInfo>())).Returns(process);

            var logger = new FakeLogger<DebugAdapterProxy>();

            var (client, server) = Nerdbank.Streams.FullDuplexStream.CreatePair();
            var proxy = CreateProxy(launcher.Object, server, logger, output: server);

            var run = proxy.RunAsync(TestContext.Current.CancellationToken);
            await DebugAdapterProxyHandshakeTests.WriteMessageAsync(client, DebugAdapterProxyHandshakeTests.InitializeRequest);
            await process.WriteOutputAsync(DebugAdapterProxyHandshakeTests.InitializeResponse);

            // Once the response is relayed, the handshake is done and the proxy loop is running.
            await DebugAdapterProxyHandshakeTests.ReadMessageAsync(client);

            // The success of a response must be a boolean.
            await process.WriteOutputAsync("""{"type":"response","command":"evaluate","request_seq":2,"seq":2,"success":"not a boolean"}""");

            await Assert.ThrowsAsync<JsonException>(() => run.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));

            Assert.Contains(
                logger.Collector.GetSnapshot(),
                e => e.Level == LogLevel.Error && e.Message.Contains("Failed to process the") && e.Message.Contains("evaluate"));
        }

        // The version of a file can only be read from files which exist, so use files which do.
        private static readonly FileInfo FakeLldbDap = new FileInfo(Environment.ProcessPath!);
        private static readonly FileInfo FakePython3 = new FileInfo(typeof(DebugAdapterProxyTests).Assembly.Location);

        private static DebugAdapterProxy CreateProxy(IProcessLauncher launcher, Stream input, ILogger<DebugAdapterProxy> logger, FileInfo? python3Library = null, FileInfo? lldbDapPath = null, bool withPython3 = true, Stream? output = null)
            => new DebugAdapterProxy(
                new LldbDapOptions()
                {
                    LldbDapPath = lldbDapPath ?? FakeLldbDap,
                    Python3RuntimePath = withPython3 ? python3Library ?? FakePython3 : null,
                },
                new DebugAdapterOptions()
                {
                    Input = input,
                    Output = output ?? Stream.Null,
                    Error = Stream.Null,
                },
                launcher,
                logger);

        /// <summary>
        /// Tests a simple start/stop loop of the debug adapter.  Requires LLDB.
        /// </summary>
        /// <returns></returns>
        [Fact]
        public async Task ConnectAndDisconnect_Works()
        {
            using (var client = new DapClient<DebugAdapterProxy>(this.outputHelper))
            {
                var task = client.RunAsync(TestContext.Current.CancellationToken);

                var initializeResponse = client.Host.SendRequestSync(
                    new InitializeRequest()
                    {
                        AdapterID = "objc-dap",
                        LinesStartAt1 = true,
                        ColumnsStartAt1 = true,
                        PathFormat = InitializeArguments.PathFormatValue.Path,
                    });

                client.Host.SendRequestSync(
                    new DisconnectRequest()
                    {
                    });

                await task.WaitAsync(TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken);
            }
        }

        [Fact]
        public async Task SimpleTarget_CanReadVariables()
        {
            using (var client = new DapClient<DebugAdapterProxy>(this.outputHelper))
            {
                var task = client.RunAsync(TestContext.Current.CancellationToken);
                var stoppedDetails = await client.LaunchProgramAndRunToBreakpointAsync(
                    program: "target",
                    file: "target.m",
                    line: 8,
                    cancellationToken: TestContext.Current.CancellationToken);

                var variables = await client.GetStackVariablesAsync(stoppedDetails.ThreadId!.Value, TestContext.Current.CancellationToken);

                var str = variables.SingleOrDefault(s => s.Name == "str");
                Assert.NotNull(str);
                Assert.Equal("NSString *", str.Type);
                Assert.Null(str.PresentationHint);

                var dict = variables.SingleOrDefault(s => s.Name == "dict");
                Assert.NotNull(dict);
                Assert.Equal("NSDictionary *", dict.Type);
                Assert.Null(dict.PresentationHint);

                var array = variables.SingleOrDefault(s => s.Name == "array");
                Assert.NotNull(array);
                Assert.Equal("NSArray *", array.Type);
                Assert.Null(array.PresentationHint);

                client.Host.SendRequestSync(new DisconnectRequest());

                await task.WaitAsync(TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken);
            }
        }

        [Fact]
        public async Task SimpleTarget_CanReadInstanceVariables()
        {
            using (var client = new DapClient<DebugAdapterProxy>(this.outputHelper))
            {
                var task = client.RunAsync(TestContext.Current.CancellationToken);
                var stoppedDetails = await client.LaunchProgramAndRunToBreakpointAsync(
                    program: "SimpleTarget_CanReadInstanceVariables",
                    file: "SimpleTarget_CanReadInstanceVariables.m",
                    line: 19,
                    cancellationToken: TestContext.Current.CancellationToken);

                var variables = await client.GetStackVariablesAsync(stoppedDetails.ThreadId!.Value, TestContext.Current.CancellationToken);

                var person = variables.Single(s => s.Name == "person");
                Assert.Equal("Person *", person.Type);
                Assert.True(person.VariablesReference > 0);

                var members = client.Host.SendRequestSync(
                    new VariablesRequest()
                    {
                        VariablesReference = person.VariablesReference,
                    }).Variables;

                // Depending on the version of lldb, it nests the instance variables in an "(anonymous)" or "<null>" node, or reports them directly.
                var anonymous = members.SingleOrDefault(s => s.Name is "(anonymous)" or "<null>" || s.Type?.Contains("(anonymous") == true);
                var instanceVariables = anonymous is null
                    ? members
                    : client.Host.SendRequestSync(
                        new VariablesRequest()
                        {
                            VariablesReference = anonymous.VariablesReference,
                        }).Variables;

                var age = instanceVariables.Single(s => s.Name == "age");
                Assert.Equal("int", age.Type);

                var name = instanceVariables.Single(s => s.Name == "name");
                Assert.Equal("NSString *", name.Type);

                client.Host.SendRequestSync(new DisconnectRequest());

                await task.WaitAsync(TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken);
            }
        }
    }
}
