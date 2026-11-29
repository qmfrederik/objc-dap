using Objc.Dap;
using Objc.Dap.Protocol;
using System.IO.Pipelines;
using System.Text;

namespace ObjcDap.Tests
{
    public class DebugAdapterReaderTests
    {
        private const string First = """{"seq":1,"type":"event","event":"output","body":{"output":"hello"}}""";
        private const string Second = """{"seq":2,"type":"request","command":"next"}""";

        [Fact]
        public async Task ReadAsync_ReadsMessages()
        {
            var pipe = new Pipe();
            await WriteAsync(pipe, First, Second);
            await pipe.Writer.CompleteAsync();

            var reader = new DebugAdapterReader(pipe.Reader);

            using (var first = await reader.ReadAsync(TestContext.Current.CancellationToken))
            {
                Assert.NotNull(first);
                Assert.Equal(ProtocolMessageType.Event, first.Type);
                Assert.Equal(First, Encoding.UTF8.GetString(first.PayloadBytes.Span));
                Assert.StartsWith("Content-Length: ", Encoding.UTF8.GetString(first.HeaderAndPayloadBytes.Span));
            }

            using (var second = await reader.ReadAsync(TestContext.Current.CancellationToken))
            {
                Assert.NotNull(second);
                Assert.Equal(ProtocolMessageType.Request, second.Type);
                Assert.Equal(Second, Encoding.UTF8.GetString(second.PayloadBytes.Span));
            }

            Assert.Null(await reader.ReadAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task ReadAsync_MessageInMultipleChunks_IsReadWhole()
        {
            var pipe = new Pipe();
            var reader = new DebugAdapterReader(pipe.Reader);

            var framed = Frame(First);
            var read = reader.ReadAsync(TestContext.Current.CancellationToken);

            await pipe.Writer.WriteAsync(framed.AsMemory(0, 10), TestContext.Current.CancellationToken);
            await pipe.Writer.WriteAsync(framed.AsMemory(10, 30), TestContext.Current.CancellationToken);
            Assert.False(read.IsCompleted);

            await pipe.Writer.WriteAsync(framed.AsMemory(40), TestContext.Current.CancellationToken);

            using var message = await read.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Assert.NotNull(message);
            Assert.Equal(First, Encoding.UTF8.GetString(message.PayloadBytes.Span));
        }

        [Fact]
        public async Task ReadAsync_ReaderCompletedWithMessageInBuffer_ReturnsMessageBeforeEnd()
        {
            // The message and the end of the data are there at the same time.
            var pipe = new Pipe();
            await WriteAsync(pipe, First);
            await pipe.Writer.CompleteAsync();

            var reader = new DebugAdapterReader(pipe.Reader);

            using var message = await reader.ReadAsync(TestContext.Current.CancellationToken);
            Assert.NotNull(message);
            Assert.Equal(First, Encoding.UTF8.GetString(message.PayloadBytes.Span));
        }

        [Fact]
        public async Task ReadAsync_NoData_ReturnsNull()
        {
            var pipe = new Pipe();
            await pipe.Writer.CompleteAsync();

            Assert.Null(await new DebugAdapterReader(pipe.Reader).ReadAsync(TestContext.Current.CancellationToken));
        }

        private static byte[] Frame(string json)
        {
            var body = Encoding.UTF8.GetBytes(json);
            return [.. Encoding.ASCII.GetBytes($"Content-Length: {body.Length}\r\n\r\n"), .. body];
        }

        private static async Task WriteAsync(Pipe pipe, params string[] messages)
        {
            foreach (var message in messages)
            {
                await pipe.Writer.WriteAsync(Frame(message), TestContext.Current.CancellationToken);
            }
        }
    }
}
