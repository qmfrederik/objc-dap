namespace Objc.Dap
{
    /// <summary>
    /// Describes the <c>lldb-dap</c> installation which was found.
    /// </summary>
    public class LldbDapOptions
    {
        /// <summary>
        /// Gets or sets the path to the <c>lldb-dap</c> executable, or <see langword="null"/> if it was not found.
        /// </summary>
        public FileInfo? LldbDapPath { get; set; }

        /// <summary>
        /// Gets or sets the version of <c>lldb-dap</c>, if it could be determined.
        /// </summary>
        public Version? Version { get; set; }

        /// <summary>
        /// Gets or sets the name of the Python library which <c>lldb-dap</c> depends on, such as <c>python3.dll</c> or
        /// <c>python311.dll</c>. Only available on Windows, and if <c>lldb-dap</c> depends on Python.
        /// </summary>
        public string? Python3RuntimeName { get; set; }

        public FileInfo? Python3RuntimePath { get; set; }

        public Version? Python3Version { get; set; }
    }
}
