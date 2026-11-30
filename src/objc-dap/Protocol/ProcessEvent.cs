using System.Text.Json.Serialization;

namespace Objc.Dap.Protocol
{
    public class ProcessEvent : Event
    {
        public const string EventName = "process";

        /// <summary>
        /// Gets or sets the event-specific information.
        /// </summary>
        [JsonPropertyName("body")]
        public required ProcessEventBody Body { get; set; }
    }
}
