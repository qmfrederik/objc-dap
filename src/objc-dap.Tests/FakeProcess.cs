using Objc.Dap;
using System.IO.Pipelines;

namespace ObjcDap.Tests
{
    /// <summary>
    /// A process which does nothing by itself. The test decides when it exits.
    /// </summary>
    internal sealed class FakeProcess : IProcess
    {
        private readonly Pipe output = new Pipe();
        private readonly Pipe error = new Pipe();
        private readonly TaskCompletionSource<int> exit = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);

        public int Id => 1;

        public Stream StandardInput { get; } = Stream.Null;

        public Stream StandardOutput { get; }

        public Stream StandardError { get; }

        public FakeProcess()
        {
            this.StandardOutput = this.output.Reader.AsStream();
            this.StandardError = this.error.Reader.AsStream();
        }

        public Task<int> WaitForExitAsync(CancellationToken cancellationToken) => this.exit.Task.WaitAsync(cancellationToken);

        public void Exit(int exitCode)
        {
            this.exit.TrySetResult(exitCode);
            this.output.Writer.Complete();
            this.error.Writer.Complete();
        }

        public void Kill(bool entireProcessTree) => this.Exit(-1);

        public void Dispose()
        {
        }
    }
}
