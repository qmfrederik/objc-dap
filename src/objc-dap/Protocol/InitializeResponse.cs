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

        /// <summary>
        /// Gets or sets the error details, as the response is only used for a request which failed.
        /// </summary>
        /// <remarks>
        /// A successful response contains the capabilities of the debug adapter instead.
        /// </remarks>
        [JsonPropertyName("body")]
        public required ErrorResponseBody Body { get; set; }
    }
}
