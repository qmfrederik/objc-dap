using System.Diagnostics;

namespace Objc.Dap
{
    public static class FileVersionInfoExtensions
    {
        /// <summary>
        /// Gets the version of a file from the numeric parts of its version information.
        /// </summary>
        /// <remarks>
        /// <see cref="FileVersionInfo.FileVersion"/> is not used, because it is not reliable: it is
        /// <c>"0"</c> for <c>lldb-dap.exe</c>, while the numeric parts are filled in.
        /// </remarks>
        /// <param name="info">The version information of the file.</param>
        /// <returns>The file version, which is <c>0.0.0.0</c> for files without version information.</returns>
        public static Version ToVersion(this FileVersionInfo info)
        {
            ArgumentNullException.ThrowIfNull(info);

            return new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart, info.FilePrivatePart);
        }
    }
}
