using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Nerdbank.Streams;
using Objc.Dap;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace ObjcDap.Tests
{
    /// <summary>
    /// Tests the Initialize handshake: the request of the client is relayed to lldb-dap, and if lldb-dap
    /// does not respond, the client gets an explanation.
    /// </summary>
    public class DebugAdapterProxyHandshakeTests
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

        public const string InitializeRequest = """{"seq":1,"type":"request","command":"initialize","arguments":{"adapterID":"objc-dap"}}""";

        public const string InitializeResponse = """{"seq":1,"type":"response","request_seq":1,"success":true,"command":"initialize"}""";

        [Fact]
        public async Task LldbDapExits_InitializeGetsErrorResponse()
        {
            var response = await GetInitializeResponseOfLldbDapWhichExitsAsync(3);

            Assert.Equal("response", response.GetProperty("type").GetString());
            Assert.Equal(1, response.GetProperty("request_seq").GetInt32());
            Assert.Equal("initialize", response.GetProperty("command").GetString());
            Assert.False(response.GetProperty("success").GetBoolean());

            var message = response.GetProperty("message").GetString();
            Assert.Contains("exit code 3", message);

            var error = response.GetProperty("body").GetProperty("error");
            Assert.Equal(message, error.GetProperty("format").GetString());
            Assert.True(error.GetProperty("showUser").GetBoolean());
        }

        [WindowsFact]
        public async Task LldbDapExitsBecauseDllNotFound_InitializeGetsErrorResponseWhichMentionsPython()
        {
            var response = await GetInitializeResponseOfLldbDapWhichExitsAsync(unchecked((int)0xC0000135));

            var message = response.GetProperty("message").GetString();
            Assert.Contains("0xC0000135", message);
            Assert.Contains("python3.dll", message);
        }

        [WindowsFact]
        public async Task LldbDapExitsBecauseDllNotFound_SpecificPythonVersion_ResponseMentionsThatLibrary()
        {
            var response = await GetInitializeResponseOfLldbDapWhichExitsAsync(unchecked((int)0xC0000135), "python311.dll");

            var message = response.GetProperty("message").GetString();
            Assert.Contains("python311.dll", message);
            Assert.Contains("Python 3.11", message);
            Assert.DoesNotContain("python3.dll", message);
        }

        // lldb-dap is gone before the client sends anything, e.g. because a DLL was not found.
        private static async Task<JsonElement> GetInitializeResponseOfLldbDapWhichExitsAsync(int exitCode, string? python3RuntimeName = null)
        {
            var launcher = new Mock<IProcessLauncher>();
            launcher.Setup(l => l.Start(It.IsAny<ProcessStartInfo>())).Returns(() =>
            {
                var process = new FakeProcess();
                process.Exit(exitCode);
                return process;
            });

            var (client, proxy) = CreateProxy(launcher.Object, python3RuntimeName);

            var run = proxy.RunAsync(TestContext.Current.CancellationToken);
            await WriteMessageAsync(client, InitializeRequest);

            var response = await ReadMessageAsync(client);
            await run.WaitAsync(Timeout, TestContext.Current.CancellationToken);
            return response;
        }

        [Fact]
        public async Task LldbDapResponds_ResponseIsRelayed()
        {
            var process = new FakeProcess();
            var launcher = new Mock<IProcessLauncher>();
            launcher.Setup(l => l.Start(It.IsAny<ProcessStartInfo>())).Returns(process);

            var (client, proxy) = CreateProxy(launcher.Object);

            var run = proxy.RunAsync(TestContext.Current.CancellationToken);
            await WriteMessageAsync(client, InitializeRequest);
            await process.WriteOutputAsync(InitializeResponse);

            var response = await ReadMessageAsync(client);
            Assert.True(response.GetProperty("success").GetBoolean());
            Assert.Equal("initialize", response.GetProperty("command").GetString());

            // The proxy loop is running now, and ends when lldb-dap exits.
            process.Exit(0);
            await run.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        }

        [Fact]
        public async Task ClientGoesAway_DoesNotWaitForever()
        {
            var process = new FakeProcess();
            var launcher = new Mock<IProcessLauncher>();
            launcher.Setup(l => l.Start(It.IsAny<ProcessStartInfo>())).Returns(process);

            var (client, proxy) = CreateProxy(launcher.Object);

            var run = proxy.RunAsync(TestContext.Current.CancellationToken);
            await client.DisposeAsync();

            await run.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        }

        [Fact]
        public async Task LldbDapNotFound_RunFailsWithoutStartingIt()
        {
            var launcher = new Mock<IProcessLauncher>(MockBehavior.Strict);
            var proxy = new DebugAdapterProxy(
                new LldbDapOptions(),
                new DebugAdapterOptions()
                {
                    Input = Stream.Null,
                    Output = Stream.Null,
                    Error = Stream.Null,
                },
                launcher.Object,
                NullLogger<DebugAdapterProxy>.Instance);

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => proxy.RunAsync(TestContext.Current.CancellationToken));
            Assert.Contains("lldb-dap was not found", exception.Message);
        }

        private static (Stream Client, DebugAdapterProxy Proxy) CreateProxy(IProcessLauncher launcher, string? python3RuntimeName = null)
        {
            var (client, server) = FullDuplexStream.CreatePair();

            var proxy = new DebugAdapterProxy(
                new LldbDapOptions()
                {
                    LldbDapPath = new FileInfo("lldb-dap"),
                    Python3RuntimeName = python3RuntimeName,
                },
                new DebugAdapterOptions()
                {
                    Input = server,
                    Output = server,
                    Error = Stream.Null,
                },
                launcher,
                NullLogger<DebugAdapterProxy>.Instance);

            return (client, proxy);
        }

        internal static async Task WriteMessageAsync(Stream stream, string json)
        {
            var body = Encoding.UTF8.GetBytes(json);
            await stream.WriteAsync(Encoding.ASCII.GetBytes($"Content-Length: {body.Length}\r\n\r\n"), TestContext.Current.CancellationToken);
            await stream.WriteAsync(body, TestContext.Current.CancellationToken);
            await stream.FlushAsync(TestContext.Current.CancellationToken);
        }

        internal static async Task<JsonElement> ReadMessageAsync(Stream stream)
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            cts.CancelAfter(Timeout);

            var header = new StringBuilder();
            var buffer = new byte[1];

            while (!header.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal))
            {
                await stream.ReadExactlyAsync(buffer, cts.Token);
                header.Append((char)buffer[0]);
            }

            var length = int.Parse(header.ToString().Split("\r\n")[0].Substring("Content-Length: ".Length));
            var body = new byte[length];
            await stream.ReadExactlyAsync(body, cts.Token);

            return JsonDocument.Parse(body).RootElement.Clone();
        }
    }
}
