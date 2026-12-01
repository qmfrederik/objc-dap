using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.Threading;
using Objc.Dap.Protocol;
using System.Buffers;
using System.Diagnostics;
using System.IO.Pipelines;
using System.Text;
using System.Text.Json;

namespace Objc.Dap
{
    /// <summary>
    /// Proxies Debug Adapter Protocol traffic between configured streams and an `lldb-dap` process.
    /// </summary>
    public partial class DebugAdapterProxy
    {
        private readonly LldbDapOptions lldbDapOptions;
        private readonly DebugAdapterOptions options;
        private readonly IProcessLauncher processLauncher;
        private readonly ILogger<DebugAdapterProxy> logger;
        private readonly MemoryPool<byte> memoryPool = MemoryPool<byte>.Shared;

        private const string ClientToProxy = "client -> proxy";
        private const string ProxyToLldb = "proxy -> lldb-dap";
        private const string LldbToProxy = "lldb-dap -> proxy";
        private const string ProxyToClient = "proxy -> client";

        // Messages which are about to be proxied are stored on these queues, allowing multiple threads to post
        // messages in parallel.
        private readonly AsyncQueue<Message?> serverQueue = new AsyncQueue<Message?>();
        private readonly AsyncQueue<Message?> clientQueue = new AsyncQueue<Message?>();

        /// <summary>
        /// Gets the queue of messages destined for the client.
        /// </summary>
        protected AsyncQueue<Message?> ClientQueue => this.clientQueue;

        /// <summary>
        /// Gets the queue of messages destined for <c>lldb-dap</c>.
        /// </summary>
        protected AsyncQueue<Message?> ServerQueue => this.serverQueue;

        /// <summary>
        /// Initializes a new instance of the <see cref="DebugAdapterProxy"/> class.
        /// </summary>
        /// <param name="options">The options to configure the debug adapter proxy.</param>
        /// <param name="processLauncher">The launcher used to start the <c>lldb-dap</c> process.</param>
        /// <param name="logger">The logger to use for logging debug information.</param>
        /// <exception cref="ArgumentNullException">Thrown if <paramref name="options"/>, <paramref name="processLauncher"/> or <paramref name="logger"/> is null.</exception>
        public DebugAdapterProxy(LldbDapOptions lldbDapOptions, DebugAdapterOptions options, IProcessLauncher processLauncher, ILogger<DebugAdapterProxy> logger)
        {
            this.lldbDapOptions = lldbDapOptions ?? throw new ArgumentNullException(nameof(lldbDapOptions));
            this.options = options ?? throw new ArgumentNullException(nameof(options));
            this.processLauncher = processLauncher ?? throw new ArgumentNullException(nameof(processLauncher));
            this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// Starts the LLDB DAP process, forwards input/output/error streams between the host and the child process, and
        /// then terminates the process tree when any stream forwarding operation completes.
        /// </summary>
        /// <remarks>On Windows, appends the configured Python 3 library directory to PATH before starting
        /// the process when a Python library path is provided.</remarks>
        /// <param name="cancellationToken">Token used to cancel asynchronous stream forwarding operations.</param>
        /// <returns>A task that represents the asynchronous execution of the process and stream forwarding pipeline.</returns>
        /// <exception cref="InvalidOperationException">Thrown when <c>lldb-dap</c> was not found, or the LLDB DAP process cannot be started.</exception>
        public Task RunAsync(CancellationToken cancellationToken)
        {
            // This method runs synchronously to ensure any errors are propagated to the caller immediately.
            // RunLoop is asynchronous.
            this.logger.LogInformation(
                "objc-dap version {Version} ({Configuration} build) starting.",
                ThisAssembly.AssemblyInformationalVersion,
                ThisAssembly.AssemblyConfiguration);
            this.LogTools();

            if (this.lldbDapOptions.LldbDapPath is not FileInfo lldbDapPath)
            {
                var message = "lldb-dap was not found. Install LLVM, or set its path with --lldb-dap-path or the LLDB_DAP_PATH environment variable.";
                this.logger.LogError("{Message}", message);
                throw new InvalidOperationException(message);
            }

            var startInfo = new ProcessStartInfo(lldbDapPath.FullName)
            {
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };

            if (OperatingSystem.IsWindows() && this.lldbDapOptions.Python3RuntimePath != null)
            {
                startInfo.Environment["PATH"] = $"{this.lldbDapOptions.Python3RuntimePath.DirectoryName};{startInfo.Environment["PATH"]}";
            }

            IProcess process;

            try
            {
                process = this.processLauncher.Start(startInfo);
            }
            catch (Exception ex)
            {
                this.logger.LogError(ex, "Failed to start {FileName}: {Message}", startInfo.FileName, ex.Message);
                throw;
            }

            this.logger.LogInformation("Started {FileName} with process ID {ProcessId}.", startInfo.FileName, process.Id);

            return RunLoopAsync(process, lldbDapPath, cancellationToken);
        }

        // Logs the files lldb-dap depends on, to help troubleshooting when it cannot be started. Called before
        // lldb-dap is started, so the files may not exist.
        private void LogTools()
        {
            this.LogTool("lldb-dap", this.lldbDapOptions.LldbDapPath);
            this.LogTool("Python 3 library", this.lldbDapOptions.Python3RuntimePath);
        }

        private void LogTool(string name, FileInfo? file)
        {
            if (file is null)
            {
                this.logger.LogInformation("{Tool} not found.", name);
                return;
            }

            if (!file.Exists)
            {
                this.logger.LogWarning("The {Tool} at {Path} does not exist.", name, file.FullName);
                return;
            }

            this.logger.LogInformation(
                "Using {Tool} at {Path} (version {Version}).",
                name,
                file.FullName,
                FileVersionInfo.GetVersionInfo(file.FullName).ToVersion());
        }

        private async Task RunLoopAsync(IProcess process, FileInfo lldbDapPath, CancellationToken cancellationToken)
        {
            using (process)
            {
                var clientReader = new DebugAdapterReader(PipeReader.Create(this.options.Input));
                var lldbReader = new DebugAdapterReader(PipeReader.Create(process.StandardOutput));

                var exitLogged = this.LogExitAsync(process, cancellationToken);

                try
                {
                    var handshakeOk = await this.HandshakeAsync(process, lldbDapPath, clientReader, lldbReader, exitLogged, cancellationToken);
                    if (!handshakeOk)
                    {
                        return;
                    }

                    var completed = await Task.WhenAny(
                        this.DapProxyLoopAsync(clientReader, this.serverQueue, ClientToProxy, cancellationToken),
                        this.DapProxyLoopAsync(this.serverQueue, process.StandardInput, ProxyToLldb, cancellationToken),
                        this.DapProxyLoopAsync(lldbReader, this.clientQueue, LldbToProxy, cancellationToken),
                        this.DapProxyLoopAsync(this.clientQueue, this.options.Output, ProxyToClient, cancellationToken),
                        process.StandardError.CopyToAsync(this.options.Error, cancellationToken));

                    // WhenAny does not throw if the first task to complete failed. Observe it, so a failure is logged
                    // instead of silently ending the session.
                    await completed;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                }
                catch (Exception ex)
                {
                    this.logger.LogError(ex, $"An error occurred in the DAP proxy loop: {ex.Message}.");
                    throw;
                }
                finally
                {
                    process.Kill(entireProcessTree: true);

                    // Give the exit of the process a chance to be logged before it is disposed.
                    try
                    {
                        await exitLogged.WaitAsync(TimeSpan.FromSeconds(5));
                    }
                    catch (TimeoutException)
                    {
                    }
                }
            }
        }

        // Logs the exit of lldb-dap, whether it exited on its own or was stopped by the proxy.
        // Returns the exit code, if it could be determined.
        private async Task<int?> LogExitAsync(IProcess process, CancellationToken cancellationToken)
        {
            int exitCode;

            try
            {
                exitCode = await process.WaitForExitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return null;
            }
            catch (Exception ex)
            {
                this.logger.LogWarning(ex, "Could not wait for lldb-dap to exit: {Message}", ex.Message);
                return null;
            }

            this.logger.Log(
                exitCode == 0 ? LogLevel.Information : LogLevel.Warning,
                "lldb-dap exited with exit code {ExitCode} (0x{ExitCodeHex:X8}).",
                exitCode,
                exitCode);

            return exitCode;
        }

        private async Task DapProxyLoopAsync(AsyncQueue<Message?> queue, Stream target, string direction, CancellationToken cancellationToken)
        {
            Message? message;

            while ((message = await queue.DequeueAsync(cancellationToken)) != null)
            {
                if (this.logger.IsEnabled(LogLevel.Debug))
                {
                    this.TraceMessage(direction, message.PayloadBytes.Span);
                }

                await target.WriteAsync(message.HeaderAndPayloadBytes, cancellationToken);
                message.Dispose();
            }
        }

        // Logs a summary of the message at the Debug level, and the full message at the Trace level.
        private void TraceMessage(string direction, ReadOnlySpan<byte> body)
        {
            if (this.logger.IsEnabled(LogLevel.Trace))
            {
                this.logger.LogTrace("{Direction}: {Summary} {Body}", direction, MessageSummary.Describe(body), Encoding.UTF8.GetString(body));
            }
            else if (this.logger.IsEnabled(LogLevel.Debug))
            {
                this.logger.LogDebug("{Direction}: {Summary}", direction, MessageSummary.Describe(body));
            }
        }

        /// <summary>
        /// Asynchronously reads Debug Adapter Protocol messages from a reader, and proxies them to the target queue until
        /// the reader is completed, at which point <see langword="null"/> is added to the queue.
        /// </summary>
        /// <param name="reader">Reader that provides incoming protocol data.</param>
        /// <param name="target">Queue intended to receive proxied protocol data.</param>
        /// <param name="direction">Direction of the message flow.</param>
        /// <param name="cancellationToken">Token that cancels pending reads and stops the loop.</param>
        /// <returns>A task that completes when the reader is completed or cancellation is requested.</returns>
        private async Task DapProxyLoopAsync(DebugAdapterReader reader, AsyncQueue<Message?> target, string direction, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(reader);

            while (true)
            {
                var message = await reader.ReadAsync(cancellationToken);

                if (message == null)
                {
                    target.Enqueue(null);
                    return;
                }

                // The proxy methods copy what they need, so the message can be returned to the pool afterwards.
                using (message)
                {
                    this.TraceMessage(direction, message.PayloadBytes.Span);

                    try
                    {
                        var headerAndPayloadBytes = message.HeaderAndPayloadBytes.Span;
                        var payloadBytes = message.PayloadBytes.Span;
                        var jsonReader = new Utf8JsonReader(payloadBytes);

                        switch (message.Type)
                        {
                            case ProtocolMessageType.Request:
                                var request = JsonSerializer.Deserialize(ref jsonReader, DebugAdapterSerializerContext.Default.Request)!;
                                this.ProxyRequest(headerAndPayloadBytes, payloadBytes, request, target);
                                break;

                            case ProtocolMessageType.Response:
                                var response = JsonSerializer.Deserialize(ref jsonReader, DebugAdapterSerializerContext.Default.Response)!;
                                this.ProxyResponse(headerAndPayloadBytes, payloadBytes, response, target);
                                break;

                            case ProtocolMessageType.Event:
                                var @event = JsonSerializer.Deserialize(ref jsonReader, DebugAdapterSerializerContext.Default.Event)!;
                                this.ProxyEvent(headerAndPayloadBytes, payloadBytes, @event, target);
                                break;

                            default:
                                var value = JsonSerializer.Deserialize(ref jsonReader, DebugAdapterSerializerContext.Default.ProtocolMessage)!;
                                this.ProxyMessage(headerAndPayloadBytes, payloadBytes, value, target);
                                break;
                        }
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        this.logger.LogError(
                            ex,
                            "Failed to process the {Direction} message {Summary}: {Message}",
                            direction,
                            MessageSummary.Describe(message.PayloadBytes.Span),
                            ex.Message);
                        throw;
                    }
                }
            }
        }

        protected void ProxyRequest(ReadOnlySpan<byte> messageWithHeader, ReadOnlySpan<byte> messageBytes, Request request, AsyncQueue<Message?> target)
        {
            this.ProxyMessage(messageWithHeader, messageBytes, request, target);
        }

        protected void ProxyResponse(ReadOnlySpan<byte> messageWithHeader, ReadOnlySpan<byte> messageBytes, Response response, AsyncQueue<Message?> target)
        {
            this.ProxyMessage(messageWithHeader, messageBytes, response, target);
        }

        protected void ProxyEvent(ReadOnlySpan<byte> messageWithHeader, ReadOnlySpan<byte> messageBytes, Event @event, AsyncQueue<Message?> target)
        {
            this.ProxyMessage(messageWithHeader, messageBytes, @event, target);
        }

        protected virtual void ProxyMessage(ReadOnlySpan<byte> messageWithHeader, ReadOnlySpan<byte> messageBytes, ProtocolMessage message, AsyncQueue<Message?> target)
        {
            var owner = this.memoryPool.Rent(messageWithHeader.Length);
            var messageMemory = owner.Memory.Slice(0, messageWithHeader.Length);

            messageWithHeader.CopyTo(messageMemory.Span);

            target.Enqueue(
                new Message(owner, messageMemory, message.Type, message));
        }
    }
}
