using System.Text.Json.Serialization;

namespace Objc.Dap.Protocol
{
    public class StackTraceArguments
    {
        /// <summary>
        /// Gets or sets the thread to retrieve the stacktrace for.
        /// </summary>
        [JsonPropertyName("threadId")]
        public int ThreadId { get; set; }

        /// <summary>
        /// Gets or sets the index of the first frame to return; if omitted frames start at 0.
        /// </summary>
        [JsonPropertyName("startFrame")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? StartFrame { get; set; }

        /// <summary>
        /// Gets or sets the maximum number of frames to return. If levels is not specified or 0, all frames are returned.
        /// </summary>
        [JsonPropertyName("levels")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? Levels { get; set; }
    }
}
