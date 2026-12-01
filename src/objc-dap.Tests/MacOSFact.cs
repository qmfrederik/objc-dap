using System.Runtime.CompilerServices;

namespace ObjcDap.Tests
{
    public class MacOSFact : FactAttribute
    {
        public MacOSFact(
            [CallerFilePath] string? sourceFilePath = null,
            [CallerLineNumber] int sourceLineNumber = -1)
              : base(sourceFilePath, sourceLineNumber)
        {
            if (!OperatingSystem.IsMacOS())
            {
                Skip = "Test only runs on macOS.";
            }
        }
    }
}
