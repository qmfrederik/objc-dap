using System.Diagnostics;

namespace Objc.Dap
{
    /// <summary>
    /// Starts operating system processes using <see cref="Process"/>.
    /// </summary>
    public class SystemProcessLauncher : IProcessLauncher
    {
        /// <inheritdoc/>
        public IProcess Start(ProcessStartInfo startInfo)
        {
            ArgumentNullException.ThrowIfNull(startInfo);

            var process = Process.Start(startInfo)
                ?? throw new InvalidOperationException($"Failed to start {startInfo.FileName}.");

            return new SystemProcess(process);
        }
    }
}
