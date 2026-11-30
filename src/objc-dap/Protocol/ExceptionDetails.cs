using System.Text.Json;
using System.Text.Json.Serialization;

namespace Objc.Dap.Protocol
{
    public class ExceptionDetails
    {
        /// <summary>
        /// Gets or sets the message contained in the exception.
        /// </summary>
        [JsonPropertyName("message")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Message { get; set; }

        /// <summary>
        /// Gets or sets the short type name of the exception object.
        /// </summary>
        [JsonPropertyName("typeName")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? TypeName { get; set; }

        /// <summary>
        /// Gets or sets the stack trace at the time the exception was thrown.
        /// </summary>
        [JsonPropertyName("stackTrace")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? StackTrace { get; set; }

        /// <summary>
        /// Gets or sets the properties which are not modeled here, such as <c>evaluateName</c>, so they are kept when
        /// the details are rewritten.
        /// </summary>
        [JsonExtensionData]
        public Dictionary<string, JsonElement>? AdditionalProperties { get; set; }
    }
}
