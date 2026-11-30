using System.Text.Json.Serialization;

namespace Objc.Dap.Protocol
{
    public class ExceptionInfoResponse : Response
    {
        public const string CommandName = ExceptionInfoRequest.CommandName;

        /// <summary>
        /// Gets or sets the request result if success is true, and the error details if success is false.
        /// </summary>
        /// <remarks>
        /// Only the result is modeled. A failed request has an error body of a different shape, or none at all,
        /// which is why the body is optional.
        /// </remarks>
        [JsonPropertyName("body")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public ExceptionInfoResponseBody? Body { get; set; }
    }
}
