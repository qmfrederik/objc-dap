using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Objc.Dap;
using Testably.Abstractions.Testing;

namespace ObjcDap.Tests
{
    public class PythonLocatorTests
    {
        [Fact]
        public void Constructor_ValidatesArguments()
        {
            var fileSystem = new MockFileSystem();
            var logger = new NullLogger<PythonLocator>();
            Assert.Throws<ArgumentNullException>(() => new PythonLocator(null!, logger));
            Assert.Throws<ArgumentNullException>(() => new PythonLocator(fileSystem, null!));
        }

        [WindowsFact]
        public void TryFindPython3Runtime_RespectsEnvironmentVariable()
        {
            var locator = new Mock<PythonLocator>(new MockFileSystem(), NullLogger<PythonLocator>.Instance)
            {
                CallBase = true
            };
            locator.Setup(l => l.GetPythonLibraryPathVariable()).Returns("C:\\Python39\\python39.dll");

            Assert.Equal(
                new FileInfo("C:\\Python39\\python39.dll").FullName,
                locator.Object.TryFindPython3Runtime("python39.dll", new Version(3, 9))?.FullName);
        }

        [WindowsFact]
        public void TryFindPython3Runtime_SearchesInAppData()
        {
            var fileSystem = new MockFileSystem();
            var locator = new Mock<PythonLocator>(fileSystem, NullLogger<PythonLocator>.Instance)
            {
                CallBase = true,
            };

            locator.Setup(l => l.GetPythonLibraryPathVariable()).Returns((string?)null);

            var pythonDirectory =
                Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Python");

            fileSystem
                .Initialize()
                .WithFile(Path.Combine(pythonDirectory, "pythoncore-3.15-64", "python3.dll"))
                .WithFile(Path.Combine(pythonDirectory, "pythoncore-3.14-64", "python3.dll"))
                .WithFile(Path.Combine(pythonDirectory, "pythoncore-3.16-32", "python3.dll"));

            Assert.Equal(
                Path.Combine(pythonDirectory, "pythoncore-3.15-64", "python3.dll"),
                locator.Object.TryFindPython3Runtime(null, new Version(3, 9))?.FullName);
        }

        [WindowsFact]
        public void TryFindPython3Runtime_SearchesInProgramsPython()
        {
            var fileSystem = new MockFileSystem();
            var locator = new Mock<PythonLocator>(fileSystem, NullLogger<PythonLocator>.Instance)
            {
                CallBase = true,
            };

            locator.Setup(l => l.GetPythonLibraryPathVariable()).Returns((string?)null);
            locator.Setup(l => l.GetPathVariable()).Returns((string?)null);

            var pythonDirectory =
                Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs",
                "Python");

            fileSystem
                .Initialize()
                .WithFile(Path.Combine(pythonDirectory, "Python311", "python311.dll"))
                .WithFile(Path.Combine(pythonDirectory, "Python311", "python3.dll"))
                .WithFile(Path.Combine(pythonDirectory, "Python39", "python3.dll"))
                .WithFile(Path.Combine(pythonDirectory, "Python312-32", "python3.dll"));

            Assert.Equal(
                Path.Combine(pythonDirectory, "Python311", "python311.dll"),
                locator.Object.TryFindPython3Runtime("python311.dll", new Version(3, 10))?.FullName);
            Assert.Equal(
                Path.Combine(pythonDirectory, "Python311", "python3.dll"),
                locator.Object.TryFindPython3Runtime(null, new Version(3, 10))?.FullName);
            Assert.Null(locator.Object.TryFindPython3Runtime("python312.dll", new Version(3, 10)));
        }

        [WindowsFact]
        public void TryFindPython3Runtime_SearchesInPath()
        {
            var fileSystem = new MockFileSystem();
            var locator = new Mock<PythonLocator>(fileSystem, NullLogger<PythonLocator>.Instance)
            {
                CallBase = true,
            };

            locator.Setup(l => l.GetPythonLibraryPathVariable()).Returns((string?)null);
            locator.Setup(l => l.GetPathVariable()).Returns(
                @"C:\Windows\system32;" +
                @"C:\Windows;" +
                @"C:\hostedtoolcache\windows\Python\3.12.10\x64;" +
                @"C:\hostedtoolcache\windows\Python\3.12.10\x64\Scripts;");

            fileSystem
                .Initialize()
                .WithFile(@"C:\hostedtoolcache\windows\Python\3.14.8\x64\python3.dll")
                .WithFile(@"C:\hostedtoolcache\windows\Python\3.13.16\x64\python3.dll")
                .WithFile(@"C:\hostedtoolcache\windows\Python\3.13.16\x86\python3.dll")
                .WithFile(@"C:\hostedtoolcache\windows\Python\3.12.10\x64\python3.dll")
                .WithFile(@"C:\hostedtoolcache\windows\Python\3.12.10\x86\python3.dll")
                .WithFile(@"C:\hostedtoolcache\windows\Python\3.11.9\x64\python3.dll")
                .WithFile(@"C:\hostedtoolcache\windows\Python\3.11.9\x86\python3.dll")
                .WithFile(@"C:\hostedtoolcache\windows\Python\3.10.11\x64\python3.dll");

            Assert.Equal(
                @"C:\hostedtoolcache\windows\Python\3.14.8\x64\python3.dll",
                locator.Object.TryFindPython3Runtime(null, new Version(3, 9))?.FullName);
        }

        [WindowsFact]
        public void TryFindPython3Runtime_AppData_PrefersNewestVersionNumerically()
        {
            var (locator, pythonDirectory) = CreateAppDataLocator(
                "pythoncore-3.9-64\\python3.dll",
                "pythoncore-3.15-64\\python3.dll",
                "pythoncore-3.10-64\\python3.dll");

            Assert.Equal(
                Path.Combine(pythonDirectory, "pythoncore-3.15-64", "python3.dll"),
                locator.TryFindPython3Runtime(null, new Version(3, 9))?.FullName);
        }

        [WindowsFact]
        public void TryFindPython3Runtime_Path_PrefersNewestVersionNumerically()
        {
            var fileSystem = new MockFileSystem();
            var locator = new Mock<PythonLocator>(fileSystem, NullLogger<PythonLocator>.Instance)
            {
                CallBase = true,
            };

            locator.Setup(l => l.GetPythonLibraryPathVariable()).Returns((string?)null);
            locator.Setup(l => l.GetPathVariable()).Returns(@"C:\hostedtoolcache\windows\Python\3.9.13\x64;");

            fileSystem
                .Initialize()
                .WithFile(@"C:\hostedtoolcache\windows\Python\3.9.13\x64\python3.dll")
                .WithFile(@"C:\hostedtoolcache\windows\Python\3.12.10\x64\python3.dll");

            Assert.Equal(
                @"C:\hostedtoolcache\windows\Python\3.12.10\x64\python3.dll",
                locator.Object.TryFindPython3Runtime(null, new Version(3, 9))?.FullName);
        }

        [WindowsFact]
        public void TryFindPython3Runtime_SpecificVersionInAppData_IgnoresMinimumVersion()
        {
            var (locator, pythonDirectory) = CreateAppDataLocator(
                "pythoncore-3.15-64\\python3.dll",
                "pythoncore-3.15-64\\python315.dll",
                "pythoncore-3.11-64\\python3.dll",
                "pythoncore-3.11-64\\python311.dll");

            Assert.Equal(
                Path.Combine(pythonDirectory, "pythoncore-3.11-64", "python311.dll"),
                locator.TryFindPython3Runtime("python311.dll", new Version(3, 14))?.FullName);
        }

        [WindowsFact]
        public void TryFindPython3Runtime_SpecificVersionInAppData_DoesNotFallBackToNewerVersion()
        {
            var (locator, _) = CreateAppDataLocator(
                "pythoncore-3.15-64\\python3.dll",
                "pythoncore-3.15-64\\python315.dll");

            Assert.Null(locator.TryFindPython3Runtime("python311.dll", new Version(3, 10)));
        }

        [WindowsFact]
        public void TryFindPython3Runtime_StableAbi_RespectsMinimumVersion()
        {
            var (locator, _) = CreateAppDataLocator(
                "pythoncore-3.9-64\\python3.dll",
                "pythoncore-3.8-64\\python3.dll");

            Assert.Null(locator.TryFindPython3Runtime("python3.dll", new Version(3, 10)));
        }

        [WindowsFact]
        public void TryFindPython3Runtime_SpecificVersionInPath_RequiresThatVersion()
        {
            var fileSystem = new MockFileSystem();
            var locator = new Mock<PythonLocator>(fileSystem, NullLogger<PythonLocator>.Instance)
            {
                CallBase = true,
            };

            locator.Setup(l => l.GetPythonLibraryPathVariable()).Returns((string?)null);
            locator.Setup(l => l.GetPathVariable()).Returns(@"C:\hostedtoolcache\windows\Python\3.12.10\x64;");

            fileSystem
                .Initialize()
                .WithFile(@"C:\hostedtoolcache\windows\Python\3.14.8\x64\python3.dll")
                .WithFile(@"C:\hostedtoolcache\windows\Python\3.14.8\x64\python314.dll")
                .WithFile(@"C:\hostedtoolcache\windows\Python\3.12.10\x64\python3.dll")
                .WithFile(@"C:\hostedtoolcache\windows\Python\3.12.10\x64\python312.dll");

            Assert.Equal(
                @"C:\hostedtoolcache\windows\Python\3.12.10\x64\python312.dll",
                locator.Object.TryFindPython3Runtime("python312.dll", new Version(3, 13))?.FullName);
            Assert.Null(locator.Object.TryFindPython3Runtime("python311.dll", new Version(3, 9)));
        }

        [Fact]
        public void TryFindPython3Runtime_InvalidLibraryName_Throws()
        {
            var locator = new PythonLocator(new MockFileSystem(), NullLogger<PythonLocator>.Instance);

            Assert.Throws<ArgumentException>(() => locator.TryFindPython3Runtime("python3x.dll", new Version(3, 10)));
        }

        // Creates a locator which only knows about the given files in %LOCALAPPDATA%\Python.
        private static (PythonLocator Locator, string PythonDirectory) CreateAppDataLocator(params string[] relativePaths)
        {
            var fileSystem = new MockFileSystem();
            var locator = new Mock<PythonLocator>(fileSystem, NullLogger<PythonLocator>.Instance)
            {
                CallBase = true,
            };

            locator.Setup(l => l.GetPythonLibraryPathVariable()).Returns((string?)null);
            locator.Setup(l => l.GetPathVariable()).Returns((string?)null);

            var pythonDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Python");

            foreach (var relativePath in relativePaths)
            {
                fileSystem.Initialize().WithFile(Path.Combine(pythonDirectory, relativePath));
            }

            return (locator.Object, pythonDirectory);
        }
    }
}
