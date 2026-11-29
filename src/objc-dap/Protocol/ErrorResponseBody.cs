using System.Text.Json.Serialization;

namespace Objc.Dap.Protocol
{
    public class ErrorResponseBody
    {
        /// <summary>
        /// Gets or sets a structured error message.
        /// </summary>
        [JsonPropertyName("error")]
        public required ErrorMessage Error { get; set; }
    }
}
