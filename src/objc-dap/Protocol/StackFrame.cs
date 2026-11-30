using System.Text.Json;
using System.Text.Json.Serialization;

namespace Objc.Dap.Protocol
{
    public class StackFrame
    {
        /// <summary>
        /// The presentation hint of a frame which the user is not interested in.
        /// </summary>
        public const string SubtleHint = "subtle";

        /// <summary>
        /// Gets or sets an identifier for the stack frame. It must be unique across all threads.
        /// </summary>
        /// <remarks>
        /// This id can be used to retrieve the scopes of the frame with the <c>scopes</c> request or to restart the
        /// execution of a stack frame.
        /// </remarks>
        [JsonPropertyName("id")]
        public int Id { get; set; }

        /// <summary>
        /// Gets or sets the name of the stack frame, typically a method name.
        /// </summary>
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the source of the frame.
        /// </summary>
        [JsonPropertyName("source")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Source? Source { get; set; }

        /// <summary>
        /// Gets or sets the line within the source of the frame.
        /// </summary>
        /// <remarks>
        /// If the source attribute is missing or doesn't exist, <c>line</c> is 0 and should be ignored by the client.
        /// </remarks>
        [JsonPropertyName("line")]
        public int Line { get; set; }

        /// <summary>
        /// Gets or sets the start position of the range covered by the stack frame.
        /// </summary>
        /// <remarks>
        /// It is measured in UTF-16 code units and the client capability <c>columnsStartAt1</c> determines whether it
        /// is 0- or 1-based. If attribute <c>source</c> is missing or doesn't exist, <c>column</c> is 0 and should be
        /// ignored by the client.
        /// </remarks>
        [JsonPropertyName("column")]
        public int Column { get; set; }

        /// <summary>
        /// Gets or sets a hint for how to present this frame in the UI.
        /// </summary>
        /// <remarks>
        /// A value of <c>label</c> can be used to indicate that the frame is an artificial frame that is used as a
        /// visual label or separator. A value of <c>subtle</c> can be used to change the appearance of a frame in a
        /// 'subtle' way.
        /// Values: <c>normal</c>, <c>label</c>, <c>subtle</c>.
        /// </remarks>
        [JsonPropertyName("presentationHint")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? PresentationHint { get; set; }

        /// <summary>
        /// Gets or sets the properties which are not modeled here, so they are kept when the frame is rewritten.
        /// </summary>
        [JsonExtensionData]
        public Dictionary<string, JsonElement>? AdditionalProperties { get; set; }
    }
}
