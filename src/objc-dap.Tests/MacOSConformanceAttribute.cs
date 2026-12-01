using Xunit.v3;

namespace ObjcDap.Tests
{
    /// <summary>
    /// Marks a test as a conformance test: it runs against the native <c>lldb-dap</c> on macOS, without objc-dap, to
    /// document how Apple's LLDB behaves. The macOS CI job runs only the tests with this trait
    /// (<c>--filter-trait "Category=MacOSConformance"</c>), instead of the whole test suite.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
    public sealed class MacOSConformanceAttribute : Attribute, ITraitAttribute
    {
        public const string Category = "MacOSConformance";

        public IReadOnlyCollection<KeyValuePair<string, string>> GetTraits()
            => [new KeyValuePair<string, string>("Category", Category)];
    }
}
