using System;

namespace Dcp.Tools
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            if (args.Length == 0)
            {
                PrintUsage();
                return 2;
            }

            try
            {
                string command = args[0];
                if (string.Equals(command, "coverage", StringComparison.OrdinalIgnoreCase))
                {
                    return CoverageCommand.Run(args);
                }

                if (string.Equals(command, "docs", StringComparison.OrdinalIgnoreCase))
                {
                    return DocsSiteBuilder.Run(args);
                }

                Console.Error.WriteLine("Unknown command: " + command);
                PrintUsage();
                return 2;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception.Message);
                return 1;
            }
        }

        private static void PrintUsage()
        {
            Console.Error.WriteLine("Usage:");
            Console.Error.WriteLine("  dotnet run --project tools/Dcp.Tools -- coverage <results-directory> [--line 87] [--branch 79]");
            Console.Error.WriteLine("  dotnet run --project tools/Dcp.Tools -- docs <docfx-output-directory> <site-directory>");
        }
    }
}
