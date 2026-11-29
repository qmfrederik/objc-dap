using Microsoft.Extensions.DependencyInjection;
using System.CommandLine;
using System.IO.Abstractions;

namespace Objc.Dap
{
    public partial class Program
    {
        public static LldbDapOptions? DefaultLldbDapOptions()
            => DefaultLldbDapOptions(new LldbDapLocatorOptions()
            {
                LldbDapPathEnvironmentVariable = Environment.GetEnvironmentVariable("LLDB_DAP_PATH"),
            });

        /// <summary>
        /// Gets the path to the <c>lldb-dap</c> executable.  If the environment variable <c>LLDB_DAP_PATH</c> is set, its value is used.
        /// On Windows, probe for LLVM installation in <c>C:\Program Files\LLVM\bin\lldb-dap.exe</c>.
        /// </summary>
        /// <returns>The path, or <see langword="null"/> if lldb-dap was not found.</returns>
        public static LldbDapOptions? DefaultLldbDapOptions(LldbDapLocatorOptions lldbDapLocatorOptions)
        {
            var services = new ServiceCollection();
            services.AddSingleton<IFileSystem, FileSystem>();
            services.AddSingleton<PortableExecutableImportsReader>();
            services.AddSingleton<PythonLocator>();
            services.AddSingleton(lldbDapLocatorOptions);
            services.AddSingleton<LldbDapLocator>();
            services.AddLogging();

            using var provider = services.BuildServiceProvider();
            var lldbDapLocator = provider.GetRequiredService<LldbDapLocator>();
            return lldbDapLocator.Locate();
        }

        public static FileInfo? DefaultLldbDapPath()
        {
            var lldbDapOptions = DefaultLldbDapOptions();
            return lldbDapOptions?.LldbDapPath;
        }

        private static void DoToolVersionCommand(ParseResult parseResult)
        {
            var lldbDapOptions = DefaultLldbDapOptions();

            string lldbExecutableName = OperatingSystem.IsWindows() ? "lldb.exe" : "lldb";

            if (lldbDapOptions != null && lldbDapOptions.LldbDapPath != null)
            {
                Console.WriteLine($"{lldbExecutableName}: {lldbDapOptions.LldbDapPath.FullName} ({lldbDapOptions.Version?.ToString(3)})");

                if (OperatingSystem.IsWindows() && lldbDapOptions.Python3RuntimeName != null)
                {
                    Console.WriteLine($"{lldbDapOptions.Python3RuntimeName}: {lldbDapOptions.Python3RuntimePath?.FullName} ({lldbDapOptions.Python3Version})");
                }
                else
                {
                    Console.WriteLine("Python 3: not found");
                }
            }
            else
            {
                Console.WriteLine($"{lldbExecutableName}: not found");
            }
        }

        private static Command ToolVersionCommand()
        {
            var command = new Command("tool-version", "Provide information on the copy of lldb-dap (and, on Windows, Python) used by objc-dap.");
            command.SetAction(DoToolVersionCommand);
            return command;
        }
    }
}
