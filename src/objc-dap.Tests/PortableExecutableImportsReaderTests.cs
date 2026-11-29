using Objc.Dap;

namespace ObjcDap.Tests
{
    public class PortableExecutableImportsReaderTests
    {
        [WindowsFact]
        public void GetImportedLibraries_ReturnsImports()
        {
            // Every DLL of Windows depends on ntdll.dll.
            using var stream = File.OpenRead(Path.Combine(Environment.SystemDirectory, "kernel32.dll"));

            var libraries = new PortableExecutableImportsReader().GetImportedLibraries(stream);

            Assert.Contains("ntdll.dll", libraries, StringComparer.OrdinalIgnoreCase);
        }

        [WindowsFact]
        public void GetImportedLibraries_File_ReturnsImports()
        {
            var file = new System.IO.Abstractions.FileSystem().FileInfo.New(Path.Combine(Environment.SystemDirectory, "kernel32.dll"));

            Assert.Contains("ntdll.dll", new PortableExecutableImportsReader().GetImportedLibraries(file), StringComparer.OrdinalIgnoreCase);
        }

        [WindowsFact]
        public void GetImportedLibraries_NotAnImage_Throws()
        {
            using var stream = new MemoryStream("not an image"u8.ToArray());

            Assert.ThrowsAny<Exception>(() => new PortableExecutableImportsReader().GetImportedLibraries(stream));
        }
    }
}
