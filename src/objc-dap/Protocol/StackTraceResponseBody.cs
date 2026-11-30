using System.Text.Json;
using System.Text.Json.Serialization;

namespace Objc.Dap.Protocol
{
    public class StackTraceResponseBody
    {
        /// <summary>
        /// Gets or sets the frames of the stack frame. If the array has length zero, there are no stack frames available.
        /// </summary>
        /// <remarks>
        /// This means that there is no location information available.
        /// </remarks>
        [JsonPropertyName("stackFrames")]
        public StackFrame[] StackFrames { get; set; } = [];

        /// <summary>
        /// Gets or sets the properties which are not modeled here, such as <c>totalFrames</c>, so they are kept when
        /// the response is rewritten.
        /// </summary>
        [JsonExtensionData]
        public Dictionary<string, JsonElement>? AdditionalProperties { get; set; }
    }
}
