using Microsoft.Extensions.Logging;
using Objc.Dap.Protocol;
using System.Text;
using System.Text.Json;
using Windows.Win32.Foundation;

namespace Objc.Dap
{
    public partial class DebugAdapterProxy
    {
        // The delay-load helper of the MSVC runtime raises VcppException(ERROR_SEVERITY_ERROR, ERROR_MOD_NOT_FOUND)
        // when a delay-loaded DLL cannot be found: the severity (0xC0000000), the Visual C++ facility (0x6d), and the error.
        private const uint ErrorSeverityError = 0xC0000000;
        private const uint FacilityVisualCpp = 0x6d;
        private static readonly int DelayLoadModuleNotFound = unchecked((int)(ErrorSeverityError | (FacilityVisualCpp << 16) | (uint)WIN32_ERROR.ERROR_MOD_NOT_FOUND));

        // Relays the Initialize request of the client to lldb-dap, and the response back to the client. If lldb-dap
        // is not responding, e.g. because it exited when a DLL could not be found, the client gets an error
        // response which explains why. Returns whether the proxy loop can start.
        private async Task<bool> HandshakeAsync(IProcess process, FileInfo lldbDapPath, DebugAdapterReader clientReader, DebugAdapterReader lldbReader, Task<int?> exitLogged, CancellationToken cancellationToken)
        {
            using var initializeMessage = await clientReader.ReadAsync(cancellationToken);

            if (initializeMessage == null)
            {
                this.logger.LogError("Failed to read the Initialize request from the client. The client may have closed the connection.");
                return false;
            }

            try
            {
                await process.StandardInput.WriteAsync(initializeMessage.HeaderAndPayloadBytes, cancellationToken);
            }
            catch (IOException ex)
            {
                // lldb-dap may have exited already, which is diagnosed below.
                this.logger.LogWarning(ex, "Could not send the Initialize request to lldb-dap: {Message}", ex.Message);
            }

            using var initializeResponse = await lldbReader.ReadAsync(cancellationToken);

            if (initializeResponse == null)
            {
                // The output of lldb-dap closed without a response, which means it exited.
                int? exitCode = null;

                try
                {
                    exitCode = await exitLogged.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
                }
                catch (TimeoutException)
                {
                }

                var message = DescribeExit(lldbDapPath.FullName, exitCode, this.lldbDapOptions.Python3RuntimePath, this.lldbDapOptions.Python3RuntimeName);
                this.logger.LogError("Failed to read the Initialize response from lldb-dap. {Message}", message);

                var initializeRequest = JsonSerializer.Deserialize(initializeMessage.PayloadBytes.Span, DebugAdapterSerializerContext.Default.Request)!;
                await this.WriteInitializeErrorResponseAsync(initializeRequest, message, cancellationToken);
                return false;
            }

            await this.options.Output.WriteAsync(initializeResponse.HeaderAndPayloadBytes, cancellationToken);
            return true;
        }

        // Answers the Initialize request of the client with an error, which clients show to the user.
        private async Task WriteInitializeErrorResponseAsync(Request request, string message, CancellationToken cancellationToken)
        {
            var response = new InitializeResponse()
            {
                Sequence = 1,
                RequestSequence = request.Sequence,
                Success = false,
                Message = message,
                Body = new ErrorResponseBody()
                {
                    Error = new ErrorMessage()
                    {
                        Id = 1,
                        Format = message,
                        ShowUser = true,
                    },
                },
            };

            var body = JsonSerializer.SerializeToUtf8Bytes<Response>(response, DebugAdapterSerializerContext.Default.Response);

            await this.options.Output.WriteAsync(Encoding.ASCII.GetBytes($"Content-Length: {body.Length}\r\n\r\n"), cancellationToken);
            await this.options.Output.WriteAsync(body, cancellationToken);
            await this.options.Output.FlushAsync(cancellationToken);
        }

        /// <summary>
        /// Describes why <c>lldb-dap</c> exited before it responded to the initialize request.
        /// </summary>
        /// <param name="lldbDapPath">The path of lldb-dap.</param>
        /// <param name="exitCode">The exit code of lldb-dap, if it could be determined.</param>
        /// <param name="python3Library">The Python 3 library which was made available to lldb-dap, if there is one.</param>
        /// <param name="python3LibraryName">The name of the Python 3 library which lldb-dap depends on, if it is known.</param>
        private static string DescribeExit(string lldbDapPath, int? exitCode, FileInfo? python3Library, string? python3LibraryName)
        {
            // Special-case Windows-specific exit codes.
            if (OperatingSystem.IsWindows())
            {
                if (exitCode == NTSTATUS.STATUS_DLL_NOT_FOUND.Value || exitCode == DelayLoadModuleNotFound)
                {
                    var libraryName = python3LibraryName ?? Python3Library.StableAbiName;
                    var exactVersion = Python3Library.GetExactVersion(libraryName);
                    var install = exactVersion is null
                        ? "Install Python 3.10 or later (64-bit)"
                        : $"Install Python {exactVersion} (64-bit)";

                    var python = python3Library is null
                        ? $"objc-dap did not find {libraryName}. {install}, or set the PYTHON3_LIBRARY_PATH environment variable to the full path of {libraryName}."
                        : $"objc-dap added {python3Library.DirectoryName} to the PATH, but lldb-dap still cannot find a DLL it depends on.";

                    return $"lldb-dap ({lldbDapPath}) could not start because a DLL it depends on was not found (exit code 0x{exitCode:X8}). lldb-dap needs {libraryName}. {python}";
                }

                if (exitCode == NTSTATUS.STATUS_INVALID_IMAGE_FORMAT.Value)
                {
                    return $"lldb-dap ({lldbDapPath}) could not start because one of its DLLs has the wrong architecture (exit code 0x{exitCode:X8}). Make sure lldb-dap and Python are both 64-bit.";
                }
            }

            switch (exitCode)
            {
                case null:
                    return $"lldb-dap ({lldbDapPath}) exited before it responded to the initialize request.";

                default:
                    return $"lldb-dap ({lldbDapPath}) exited before it responded to the initialize request (exit code {exitCode} (0x{exitCode:X8})).";
            }
        }
    }
}
