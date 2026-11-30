namespace Objc.Dap.Runtime
{
    /// <summary>
    /// What the runtime knows about an <c>NSException</c>.
    /// </summary>
    public record Objc2ExceptionInfo
    {
        /// <summary>
        /// Gets the name of the class of the exception, which is usually <c>NSException</c>.
        /// </summary>
        public required string ClassName { get; init; }

        /// <summary>
        /// Gets the name of the exception, e.g. <c>NSRangeException</c>.
        /// </summary>
        public string? Name { get; init; }

        /// <summary>
        /// Gets the reason for the exception, if any.
        /// </summary>
        public string? Reason { get; init; }
    }
}
