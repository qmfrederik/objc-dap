using System.Text.Json.Serialization;

namespace Objc.Dap.Protocol
{
    public class EvaluateRequest : Request
    {
        public const string CommandName = "evaluate";

        /// <summary>
        /// Gets or sets the object containing arguments for the command.
        /// </summary>
        [JsonPropertyName("arguments")]
        public EvaluateArguments? Arguments { get; set; }
    }
}
