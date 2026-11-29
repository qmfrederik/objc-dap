namespace Objc.Dap
{
    /// <summary>
    /// Interprets the names of the Python 3 libraries which <c>lldb-dap</c> can depend on: <c>python3.dll</c> (the
    /// stable ABI) or the library of a specific version, such as <c>python311.dll</c> for Python 3.11.
    /// </summary>
    internal static class Python3Library
    {
        public const string StableAbiName = "python3.dll";

        private const string Prefix = "python3";
        private const string Suffix = ".dll";

        /// <summary>
        /// Gets a value indicating whether <paramref name="name"/> is <c>python3.dll</c>, or the library of a specific
        /// version of Python 3.
        /// </summary>
        public static bool IsPython3LibraryName(string name)
        {
            return name.Length >= Prefix.Length + Suffix.Length
                && name.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)
                && name.EndsWith(Suffix, StringComparison.OrdinalIgnoreCase)
                && name.AsSpan(Prefix.Length, name.Length - Prefix.Length - Suffix.Length).IndexOfAnyExceptInRange('0', '9') < 0;
        }

        /// <summary>
        /// Gets the version of Python which a library is built for.
        /// </summary>
        /// <param name="name">The name of a Python 3 library, as accepted by <see cref="IsPython3LibraryName(string)"/>.</param>
        /// <returns>The major and minor version, e.g. 3.11 for <c>python311.dll</c>, or <see langword="null"/> for <c>python3.dll</c>,
        /// which works with any version of Python 3.</returns>
        public static Version? GetExactVersion(string name)
        {
            if (!IsPython3LibraryName(name))
            {
                throw new ArgumentException($"'{name}' is not the name of a Python 3 library.", nameof(name));
            }

            var minor = name.AsSpan(Prefix.Length, name.Length - Prefix.Length - Suffix.Length);
            return minor.IsEmpty ? null : new Version(3, int.Parse(minor));
        }
    }
}
