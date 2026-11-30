using System.Text.Json.Serialization;

namespace Objc.Dap.Protocol
{
    /// <summary>
    /// The event which indicates that the execution of the debuggee has stopped.
    /// </summary>
    public class StoppedEvent : Event
    {
        public const string EventName = "stopped";

        /// <summary>
        /// Gets or sets the event-specific information.
        /// </summary>
        [JsonPropertyName("body")]
        public required StoppedEventBody Body { get; set; }
    }
}
