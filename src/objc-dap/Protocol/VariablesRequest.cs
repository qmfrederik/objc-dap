using System.Text.Json.Serialization;

namespace Objc.Dap.Protocol
{
    public class VariablesRequest : Request
    {
        public const string CommandName = "variables";

        /// <summary>
        /// Gets or sets the object containing arguments for the command.
        /// </summary>
        [JsonPropertyName("arguments")]
        public VariablesArguments? Arguments { get; set; }
    }
}
