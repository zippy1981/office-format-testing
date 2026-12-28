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
            "  office-dump [--format json|xml|yaml] [--body plain|annotated] [--headers-only] <file>\n" +
            "                                                     dump a Word, Excel, PowerPoint, or Publisher file\n" +
            "  office-dump import <dump.json|dump.xml|dump.yaml>  read a dump and print it as JSON\n" +
            "  office-dump mcp [--root <folder>]                  run a STDIO MCP server\n" +
            "  office-dump schema                                 print the JSON Schema of the dump";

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

            if (args.Length > 0 && args[0] == "mcp")
            {
                return Mcp(args);
            }

            if (args.Length == 1 && args[0] == "schema")
            {
                Console.WriteLine(SchemaWriter.Write());
                return 0;
            }

            var format = DumpFormat.Json;
            var mode = BodyMode.Plain;
            var headersOnly = false;
            string? file = null;
            for (var i = 0; i < args.Length; i++)
            {
                if (args[i] == "--format" && i + 1 < args.Length && ParseFormat(args[i + 1]) is DumpFormat parsedFormat)
                {
                    format = parsedFormat;
                    i++;
                }
                else if (args[i] == "--body" && i + 1 < args.Length && ParseBody(args[i + 1]) is BodyMode parsedMode)
                {
                    mode = parsedMode;
                    i++;
                }
                else if (args[i] == "--headers-only")
                {
                    headersOnly = true;
                }
                else if (args[i].StartsWith("--", StringComparison.Ordinal) || file is not null)
                {
                    Console.Error.WriteLine(Usage);
                    return 2;
                }
                else
                {
                    file = args[i];
                }
            }

            if (file is null)
            {
                Console.Error.WriteLine(Usage);
                return 2;
            }

            var report = OleDumper.Dump(file, mode, headersOnly);
            Console.WriteLine(DumpCodec.Write(report, format));
            return report.Error is null ? 0 : 1;
        }

        // Runs the STDIO MCP server. Logs go to stderr, because stdout carries the protocol.
        private static int Mcp(string[] args)
        {
            var root = Environment.CurrentDirectory;
            if (args.Length == 3 && args[1] == "--root")
            {
                root = args[2];
            }
            else if (args.Length != 1)
            {
                Console.Error.WriteLine("usage: office-dump mcp [--root <folder>]");
                return 2;
            }

            if (!System.IO.Directory.Exists(root))
            {
                Console.Error.WriteLine($"root folder does not exist: {root}");
                return 2;
            }

            Console.Error.WriteLine($"office-dump MCP server on STDIO, root {System.IO.Path.GetFullPath(root)}");
            new McpServer(root).Run(Console.In, Console.Out);
            return 0;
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

        private static BodyMode? ParseBody(string name) => name switch
        {
            "plain" => BodyMode.Plain,
            "annotated" => BodyMode.Annotated,
            _ => null,
        };

        private static DumpFormat? ParseFormat(string name) => name switch
        {
            "json" => DumpFormat.Json,
            "xml" => DumpFormat.Xml,
            "yaml" => DumpFormat.Yaml,
            _ => null,
        };
    }
}
