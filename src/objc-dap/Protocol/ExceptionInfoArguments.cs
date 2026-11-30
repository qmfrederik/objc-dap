using System.Text.Json.Serialization;

namespace Objc.Dap.Protocol
{
    public class ExceptionInfoArguments
    {
        /// <summary>
        /// Gets or sets the thread for which exception information should be retrieved.
        /// </summary>
        [JsonPropertyName("threadId")]
        public int ThreadId { get; set; }
    }
}
