using System.Text.Json;
using System.Text.Json.Serialization;

namespace Objc.Dap.Protocol
{
    public class Source
    {
        /// <summary>
        /// The presentation hint of a source which the user is not interested in. Clients do not focus it when stopping.
        /// </summary>
        public const string DeemphasizeHint = "deemphasize";

        /// <summary>
        /// Gets or sets the short name of the source. Every source returned from the debug adapter has a name.
        /// </summary>
        /// <remarks>
        /// When sending a source to the debug adapter this name is optional.
        /// </remarks>
        [JsonPropertyName("name")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Name { get; set; }

        /// <summary>
        /// Gets or sets the path of the source to be shown in the UI.
        /// </summary>
        /// <remarks>
        /// It is only used to locate and load the content of the source if no <c>sourceReference</c> is specified (or
        /// its value is 0).
        /// </remarks>
        [JsonPropertyName("path")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Path { get; set; }

        /// <summary>
        /// Gets or sets a hint for how to present the source in the UI.
        /// </summary>
        /// <remarks>
        /// A value of <c>deemphasize</c> can be used to indicate that the source is not available or that it is skipped
        /// on stepping.
        /// Values: <c>normal</c>, <c>emphasize</c>, <c>deemphasize</c>.
        /// </remarks>
        [JsonPropertyName("presentationHint")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? PresentationHint { get; set; }

        /// <summary>
        /// Gets or sets the properties which are not modeled here, such as <c>sourceReference</c>, so they are kept
        /// when the source is rewritten.
        /// </summary>
        [JsonExtensionData]
        public Dictionary<string, JsonElement>? AdditionalProperties { get; set; }
    }
}
