using System.Text.Json.Serialization;

namespace Objc.Dap.Protocol
{
    public class ExceptionInfoRequest : Request
    {
        public const string CommandName = "exceptionInfo";

        /// <summary>
        /// Gets or sets the object containing arguments for the command.
        /// </summary>
        [JsonPropertyName("arguments")]
        public ExceptionInfoArguments? Arguments { get; set; }
    }
}
