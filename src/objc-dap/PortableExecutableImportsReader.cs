using System.IO.Abstractions;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;
using Windows.Win32.System.SystemServices;
using Windows.Win32.System.WindowsProgramming;

namespace Objc.Dap
{
    /// <summary>
    /// Reads the libraries which a Windows executable or DLL (a Portable Executable) imports.
    /// </summary>
    public class PortableExecutableImportsReader
    {
        /// <summary>
        /// Gets the names of the libraries which a file imports, both the ones which are loaded when the
        /// image is loaded, and the delay-loaded ones.
        /// </summary>
        /// <param name="file">The image.</param>
        /// <returns>The names of the libraries, such as <c>KERNEL32.dll</c>.</returns>
        public virtual IReadOnlyList<string> GetImportedLibraries(IFileInfo file)
        {
            ArgumentNullException.ThrowIfNull(file);

            using var stream = file.OpenRead();
            return this.GetImportedLibraries(stream);
        }
        /// <summary>
        /// Gets the names of the libraries which are imported, both the ones which are loaded when the
        /// image is loaded, and the delay-loaded ones.
        /// </summary>
        /// <param name="stream">A stream with the image.</param>
        /// <returns>The names of the libraries, such as <c>KERNEL32.dll</c>.</returns>
        public IReadOnlyList<string> GetImportedLibraries(Stream stream)
        {
            ArgumentNullException.ThrowIfNull(stream);

            using var peReader = new PEReader(stream, PEStreamOptions.LeaveOpen);
            var libraries = new List<string>();

            if (peReader.PEHeaders.PEHeader is { } header)
            {
                ReadDescriptors<IMAGE_IMPORT_DESCRIPTOR>(peReader, header.ImportTableDirectory, d => d.Name, libraries);
                ReadDescriptors<IMAGE_DELAYLOAD_DESCRIPTOR>(peReader, header.DelayImportTableDirectory, d => d.DllNameRVA, libraries);
            }

            return libraries;
        }

        // The descriptors are an array which ends with an empty descriptor, i.e. one without a name.
        private static void ReadDescriptors<T>(PEReader peReader, DirectoryEntry directory, Func<T, uint> getNameRva, List<string> libraries)
            where T : unmanaged
        {
            if (directory.Size == 0)
            {
                return;
            }

            var content = ImmutableCollectionsMarshal.AsArray(peReader.GetSectionData(directory.RelativeVirtualAddress).GetContent()) ?? [];
            var descriptorSize = Marshal.SizeOf<T>();

            for (var offset = 0; offset + descriptorSize <= content.Length; offset += descriptorSize)
            {
                var nameRva = getNameRva(MemoryMarshal.Read<T>(content.AsSpan(offset)));

                if (nameRva == 0)
                {
                    break;
                }

                libraries.Add(ReadNullTerminatedAscii(peReader.GetSectionData((int)nameRva).GetReader()));
            }
        }

        private static string ReadNullTerminatedAscii(BlobReader reader)
        {
            // IndexOf returns the offset in the blob, not relative to the position of the reader.
            var length = reader.IndexOf(0) - reader.Offset;
            return reader.ReadUTF8(length);
        }
    }
}
