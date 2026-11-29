using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Objc.Dap;
using System.IO.Abstractions;
using Testably.Abstractions.Testing;

namespace ObjcDap.Tests
{
    public class LldbDapLocatorTests
    {
        [Fact]
        public void Constructor_ValidatesArguments()
        {
            var importsReader = new PortableExecutableImportsReader();
            Assert.Throws<ArgumentNullException>(() => new LldbDapLocator(null!, importsReader, Mock.Of<PythonLocator>(), new LldbDapLocatorOptions(), NullLogger<LldbDapLocator>.Instance));
            Assert.Throws<ArgumentNullException>(() => new LldbDapLocator(new MockFileSystem(), null!, Mock.Of<PythonLocator>(), new LldbDapLocatorOptions(), NullLogger<LldbDapLocator>.Instance));
            Assert.Throws<ArgumentNullException>(() => new LldbDapLocator(new MockFileSystem(), importsReader, null!, new LldbDapLocatorOptions(), NullLogger<LldbDapLocator>.Instance));
            Assert.Throws<ArgumentNullException>(() => new LldbDapLocator(new MockFileSystem(), importsReader, Mock.Of<PythonLocator>(), null!, NullLogger<LldbDapLocator>.Instance));
            Assert.Throws<ArgumentNullException>(() => new LldbDapLocator(new MockFileSystem(), importsReader, Mock.Of<PythonLocator>(), new LldbDapLocatorOptions(), null!));
        }

        [WindowsFact]
        public void Locate_ProbesProgramFiles()
        {
            var fileSystem = new MockFileSystem();
            var locator = CreateLocator(
                fileSystem,
                new LldbDapLocatorOptions()
                {
                    LldbDapPathArgument = null,
                    LldbDapPathEnvironmentVariable = null,
                },
                new Mock<PortableExecutableImportsReader>());

            var programFilesPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "LLVM",
                "bin",
                "lldb-dap.exe");

            fileSystem.Initialize().WithFile(programFilesPath);

            Assert.Equal(
                programFilesPath,
                locator.Object.Locate().LldbDapPath?.FullName);
        }

        [WindowsFact]
        public void Locate_NotFound_ReturnsNothing()
        {
            var locator = CreateLocator(
                new MockFileSystem(),
                new LldbDapLocatorOptions()
                {
                    LldbDapPathArgument = null,
                    LldbDapPathEnvironmentVariable = null,
                },
                new Mock<PortableExecutableImportsReader>());

            var options = locator.Object.Locate();

            Assert.Null(options.LldbDapPath);
            Assert.Null(options.Version);
            Assert.Null(options.Python3RuntimeName);
        }

        [Fact]
        public void Locate_EnvironmentVariable_IsUsed()
        {
            var fileSystem = new MockFileSystem();
            var path = Path.GetFullPath(Path.Combine("lldb", "bin", "lldb-dap"));
            fileSystem.Initialize().WithFile(path);

            var locator = CreateLocator(
                fileSystem,
                new LldbDapLocatorOptions()
                {
                    LldbDapPathArgument = null,
                    LldbDapPathEnvironmentVariable = path,
                },
                new Mock<PortableExecutableImportsReader>());

            locator.Setup(l => l.GetVersion(It.IsAny<IFileInfo>())).Returns(new Version(22, 1, 8));

            var options = locator.Object.Locate();

            Assert.Equal(path, options.LldbDapPath?.FullName);
            Assert.Equal(new Version(22, 1, 8), options.Version);
        }

        [WindowsTheory]
        [InlineData("python311.dll")]
        [InlineData("python3.dll")]
        public void Locate_FindsPythonWhichLldbDapDependsOn(string libraryName)
        {
            var fileSystem = CreateLldbDapFiles();

            var importsReader = new Mock<PortableExecutableImportsReader>();
            importsReader.Setup(r => r.GetImportedLibraries(It.IsAny<IFileInfo>())).Returns(["PSAPI.DLL", libraryName]);

            var python = fileSystem.FileInfo.New(@"C:\python\" + libraryName);
            var pythonLocator = new Mock<PythonLocator>();
            pythonLocator.Setup(l => l.TryFindPython3Runtime(libraryName, It.IsAny<Version>())).Returns(python);

            var locator = CreateLocator(
                fileSystem,
                new LldbDapLocatorOptions() { LldbDapPathArgument = fileSystem.FileInfo.New(@"C:\llvm\bin\lldb-dap.exe") },
                importsReader,
                pythonLocator);

            var options = locator.Object.Locate();

            Assert.Equal(libraryName, options.Python3RuntimeName);
            Assert.Equal(python.FullName, options.Python3RuntimePath?.FullName);
        }

        [Fact]
        public void Locate_EnvironmentVariableOfFileWhichDoesNotExist_ReturnsNothing()
        {
            var fileSystem = new MockFileSystem();

            var locator = CreateLocator(
                fileSystem,
                new LldbDapLocatorOptions()
                {
                    LldbDapPathArgument = fileSystem.FileInfo.New("does-not-exist"),
                    LldbDapPathEnvironmentVariable = null,
                },
                new Mock<PortableExecutableImportsReader>());

            Assert.Null(locator.Object.Locate().LldbDapPath);
        }

        [WindowsFact]
        public void GetPython3LibraryName_ReadsLibLldb()
        {
            var fileSystem = CreateLldbDapFiles();

            var importsReader = new Mock<PortableExecutableImportsReader>();
            importsReader
                .Setup(r => r.GetImportedLibraries(It.Is<IFileInfo>(f => f.FullName == @"C:\llvm\bin\liblldb.dll")))
                .Returns(["PSAPI.DLL", "python311.dll"]);

            var locator = new LldbDapLocator(
                fileSystem,
                importsReader.Object,
                Mock.Of<PythonLocator>(),
                new LldbDapLocatorOptions(),
                NullLogger<LldbDapLocator>.Instance);

            Assert.Equal("python311.dll", locator.GetPython3LibraryName(fileSystem.FileInfo.New(@"C:\llvm\bin\lldb-dap.exe")));
        }

        [WindowsFact]
        public void GetPython3LibraryName_StableAbi_ReturnsPython3Dll()
        {
            var fileSystem = CreateLldbDapFiles();

            var importsReader = new Mock<PortableExecutableImportsReader>();
            importsReader.Setup(r => r.GetImportedLibraries(It.IsAny<IFileInfo>())).Returns(["python3.dll"]);

            var locator = new LldbDapLocator(
                fileSystem,
                importsReader.Object,
                Mock.Of<PythonLocator>(),
                new LldbDapLocatorOptions(),
                NullLogger<LldbDapLocator>.Instance);

            Assert.Equal("python3.dll", locator.GetPython3LibraryName(fileSystem.FileInfo.New(@"C:\llvm\bin\lldb-dap.exe")));
        }

        [WindowsFact]
        public void GetPython3LibraryName_NoPython_ReturnsNull()
        {
            var fileSystem = CreateLldbDapFiles();

            // python2.dll and python3x.dll are not the library of Python 3.
            var importsReader = new Mock<PortableExecutableImportsReader>();
            importsReader.Setup(r => r.GetImportedLibraries(It.IsAny<IFileInfo>())).Returns(["PSAPI.DLL", "python2.dll", "python3x.dll"]);

            var locator = new LldbDapLocator(
                fileSystem,
                importsReader.Object,
                Mock.Of<PythonLocator>(),
                new LldbDapLocatorOptions(),
                NullLogger<LldbDapLocator>.Instance);

            Assert.Null(locator.GetPython3LibraryName(fileSystem.FileInfo.New(@"C:\llvm\bin\lldb-dap.exe")));
        }

        [WindowsFact]
        public void GetPython3LibraryName_NoLibLldb_ReturnsNull()
        {
            var fileSystem = new MockFileSystem();
            fileSystem
                .Initialize()
                .WithFile(@"C:\llvm\bin\lldb-dap.exe");

            var importsReader = new Mock<PortableExecutableImportsReader>();
            importsReader.Setup(r => r.GetImportedLibraries(It.IsAny<IFileInfo>())).Returns(["python3.dll"]);

            var locator = new LldbDapLocator(
                fileSystem,
                importsReader.Object,
                Mock.Of<PythonLocator>(),
                new LldbDapLocatorOptions(),
                NullLogger<LldbDapLocator>.Instance);

            Assert.Null(locator.GetPython3LibraryName(fileSystem.FileInfo.New(@"C:\llvm\bin\lldb-dap.exe")));
        }

        [WindowsFact]
        public void GetPython3LibraryName_LibLldbIsNotAnImage_ReturnsNull()
        {
            var fileSystem = new MockFileSystem();
            fileSystem
                .Initialize()
                .WithFile(@"C:\llvm\bin\lldb-dap.exe")
                .WithFile(@"C:\llvm\bin\liblldb.dll").Which(f => f.HasStringContent("not an image"));

            var locator = new LldbDapLocator(
                fileSystem,
                new PortableExecutableImportsReader(),
                Mock.Of<PythonLocator>(),
                new LldbDapLocatorOptions(),
                NullLogger<LldbDapLocator>.Instance);

            Assert.Null(locator.GetPython3LibraryName(fileSystem.FileInfo.New(@"C:\llvm\bin\lldb-dap.exe")));
        }

        [WindowsFact]
        public void Locate_InstalledLldbDap_FindsVersionAndPythonRequirement()
        {
            var options = new LldbDapLocator(
                new FileSystem(),
                new PortableExecutableImportsReader(),
                Mock.Of<PythonLocator>(),
                new LldbDapLocatorOptions(),
                NullLogger<LldbDapLocator>.Instance).Locate();
            Assert.SkipUnless(options.LldbDapPath is not null, "lldb-dap is not installed.");

            Assert.NotNull(options.Version);

            // Depending on the version of LLDB, it is python3.dll or the library of a specific version, e.g. python311.dll.
            Assert.NotNull(options.Python3RuntimeName);
            Assert.Matches(@"^python3\d*\.dll$", options.Python3RuntimeName);
        }

        private static MockFileSystem CreateLldbDapFiles()
        {
            var fileSystem = new MockFileSystem();
            fileSystem
                .Initialize()
                .WithFile(@"C:\llvm\bin\lldb-dap.exe")
                .WithFile(@"C:\llvm\bin\liblldb.dll");

            return fileSystem;
        }

        private static Mock<LldbDapLocator> CreateLocator(IFileSystem fileSystem, LldbDapLocatorOptions options, Mock<PortableExecutableImportsReader> importsReader, Mock<PythonLocator>? pythonLocator = null)
            => new Mock<LldbDapLocator>(
                fileSystem,
                importsReader.Object,
                (pythonLocator ?? new Mock<PythonLocator>()).Object,
                options,
                NullLogger<LldbDapLocator>.Instance)
            {
                CallBase = true,
            };
    }
}
