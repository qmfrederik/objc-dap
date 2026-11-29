using System.Diagnostics;

namespace Objc.Dap
{
    /// <summary>
    /// Starts processes. Abstracts <see cref="Process.Start(ProcessStartInfo)"/>.
    /// </summary>
    public interface IProcessLauncher
    {
        /// <summary>
        /// Starts a process.
        /// </summary>
        /// <param name="startInfo">Describes the process to start. The standard streams must be redirected.</param>
        /// <returns>The started process.</returns>
        /// <exception cref="InvalidOperationException">Thrown when the process cannot be started.</exception>
        IProcess Start(ProcessStartInfo startInfo);
    }
}
