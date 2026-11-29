using System.IO.Abstractions;

namespace Objc.Dap
{
    /// <summary>
    /// Represents inputs used to locate the <c>lldb-dap</c> executable.
    /// </summary>
    public class LldbDapLocatorOptions
    {
        /// <summary>
        /// Gets or sets the path to <c>lldb-dap</c> as provided by the user, if any.
        /// </summary>
        public IFileInfo? LldbDapPathArgument { get; set; }

        /// <summary>
        /// Gets or sets the <c>LLDB_DAP_PATH</c> environment variable, if any.
        /// </summary>
        public string? LldbDapPathEnvironmentVariable { get; set; }
    }
}
