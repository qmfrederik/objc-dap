using Objc.Dap.Protocol;

namespace Objc.Dap
{
    /// <summary>
        /// What is known about an object once it has been read from the debuggee, ready to be applied to a variable or an evaluate result.
    /// </summary>
    internal sealed class Objc2ObjectDescription
    {
        public string? Type { get; init; }

        public string? Value { get; init; }

        public string? MemoryReference { get; init; }

        // Zero if the object has nothing to expand.
        public int VariablesReference { get; init; }

        public int IndexedVariables { get; init; }

        public int NamedVariables { get; init; }

        // Discards the children lldb-dap reports. Expanding a nil pointer crashes lldb-dap.
        public bool DiscardChildren { get; init; }

        public void ApplyTo(Variable variable)
        {
            variable.Type = this.Type ?? variable.Type;
            variable.Value = this.Value ?? variable.Value;
            variable.MemoryReference = this.MemoryReference ?? variable.MemoryReference;

            if (this.VariablesReference != 0)
            {
                variable.VariablesReference = this.VariablesReference;
                variable.IndexedVariables = this.IndexedVariables;
                variable.NamedVariables = this.NamedVariables;
            }
            else if (this.DiscardChildren)
            {
                variable.VariablesReference = 0;
                variable.IndexedVariables = 0;
                variable.NamedVariables = 0;
            }
        }

        public void ApplyTo(EvaluateResponseBody body)
        {
            body.Type = this.Type ?? body.Type;
            body.Result = this.Value ?? body.Result;
            body.MemoryReference = this.MemoryReference ?? body.MemoryReference;

            if (this.VariablesReference != 0)
            {
                body.VariablesReference = this.VariablesReference;
                body.IndexedVariables = this.IndexedVariables;
                body.NamedVariables = this.NamedVariables;
            }
            else if (this.DiscardChildren)
            {
                body.VariablesReference = 0;
                body.IndexedVariables = 0;
                body.NamedVariables = 0;
            }
        }
    }
}
