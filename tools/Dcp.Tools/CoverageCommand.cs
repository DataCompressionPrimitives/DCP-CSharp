using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace Dcp.Tools
{
    /// <summary>Checks Cobertura coverage against line and branch floors.</summary>
    internal static class CoverageCommand
    {
        public static int Run(string[] args)
        {
            if (args.Length < 2)
            {
                throw new ArgumentException("Usage: coverage <results-directory> [--line 87] [--branch 79]");
            }

            string resultsDirectory = args[1];
            double lineFloor = 87.0;
            double branchFloor = 79.0;
            for (int index = 2; index < args.Length; index++)
            {
                if (args[index] == "--line" && index + 1 < args.Length)
                {
                    lineFloor = double.Parse(args[++index], CultureInfo.InvariantCulture);
                }
                else if (args[index] == "--branch" && index + 1 < args.Length)
                {
                    branchFloor = double.Parse(args[++index], CultureInfo.InvariantCulture);
                }
                else
                {
                    throw new ArgumentException("Unknown coverage argument: " + args[index]);
                }
            }

            if (!Directory.Exists(resultsDirectory))
            {
                throw new DirectoryNotFoundException("Coverage results directory not found: " + resultsDirectory);
            }

            List<string> reports = Directory.GetFiles(resultsDirectory, "coverage.cobertura.xml", SearchOption.AllDirectories).ToList();
            if (reports.Count == 0)
            {
                Console.Error.WriteLine("No coverage.cobertura.xml found under " + resultsDirectory);
                return 2;
            }

            string report = reports.OrderByDescending(File.GetLastWriteTimeUtc).First();
            XDocument document = XDocument.Load(report);
            XElement coverage = document.Root;
            if (coverage == null || coverage.Name.LocalName != "coverage")
            {
                throw new InvalidDataException("Invalid Cobertura report: " + report);
            }

            double lineRate = ParseRate(coverage, "line-rate") * 100.0;
            double branchRate = ParseRate(coverage, "branch-rate") * 100.0;
            Console.WriteLine("Coverage report: " + report);
            Console.WriteLine("Line coverage:   " + lineRate.ToString("F2", CultureInfo.InvariantCulture) + "% (minimum " + lineFloor.ToString("F2", CultureInfo.InvariantCulture) + "%)");
            Console.WriteLine("Branch coverage: " + branchRate.ToString("F2", CultureInfo.InvariantCulture) + "% (minimum " + branchFloor.ToString("F2", CultureInfo.InvariantCulture) + "%)");
            if (lineRate < lineFloor || branchRate < branchFloor)
            {
                Console.Error.WriteLine("Coverage gate failed.");
                return 1;
            }

            return 0;
        }

        private static double ParseRate(XElement coverage, string attributeName)
        {
            XAttribute attribute = coverage.Attribute(attributeName);
            if (attribute == null)
            {
                throw new InvalidDataException("Coverage report is missing " + attributeName + ".");
            }

            return double.Parse(attribute.Value, CultureInfo.InvariantCulture);
        }
    }
}
