// <copyright file="Program.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    using System;
    using System.Text.Json;
    using System.Text.Json.Serialization;

    /// <summary>Command-line entry point: prints the dump of one .doc file as JSON.</summary>
    internal static class Program
    {
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

        /// <summary>Runs the tool.</summary>
        /// <param name="args">A single path to a .doc file.</param>
        /// <returns>0 when the file was read, 1 when it could not be read as a Word Binary File, 2 for bad arguments.</returns>
        public static int Main(string[] args)
        {
            if (args is null || args.Length != 1)
            {
                Console.Error.WriteLine("usage: office-dump <file.doc>");
                return 2;
            }

            var report = OleDumper.Dump(args[0]);
            Console.WriteLine(JsonSerializer.Serialize(report, JsonOptions));
            return report.Error is null ? 0 : 1;
        }
    }
}
