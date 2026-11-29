using System.Diagnostics;

namespace Objc.Dap
{
    /// <summary>
    /// An <see cref="IProcess"/> which wraps a <see cref="Process"/>.
    /// </summary>
    internal sealed class SystemProcess : IProcess
    {
        private readonly Process process;

        public SystemProcess(Process process)
        {
            this.process = process ?? throw new ArgumentNullException(nameof(process));
        }

        public int Id => this.process.Id;

        public Stream StandardInput => this.process.StandardInput.BaseStream;

        public Stream StandardOutput => this.process.StandardOutput.BaseStream;

        public Stream StandardError => this.process.StandardError.BaseStream;

        public async Task<int> WaitForExitAsync(CancellationToken cancellationToken)
        {
            await this.process.WaitForExitAsync(cancellationToken);
            return this.process.ExitCode;
        }

        public void Kill(bool entireProcessTree) => this.process.Kill(entireProcessTree);

        public void Dispose() => this.process.Dispose();
    }
}
