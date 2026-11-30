using System.Text.Json;
using System.Text.Json.Serialization;

namespace Objc.Dap.Protocol
{
    public class ExceptionInfoResponseBody
    {
        /// <summary>
        /// Gets or sets the ID of the exception that was thrown.
        /// </summary>
        [JsonPropertyName("exceptionId")]
        public string ExceptionId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the descriptive text for the exception.
        /// </summary>
        [JsonPropertyName("description")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Description { get; set; }

        /// <summary>
        /// Gets or sets the mode that caused the exception notification to be raised.
        /// </summary>
        /// <remarks>
        /// Values: <c>never</c>, <c>always</c>, <c>unhandled</c>, <c>userUnhandled</c>.
        /// </remarks>
        [JsonPropertyName("breakMode")]
        public string BreakMode { get; set; } = "always";

        /// <summary>
        /// Gets or sets detailed information about the exception.
        /// </summary>
        [JsonPropertyName("details")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public ExceptionDetails? Details { get; set; }

        /// <summary>
        /// Gets or sets the properties which are not modeled here, so they are kept when the response is rewritten.
        /// </summary>
        [JsonExtensionData]
        public Dictionary<string, JsonElement>? AdditionalProperties { get; set; }
    }
}
