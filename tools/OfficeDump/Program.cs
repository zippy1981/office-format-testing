// OfficeDump: dumps the structure of a Word 97-2003 (.doc) binary file as JSON.
//
// Usage: office-dump <file.doc>   (or: dotnet run --project tools/OfficeDump -- <file.doc>)

using System.Text.Json;
using System.Text.Json.Serialization;
using OfficeDump;

namespace OfficeDump
{
    public static class Program
    {
        public static int Main(string[] args)
        {
            if (args.Length != 1)
            {
                Console.Error.WriteLine("usage: office-dump <file.doc>");
                return 2;
            }

            var report = OleDumper.Dump(args[0]);

            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            };
            Console.WriteLine(JsonSerializer.Serialize(report, options));
            return report.Error is null ? 0 : 1;
        }
    }
}
