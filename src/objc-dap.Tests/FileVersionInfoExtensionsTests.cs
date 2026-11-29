using Objc.Dap;
using System.Diagnostics;

namespace ObjcDap.Tests
{
    public class FileVersionInfoExtensionsTests
    {
        [Fact]
        public void ToVersion_UsesNumericParts()
        {
            var info = FileVersionInfo.GetVersionInfo(typeof(object).Assembly.Location);

            var version = info.ToVersion();

            Assert.Equal(info.FileMajorPart, version.Major);
            Assert.Equal(info.FileMinorPart, version.Minor);
            Assert.Equal(info.FileBuildPart, version.Build);
            Assert.Equal(info.FilePrivatePart, version.Revision);
            Assert.True(version.Major > 0);
        }
    }
}
