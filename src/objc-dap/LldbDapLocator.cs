using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.IO.Abstractions;

namespace Objc.Dap
{
    public class LldbDapLocator
    {
        private readonly IFileSystem fileSystem;
        private readonly LldbDapLocatorOptions options;
        private readonly PortableExecutableImportsReader importsReader;
        private readonly ILogger<LldbDapLocator> logger;
        private readonly PythonLocator pythonLocator;

        public LldbDapLocator(IFileSystem fileSystem, PortableExecutableImportsReader importsReader, PythonLocator pythonLocator, LldbDapLocatorOptions options, ILogger<LldbDapLocator> logger)
        {
            this.fileSystem = fileSystem ?? throw new ArgumentNullException(nameof(fileSystem));
            this.importsReader = importsReader ?? throw new ArgumentNullException(nameof(importsReader));
            this.pythonLocator = pythonLocator ?? throw new ArgumentNullException(nameof(pythonLocator));
            this.options = options ?? throw new ArgumentNullException(nameof(options));
            this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// Locates <c>lldb-dap</c>, and determines its version and the Python library it depends on.
        /// </summary>
        /// <returns>What was found. <see cref="LldbDapOptions.LldbDapPath"/> is <see langword="null"/> if <c>lldb-dap</c> was not found.</returns>
        public LldbDapOptions Locate()
        {
            var lldbDap = this.FindLldbDap();

            if (lldbDap is null)
            {
                return new LldbDapOptions();
            }

            var options = new LldbDapOptions()
            {
                LldbDapPath = new FileInfo(lldbDap.FullName),
                Version = this.GetVersion(lldbDap),
                Python3RuntimeName = this.GetPython3LibraryName(lldbDap),
            };

            if (OperatingSystem.IsWindows())
            {
                var pythonRuntime = this.pythonLocator.TryFindPython3Runtime(new Version(3, 10));

                if (pythonRuntime is not null)
                {
                    options.Python3RuntimePath = new FileInfo(pythonRuntime.FullName);
                    options.Python3Version = this.GetVersion(pythonRuntime);
                }
            }

            return options;
        }

        /// <summary>
        /// Finds the <c>lldb-dap</c> executable.  The following logic applies:
        /// 1. If the user provides an explicit path, then that path is used.
        /// 2. If the environment variable <c>LLDB_DAP_PATH</c> is set, its value is used.
        /// 3. On Windows, probe for LLVM installation in <c>C:\Program Files\LLVM\bin\lldb-dap.exe</c>.
        /// 4. On Linux, use /usr/bin/lldb-dap if it exists, or a copy of lldb-dap with a specific version number suffix.
        /// </summary>
        private IFileInfo? FindLldbDap()
        {
            if (this.options.LldbDapPathArgument != null
                && this.fileSystem.File.Exists(this.options.LldbDapPathArgument?.FullName))
            {
                return this.fileSystem.FileInfo.New(this.options.LldbDapPathArgument.FullName);
            }

            if (this.options.LldbDapPathEnvironmentVariable is not null)
            {
                var file = this.fileSystem.FileInfo.New(this.options.LldbDapPathEnvironmentVariable);

                if (!file.Exists)
                {
                    this.logger.LogWarning("The lldb-dap at {Path}, which is set by LLDB_DAP_PATH, does not exist.", file.FullName);
                    return null;
                }

                return file;
            }

            if (OperatingSystem.IsWindows())
            {
                var programFilesPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                    "LLVM",
                    "bin",
                    "lldb-dap.exe");

                if (this.fileSystem.File.Exists(programFilesPath))
                {
                    return this.fileSystem.FileInfo.New(programFilesPath);
                }
            }
            else if (OperatingSystem.IsLinux())
            {
                // If lldb-dap exists in /usr/bin, use that
                if (this.fileSystem.File.Exists("/usr/bin/lldb-dap"))
                {
                    return this.fileSystem.FileInfo.New("/usr/bin/lldb-dap");
                }

                // If a copy of lldb-dap with a specific version number suffix exists, use that
                if (this.fileSystem.Directory.Exists("/usr/bin"))
                {
                    var files = this.fileSystem.Directory.GetFiles("/usr/bin", "lldb-dap-*");
                    if (files.Length > 0)
                    {
                        return this.fileSystem.FileInfo.New(files[0]);
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Gets the version of <c>lldb-dap</c>, which is part of the version information of the executable on Windows.
        /// </summary>
        /// <returns>The version, or <see langword="null"/> if it could not be determined.</returns>
        public virtual Version? GetVersion(IFileInfo lldbDap)
        {
            ArgumentNullException.ThrowIfNull(lldbDap);

            // The version information can only be read from a file on disk.
            if (!OperatingSystem.IsWindows() || !File.Exists(lldbDap.FullName))
            {
                return null;
            }

            return FileVersionInfo.GetVersionInfo(lldbDap.FullName).ToVersion();
        }

        /// <summary>
        /// Gets the name of the Python library which <c>lldb-dap</c> depends on. <c>lldb-dap.exe</c> depends on
        /// <c>liblldb.dll</c>, which is next to it, and that is the one which depends on Python. Older versions
        /// of LLDB are built for a specific version of Python, such as <c>python311.dll</c>, and newer ones use
        /// <c>python3.dll</c>.
        /// </summary>
        /// <returns>The name of the library, or <see langword="null"/> if <c>lldb-dap</c> does not depend on one, or when this is not Windows.</returns>
        public string? GetPython3LibraryName(IFileInfo lldbDap)
        {
            ArgumentNullException.ThrowIfNull(lldbDap);

            if (!OperatingSystem.IsWindows() || lldbDap.Directory is null)
            {
                return null;
            }

            var liblldb = this.fileSystem.FileInfo.New(Path.Combine(lldbDap.Directory.FullName, "liblldb.dll"));

            if (!liblldb.Exists)
            {
                this.logger.LogWarning("liblldb.dll was not found next to {Path}.", lldbDap.FullName);
                return null;
            }

            try
            {
                var python = this.importsReader.GetImportedLibraries(liblldb).FirstOrDefault(IsPython3LibraryName);
                this.logger.LogInformation("{File} depends on {Library}.", liblldb.Name, python ?? "no Python library");
                return python;
            }
            catch (Exception ex) when (ex is BadImageFormatException or IOException or UnauthorizedAccessException)
            {
                this.logger.LogWarning(ex, "Could not read the libraries which {File} depends on: {Message}", liblldb.FullName, ex.Message);
                return null;
            }
        }

        // python3.dll, or the one of a specific version: python311.dll
        private static bool IsPython3LibraryName(string name)
        {
            const string Prefix = "python3";
            const string Suffix = ".dll";

            return name.Length >= Prefix.Length + Suffix.Length
                && name.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)
                && name.EndsWith(Suffix, StringComparison.OrdinalIgnoreCase)
                && name.AsSpan(Prefix.Length, name.Length - Prefix.Length - Suffix.Length).IndexOfAnyExceptInRange('0', '9') < 0;
        }
    }
}
