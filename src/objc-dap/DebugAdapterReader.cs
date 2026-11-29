using Objc.Dap.Protocol;
using System.Buffers;
using System.IO.Pipelines;
using System.Text;
using System.Text.Json;

namespace Objc.Dap
{
    /// <summary>
    /// Reads Debug Adapter Protocol messages from a <see cref="PipeReader"/>.
    /// </summary>
    /// <remarks>Expects DAP framing with a single Content-Length header, followed by \r\n\r\n and a
    /// UTF-8 JSON payload.</remarks>
    public sealed class DebugAdapterReader
    {
        private readonly PipeReader reader;
        private readonly MemoryPool<byte> memoryPool = MemoryPool<byte>.Shared;

        public DebugAdapterReader(PipeReader reader)
        {
            this.reader = reader ?? throw new ArgumentNullException(nameof(reader));
        }

        /// <summary>
        /// Reads the next message.
        /// </summary>
        /// <param name="cancellationToken">Token that cancels pending reads.</param>
        /// <returns>The message, which must be disposed after use, or <see langword="null"/> if the reader is completed.</returns>
        public async Task<Message?> ReadAsync(CancellationToken cancellationToken)
        {
            while (true)
            {
                var result = await this.reader.ReadAsync(cancellationToken);
                var buffer = result.Buffer;

                // Only a single header is supported, i.e. finding the first '\r' character will get us
                // to the end of Content-Length:
                // Content-Length: 119\r\n
                // \r\n
                // {
                //     "seq": 153,
                //     "type": "request",
                //     "command": "next",
                //     "arguments": {
                //         "threadId": 3
                //     }
                // }
                SequencePosition? position = buffer.PositionOf((byte)'\r');

                if (position != null)
                {
                    var header = Encoding.ASCII.GetString(buffer.Slice(0, position.Value));
                    var length = int.Parse(header.Substring(16, header.Length - 16));
                    var lengthWithHeader = header.Length + 4 /* \r\n\r\n */ + length;

                    if (buffer.Length >= lengthWithHeader)
                    {
                        var owner = this.memoryPool.Rent(lengthWithHeader);

                        try
                        {
                            var messageWithHeaderBuffer = buffer.Slice(0, lengthWithHeader);
                            var messageWithHeaderMemory = owner.Memory.Slice(0, lengthWithHeader);
                            messageWithHeaderBuffer.CopyTo(messageWithHeaderMemory.Span);

                            var message = messageWithHeaderMemory.Slice(header.Length + 4, length);

                            var jsonReader = new Utf8JsonReader(message.Span);
                            var value = JsonSerializer.Deserialize(ref jsonReader, DebugAdapterSerializerContext.Default.ProtocolMessage)!;
                            this.reader.AdvanceTo(messageWithHeaderBuffer.End);

                            return new Message(owner, messageWithHeaderMemory, message, value.Type);
                        }
                        catch
                        {
                            owner.Dispose();
                            throw;
                        }
                    }
                }

                // A message which was received completely is returned first, even when the reader is completed already.
                if (result.IsCompleted)
                {
                    return null;
                }

                this.reader.AdvanceTo(buffer.Start, buffer.End);
            }
        }
    }
}
