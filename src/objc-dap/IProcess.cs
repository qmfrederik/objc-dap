using System.Diagnostics;

namespace Objc.Dap
{
    /// <summary>
    /// Represents a started process. Abstracts <see cref="Process"/>, so that tests can run without launching one.
    /// </summary>
    public interface IProcess : IDisposable
    {
        /// <summary>
        /// Gets the process ID.
        /// </summary>
        int Id { get; }

        /// <summary>
        /// Gets the stream to which the standard input of the process is written.
        /// </summary>
        Stream StandardInput { get; }

        /// <summary>
        /// Gets the stream from which the standard output of the process is read.
        /// </summary>
        Stream StandardOutput { get; }

        /// <summary>
        /// Gets the stream from which the standard error of the process is read.
        /// </summary>
        Stream StandardError { get; }

        /// <summary>
        /// Waits for the process to exit.
        /// </summary>
        /// <param name="cancellationToken">Token used to stop waiting.</param>
        /// <returns>The exit code of the process.</returns>
        Task<int> WaitForExitAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Kills the process.
        /// </summary>
        /// <param name="entireProcessTree">Whether to also kill the child processes.</param>
        void Kill(bool entireProcessTree);
    }
}
