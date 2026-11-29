using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System.Diagnostics.CodeAnalysis;
using System.IO.Abstractions;
using System.Text.RegularExpressions;

namespace Objc.Dap
{
    public partial class PythonLocator
    {
        private readonly IFileSystem fileSystem;
        private readonly ILogger<PythonLocator> logger;

        public PythonLocator(IFileSystem fileSystem, ILogger<PythonLocator> logger)
        {
            this.fileSystem = fileSystem ?? throw new ArgumentNullException(nameof(fileSystem));
            this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        protected PythonLocator()
        {
            this.fileSystem = new FileSystem();
            this.logger = NullLogger<PythonLocator>.Instance;
        }

        /// <summary>
        /// Finds the Python 3 library which <c>lldb-dap</c> depends on.
        /// </summary>
        /// <param name="libraryName">The name of the library <c>lldb-dap</c> depends on: <c>python3.dll</c> (the stable ABI),
        /// or the library of a specific version, such as <c>python311.dll</c>. If <see langword="null"/>,
        /// <c>python3.dll</c> is assumed.</param>
        /// <param name="minimumVersion">The minimum version of Python. Only used for <c>python3.dll</c>, which works with
        /// any version from <paramref name="minimumVersion"/>. A library of a specific version requires exactly that version.</param>
        /// <returns>The library, or <see langword="null"/> if it was not found.</returns>
        /// <exception cref="ArgumentException">Thrown if <paramref name="libraryName"/> is not the name of a Python 3 library.</exception>
        public virtual IFileInfo? TryFindPython3Runtime(string? libraryName, Version minimumVersion)
        {
            ArgumentNullException.ThrowIfNull(minimumVersion);

            var fileName = libraryName ?? Python3Library.StableAbiName;
            var exactVersion = Python3Library.GetExactVersion(fileName);

            // A library of a specific version only works with that version of Python: no fallback to a newer one.
            bool IsAcceptable(Version version) =>
                exactVersion is null
                    ? version >= minimumVersion
                    : version.Major == exactVersion.Major && version.Minor == exactVersion.Minor;

            string DescribeRequirement() =>
                exactVersion is null
                    ? $"its version is less than the minimum required version {minimumVersion}"
                    : $"its version is not the required version {exactVersion}";

            string? environmentPath = this.GetPythonLibraryPathVariable();

            if (environmentPath is not null)
            {
                if (!string.Equals(Path.GetFileName(environmentPath), fileName, StringComparison.OrdinalIgnoreCase))
                {
                    this.logger.LogWarning("The Python 3 library at {Path}, which is set by PYTHON3_LIBRARY_PATH, is not named {FileName}, which lldb-dap depends on.", environmentPath, fileName);
                }

                return this.fileSystem.FileInfo.New(environmentPath);
            }

            if (!OperatingSystem.IsWindows())
            {
                return null;
            }

            // Probe pythoncore-3.*-64 folders in %LOCALAPPDATA%\Python
            var pythonDirectory =
                this.fileSystem.DirectoryInfo.New(
                    Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Python"));

            if (pythonDirectory.Exists)
            {
                this.logger.LogInformation($"Inspecting Python installations in {pythonDirectory.FullName}");
                foreach (var (directory, version) in
                        OrderByVersionDescending(
                            pythonDirectory.GetDirectories("pythoncore-3.*-64", SearchOption.TopDirectoryOnly),
                            name => name.Split('-')[1]))
                {
                    this.logger.LogInformation($"Found directory {directory.FullName}.");

                    if (!IsAcceptable(version))
                    {
                        this.logger.LogInformation($"Skipping directory {directory.FullName} because {DescribeRequirement()}");
                        continue;
                    }

                    var python3File = this.fileSystem.FileInfo.New(Path.Combine(directory.FullName, fileName));

                    if (python3File.Exists)
                    {
                        this.logger.LogInformation($"Found {fileName} at {python3File.FullName}");
                        return python3File;
                    }
                    else
                    {
                        this.logger.LogInformation($"{fileName} not found in {directory.FullName}");
                    }
                }
            }

            // Probe Python3XX folders in %LOCALAPPDATA%\Programs\Python, which is where the python.org installer
            // puts a per-user installation. The 64-bit installation is in Python3XX, and the 32-bit one in Python3XX-32.
            var programsPythonDirectory =
                this.fileSystem.DirectoryInfo.New(
                    Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Programs",
                    "Python"));

            if (programsPythonDirectory.Exists)
            {
                this.logger.LogInformation($"Inspecting Python installations in {programsPythonDirectory.FullName}");
                foreach (var (directory, version) in
                        OrderByVersionDescending(
                            programsPythonDirectory.GetDirectories("Python3*", SearchOption.TopDirectoryOnly),
                            name => ProgramsPythonFolderRegex().Match(name) is { Success: true } m ? $"3.{m.Groups[1].Value}" : string.Empty))
                {
                    this.logger.LogInformation($"Found directory {directory.FullName}.");

                    if (!IsAcceptable(version))
                    {
                        this.logger.LogInformation($"Skipping directory {directory.FullName} because {DescribeRequirement()}");
                        continue;
                    }

                    var python3File = this.fileSystem.FileInfo.New(Path.Combine(directory.FullName, fileName));

                    if (python3File.Exists)
                    {
                        this.logger.LogInformation($"Found {fileName} at {python3File.FullName}");
                        return python3File;
                    }
                    else
                    {
                        this.logger.LogInformation($"{fileName} not found in {directory.FullName}");
                    }
                }
            }

            // Use the path environment variable, find Python installations, and then probe for {version}\x64 folders.
            var path = this.GetPathVariable();

            if (path != null)
            {
                foreach (var directoryName in path.Split(";", StringSplitOptions.RemoveEmptyEntries))
                {
                    var pathDirectory = this.fileSystem.DirectoryInfo.New(directoryName);

                    if (!pathDirectory.Exists)
                    {
                        continue;
                    }

                    this.logger.LogInformation($"Inspecting directory {pathDirectory.FullName} from PATH environment variable.");

                    if (string.Equals(pathDirectory.Parent?.Parent?.Name, "Python", StringComparison.InvariantCultureIgnoreCase))
                    {
                        pythonDirectory = pathDirectory.Parent!.Parent!;

                        this.logger.LogInformation($"Found potential Python directory at {pythonDirectory.FullName}");

                        // Probe all child directories which are a potential Python version number, and search for x64\{library}
                        foreach (var (directory, version) in
                                OrderByVersionDescending(
                                    pythonDirectory.GetDirectories("3.*", SearchOption.TopDirectoryOnly),
                                    name => name))
                        {
                            if (!directory.GetDirectories("x64", SearchOption.TopDirectoryOnly).Any())
                            {
                                this.logger.LogInformation($"Skipping directory {directory.FullName} because it does not contain an x64 subdirectory.");
                                continue;
                            }

                            if (!directory.GetDirectories("x64", SearchOption.TopDirectoryOnly).Single().GetFiles(fileName).Any())
                            {
                                this.logger.LogInformation($"Skipping directory {directory.FullName} because it does not contain {fileName} in the x64 subdirectory.");
                                continue;
                            }

                            this.logger.LogInformation($"Found directory {directory.FullName}.");

                            if (!IsAcceptable(version))
                            {
                                this.logger.LogInformation($"Skipping directory {directory.FullName} because {DescribeRequirement()}");
                                continue;
                            }

                            return directory
                                .GetDirectories("x64", SearchOption.TopDirectoryOnly).Single()
                                .GetFiles(fileName).Single();
                        }
                    }
                }
            }

            return null;
        }

        // Matches the 64-bit folders of the python.org installer, e.g. Python311 for Python 3.11.
        [GeneratedRegex(@"^Python3(\d+)$", RegexOptions.IgnoreCase)]
        private static partial Regex ProgramsPythonFolderRegex();

        // Orders directories which are named after a Python version from newest to oldest. A string sort would
        // rank 3.9 above 3.15. Directories without a valid version are ignored.
        private static IEnumerable<(IDirectoryInfo Directory, Version Version)> OrderByVersionDescending(IEnumerable<IDirectoryInfo> directories, Func<string, string> getVersionText)
            => directories
                .Select(d => (Directory: d, Version: Version.TryParse(getVersionText(d.Name), out var version) ? version : null))
                .Where(d => d.Version is not null)
                .OrderByDescending(d => d.Version)
                .Select(d => (d.Directory, d.Version!));

        public virtual string? GetPathVariable() => Environment.GetEnvironmentVariable("PATH");
        public virtual string? GetPythonLibraryPathVariable() => Environment.GetEnvironmentVariable("PYTHON3_LIBRARY_PATH");
    }
}
