using System.Text.Json.Serialization;

namespace Objc.Dap.Protocol
{
    public class StackTraceRequest : Request
    {
        public const string CommandName = "stackTrace";

        /// <summary>
        /// Gets or sets the object containing arguments for the command.
        /// </summary>
        [JsonPropertyName("arguments")]
        public StackTraceArguments? Arguments { get; set; }
    }
}
