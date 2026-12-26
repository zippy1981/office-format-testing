// <copyright file="Program.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    using System;

    /// <summary>Command-line entry point.</summary>
    internal static class Program
    {
        private const string Usage =
            "usage:\n" +
            "  office-dump [--format json|xml|yaml] <file.doc>   dump a Word binary file\n" +
            "  office-dump import <dump.json|dump.xml|dump.yaml>  read a dump and print it as JSON";

        /// <summary>Runs the tool.</summary>
        /// <param name="args">See the usage text.</param>
        /// <returns>0 on success, 1 when the file could not be read or dumped, 2 for bad arguments.</returns>
        public static int Main(string[] args)
        {
            ArgumentNullException.ThrowIfNull(args);

            if (args.Length == 2 && args[0] == "import")
            {
                return Import(args[1]);
            }

            var format = DumpFormat.Json;
            var index = 0;
            if (args.Length == 3 && args[0] == "--format")
            {
                var parsed = ParseFormat(args[1]);
                if (parsed is null)
                {
                    Console.Error.WriteLine($"unknown format '{args[1]}'");
                    Console.Error.WriteLine(Usage);
                    return 2;
                }

                format = parsed.Value;
                index = 2;
            }

            if (args.Length - index != 1)
            {
                Console.Error.WriteLine(Usage);
                return 2;
            }

            var report = OleDumper.Dump(args[index]);
            Console.WriteLine(DumpCodec.Write(report, format));
            return report.Error is null ? 0 : 1;
        }

        // Reads a dump file, in the format its extension names, and prints it as JSON.
        private static int Import(string path)
        {
            var format = DumpCodec.FormatFromPath(path);
            if (format is null)
            {
                Console.Error.WriteLine($"cannot tell the format of '{path}' from its extension (.json, .xml, .yaml, .yml)");
                return 2;
            }

            try
            {
                var report = DumpCodec.Read(System.IO.File.ReadAllText(path), format.Value);
                Console.WriteLine(DumpCodec.Write(report, DumpFormat.Json));
                return 0;
            }
            catch (FormatException ex)
            {
                Console.Error.WriteLine(ex.Message);
                return 1;
            }
            catch (System.IO.IOException ex)
            {
                Console.Error.WriteLine(ex.Message);
                return 1;
            }
        }

        private static DumpFormat? ParseFormat(string name) => name switch
        {
            "json" => DumpFormat.Json,
            "xml" => DumpFormat.Xml,
            "yaml" => DumpFormat.Yaml,
            _ => null,
        };
    }
}
