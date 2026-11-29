using System.Text.Json.Serialization;

namespace Objc.Dap.Protocol
{
    /// <summary>
    /// The response to an initialize request. Only used to report that the request failed, because
    /// a successful response comes from lldb-dap.
    /// </summary>
    public class InitializeResponse : Response
    {
        public const string CommandName = "initialize";

        [JsonPropertyName("body")]
        public required ErrorResponseBody Body { get; set; }
    }
}
