using System.Text.Json.Serialization;

namespace Objc.Dap.Protocol
{
    public class VariablesResponse : Response
    {
        public const string CommandName = "variables";

        /// <summary>
        /// Gets or sets the request result if success is true, and the error details if success is false.
        /// </summary>
        [JsonPropertyName("body")]
        public required VariablesResponseBody Body { get; set; }
    }
}
