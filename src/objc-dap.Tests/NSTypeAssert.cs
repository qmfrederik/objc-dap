namespace ObjcDap.Tests
{
    internal static class NSTypeAssert
    {
        public static void IsNSString(string type)
            => IsType(
                type,
                gnustep:
                [
                    "NSString *",
                    "NSConstantString *"
                ],
                macOS:
                [
                    "__NSCFConstantString *"
                ]);

        public static void IsNSData(string type)
            => IsType(
                type,
                gnustep:
                [
                    "NSDataMalloc *"
                ],
                macOS:
                [
                    "_NSInlineData *"
                ]);

        public static void IsNSSet(string type)
            => IsType(
                type,
                gnustep:
                [
                    "GSSet *"
                ],
                macOS:
                [
                    "__NSSetI *"
                ]);

        public static void IsNSArray(string type)
            => IsType(
                type,
                gnustep:
                [
                    "NSArray *",
                    "GSInlineArray *",
                ],
                macOS:
                [
                    "NSConstantArray *"
                ]);

        public static void IsNSMutableArray(string type)
            => IsType(
                type,
                gnustep:
                [
                    "GSMutableArray *"
                ],
                macOS:
                [
                ]);

        public static void IsNSDictionary(string type)
            => IsType(
                type,
                gnustep:
                [
                    "GSDictionary *"
                ],
                macOS:
                [
                ]);

        private static void IsType(string type, string[] gnustep, string[] macOS)
        {
            if (OperatingSystem.IsMacOS())
            {
                Assert.Contains(type, macOS);
            }
            else
            {
                Assert.Contains(type, gnustep);
            }
        }
    }
}
