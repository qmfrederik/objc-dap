using Xunit.v3;

namespace ObjcDap.Tests
{
    /// <summary>
    /// Marks a test as a conformance test: it checks behavior which every supported debug adapter has to show, for
    /// example how exceptions are reported. On Windows and Linux it runs through objc-dap; on macOS it runs against the
    /// native <c>lldb-dap</c>, without objc-dap, to document how Apple's LLDB behaves. The macOS CI job runs only the
    /// tests with this trait (<c>--filter-trait "Category=Conformance"</c>), instead of the whole test suite.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
    public sealed class ConformanceAttribute : Attribute, ITraitAttribute
    {
        public const string Category = "Conformance";

        public IReadOnlyCollection<KeyValuePair<string, string>> GetTraits()
            => [new KeyValuePair<string, string>("Category", Category)];
    }
}
