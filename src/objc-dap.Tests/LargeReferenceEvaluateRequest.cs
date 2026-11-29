using Microsoft.VisualStudio.Shared.VSCodeDebugProtocol.Messages;
using Newtonsoft.Json;

namespace ObjcDap.Tests
{
    /// <summary>
    /// An <c>evaluate</c> request whose response accepts a <c>variablesReference</c> which does not fit in 32 bits.
    /// lldb-dap 22 returns such a reference in the <c>repl</c> context, which the response type of
    /// the debug protocol library cannot read.
    /// </summary>
    internal class LargeReferenceEvaluateRequest : DebugRequestWithResponse<EvaluateArguments, LargeReferenceEvaluateResponse>
    {
        public LargeReferenceEvaluateRequest()
            : base("evaluate")
        {
        }
    }

    internal class LargeReferenceEvaluateResponse : ResponseBody
    {
        [JsonProperty("result")]
        public string Result { get; set; } = string.Empty;

        [JsonProperty("type")]
        public string? Type { get; set; }

        [JsonProperty("variablesReference")]
        public long VariablesReference { get; set; }
    }
}
