using System.Text.Json;
using System.Text.Json.Serialization;

namespace Objc.Dap.Protocol
{
    public class StoppedEventBody
    {
        /// <summary>
        /// Gets or sets the reason for the event.
        /// </summary>
        /// <remarks>
        /// For backward compatibility this string is shown in the UI if the <c>description</c> attribute is missing
        /// (but it must not be translated).
        /// Values: <c>step</c>, <c>breakpoint</c>, <c>exception</c>, <c>pause</c>, <c>entry</c>, <c>goto</c>,
        /// <c>function breakpoint</c>, <c>data breakpoint</c>, <c>instruction breakpoint</c>, etc.
        /// </remarks>
        [JsonPropertyName("reason")]
        public string Reason { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the full reason for the event, e.g. 'Paused on exception'. This string is shown in the UI as is
        /// and can be translated.
        /// </summary>
        [JsonPropertyName("description")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Description { get; set; }

        /// <summary>
        /// Gets or sets the thread which was stopped.
        /// </summary>
        [JsonPropertyName("threadId")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? ThreadId { get; set; }

        /// <summary>
        /// Gets or sets additional information. E.g. if reason is <c>exception</c>, text contains the exception name.
        /// This string is shown in the UI.
        /// </summary>
        [JsonPropertyName("text")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Text { get; set; }

        /// <summary>
        /// Gets or sets the properties which are not modeled here, such as <c>allThreadsStopped</c> and
        /// <c>hitBreakpointIds</c>, so they are kept when the event is rewritten.
        /// </summary>
        [JsonExtensionData]
        public Dictionary<string, JsonElement>? AdditionalProperties { get; set; }
    }
}
