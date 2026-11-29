using System.Text.Json.Serialization;

namespace Objc.Dap.Protocol
{
    /// <summary>
    /// A structured message object, which is used to return errors from requests.
    /// </summary>
    public class ErrorMessage
    {
        /// <summary>
        /// Gets or sets the unique identifier for the message.
        /// </summary>
        [JsonPropertyName("id")]
        public int Id { get; set; }

        /// <summary>
        /// Gets or sets the format string of the message.
        /// </summary>
        [JsonPropertyName("format")]
        public required string Format { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the message should be shown to the user.
        /// </summary>
        [JsonPropertyName("showUser")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? ShowUser { get; set; }
    }
}
