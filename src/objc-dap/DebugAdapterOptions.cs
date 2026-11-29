using Microsoft.Extensions.Logging;

namespace Objc.Dap
{
    public class DebugAdapterOptions
    {
        /// <summary>
        /// Gets or sets the input (client to objc-dap) stream for the debug adapter.
        /// </summary>
        public required Stream Input { get; set; }

        /// <summary>
        /// Gets or sets the output stream (objc-dap to client) for the debug adapter.
        /// </summary>
        public required Stream Output { get; set; }
        
        /// <summary>
        /// Gets or sets the error stream (objc-dap to client) for the debug adapter.
        /// </summary>
        public required Stream Error { get; set; }

        /// <summary>
        /// Gets or sets the path of the file to which log messages are appended.  If <see langword="null"/>,
        /// no log file is written.
        /// </summary>
        public FileInfo? LogFile { get; set; }

        /// <summary>
        /// Gets or sets the minimum level of the messages which are logged.
        /// </summary>
        public LogLevel LogLevel { get; set; } = LogLevel.Information;
    }
}
