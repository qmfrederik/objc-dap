using Objc.Dap.Protocol;
using System.Buffers;

namespace Objc.Dap
{
    /// <summary>
    /// Represents a Debug Adapter Protocol message, centered around its binary representation.
    /// </summary>
    public record Message : IDisposable
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="Message"/> class for a message which was serialized or copied,
        /// including its <c>Content-Length</c> header.
        /// </summary>
        /// <param name="owner">The owner of the memory of the message, which is returned when the message is disposed.</param>
        /// <param name="headerAndPayloadBytes">The bytes of the header and the JSON message.</param>
        /// <param name="type">The type of the message.</param>
        /// <param name="payload">The deserialized message.</param>
        public Message(IMemoryOwner<byte> owner, ReadOnlyMemory<byte> headerAndPayloadBytes, ProtocolMessageType type, ProtocolMessage payload)
        {
            var headerLength = headerAndPayloadBytes.Span.IndexOf("\r\n\r\n"u8);

            if (headerLength < 0)
            {
                throw new ArgumentException("The message does not have a header.", nameof(headerAndPayloadBytes));
            }

            this.owner = owner;
            this.HeaderAndPayloadBytes = headerAndPayloadBytes;
            this.PayloadBytes = headerAndPayloadBytes.Slice(headerLength + 4 /* \r\n\r\n */);
            this.Type = type;
            this.Payload = payload;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="Message"/> class for a message which was read, and has not been
        /// deserialized.
        /// </summary>
        /// <param name="owner">The owner of the memory of the message, which is returned when the message is disposed.</param>
        /// <param name="headerAndPayloadBytes">The bytes of the header and the JSON message.</param>
        /// <param name="payloadBytes">The bytes of the JSON message, which are part of <paramref name="headerAndPayloadBytes"/>.</param>
        /// <param name="type">The type of the message.</param>
        public Message(IMemoryOwner<byte> owner, ReadOnlyMemory<byte> headerAndPayloadBytes, ReadOnlyMemory<byte> payloadBytes, ProtocolMessageType type)
        {
            this.owner = owner;
            this.HeaderAndPayloadBytes = headerAndPayloadBytes;
            this.PayloadBytes = payloadBytes;
            this.Type = type;
        }

        private IMemoryOwner<byte> owner;

        /// <summary>
        /// The raw bytes of the JSON message, without the <c>Content-Length</c> header.
        /// </summary>
        public ReadOnlyMemory<byte> PayloadBytes { get; private init; }

        /// <summary>
        /// The raw bytes of the <c>Content-Length</c> header and the JSON message, which can be written to the client
        /// or to lldb-dap as they are.
        /// </summary>
        public ReadOnlyMemory<byte> HeaderAndPayloadBytes { get; private init; }

        public ProtocolMessageType Type { get; init; }

        /// <summary>
        /// The deserialized message. Not set for a message which was read by the <see cref="DebugAdapterReader"/>.
        /// </summary>
        public ProtocolMessage? Payload { get; private init; }

        public void Dispose()
        {
            this.owner.Dispose();
        }
    }
}
