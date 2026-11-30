using System.Text.Json.Serialization;

namespace Objc.Dap.Protocol
{
    public class VariablesResponseBody
    {
        /// <summary>
        /// Gets or sets all (or a range) of variables for the given variable reference.
        /// </summary>
        [JsonPropertyName("variables")]
        public required Variable[] Variables { get; set; }
    }
}
