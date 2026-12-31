// <copyright file="ReportDiff.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Nodes;

    /// <summary>Compares two reports: their fields one by one, and their body text line by line (the diff command).</summary>
    internal static class ReportDiff
    {
        /// <summary>The largest body, in lines, that is compared line by line. Larger bodies are shown as removed and added.</summary>
        public const int MaxBodyLines = 2000;

        // The body text is compared line by line, not as a field.
        private static readonly string[] BodyKeys = { "body", "annotatedBody" };

        /// <summary>Compares every field of two reports, except the body text.</summary>
        /// <remarks>
        /// Fields are compared by their path in the JSON form, such as <c>fib.nFib</c> or <c>entries[3].name</c>. A list
        /// compared by position: when an item is inserted near the start, the items after it are reported as changed.
        /// </remarks>
        /// <param name="a">The first report.</param>
        /// <param name="b">The second report.</param>
        /// <returns>The changes, in path order. Empty when the fields are the same.</returns>
        public static List<FieldChange> CompareFields(Report a, Report b)
        {
            ArgumentNullException.ThrowIfNull(a);
            ArgumentNullException.ThrowIfNull(b);

            var fieldsA = Flatten(a);
            var fieldsB = Flatten(b);
            var changes = new List<FieldChange>();
            foreach (var path in fieldsA.Keys.Union(fieldsB.Keys).OrderBy(p => p, StringComparer.Ordinal))
            {
                fieldsA.TryGetValue(path, out var before);
                fieldsB.TryGetValue(path, out var after);
                if (before == after)
                {
                    continue;
                }

                var kind = before is null ? "added" : after is null ? "removed" : "changed";
                changes.Add(new FieldChange { Path = path, Kind = kind, Before = before, After = after });
            }

            return changes;
        }

        /// <summary>Gets the plain text of a report's body: the body, or the annotated segments joined in order.</summary>
        /// <param name="report">The report.</param>
        /// <returns>The text, or null when the report has no body text.</returns>
        public static string? PlainBody(Report report)
        {
            ArgumentNullException.ThrowIfNull(report);

            if (report.Body is not null)
            {
                return report.Body;
            }

            if (report.AnnotatedBody is null)
            {
                return null;
            }

            return string.Concat(report.AnnotatedBody.Select(segment => segment.Text));
        }

        /// <summary>Compares two texts line by line, where a line ends at a carriage return or a line feed (the Word paragraph mark is a carriage return).</summary>
        /// <param name="a">The first text.</param>
        /// <param name="b">The second text.</param>
        /// <returns>Each line with whether it is the same, removed (only in <paramref name="a"/>), or added (only in <paramref name="b"/>).</returns>
        public static List<LineChange> DiffLines(string a, string b)
        {
            ArgumentNullException.ThrowIfNull(a);
            ArgumentNullException.ThrowIfNull(b);

            // A CRLF is one break, so it is replaced before the split.
            var linesA = a.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\r', '\n');
            var linesB = b.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\r', '\n');
            var result = new List<LineChange>();

            if (linesA.Length > MaxBodyLines || linesB.Length > MaxBodyLines)
            {
                result.AddRange(linesA.Select(line => new LineChange { Kind = "removed", Text = line }));
                result.AddRange(linesB.Select(line => new LineChange { Kind = "added", Text = line }));
                return result;
            }

            // Longest common subsequence, from the end, so the walk below goes forward.
            var common = new int[linesA.Length + 1][];
            for (var i = 0; i <= linesA.Length; i++)
            {
                common[i] = new int[linesB.Length + 1];
            }

            for (var i = linesA.Length - 1; i >= 0; i--)
            {
                for (var j = linesB.Length - 1; j >= 0; j--)
                {
                    common[i][j] = linesA[i] == linesB[j]
                        ? common[i + 1][j + 1] + 1
                        : Math.Max(common[i + 1][j], common[i][j + 1]);
                }
            }

            var x = 0;
            var y = 0;
            while (x < linesA.Length && y < linesB.Length)
            {
                if (linesA[x] == linesB[y])
                {
                    result.Add(new LineChange { Kind = "same", Text = linesA[x] });
                    x++;
                    y++;
                }
                else if (common[x + 1][y] >= common[x][y + 1])
                {
                    result.Add(new LineChange { Kind = "removed", Text = linesA[x] });
                    x++;
                }
                else
                {
                    result.Add(new LineChange { Kind = "added", Text = linesB[y] });
                    y++;
                }
            }

            while (x < linesA.Length)
            {
                result.Add(new LineChange { Kind = "removed", Text = linesA[x++] });
            }

            while (y < linesB.Length)
            {
                result.Add(new LineChange { Kind = "added", Text = linesB[y++] });
            }

            return result;
        }

        // Every leaf of the report's JSON form, keyed by path. Empty lists and objects are leaves too, so their presence counts.
        private static Dictionary<string, string> Flatten(Report report)
        {
            var node = JsonSerializer.SerializeToNode(report, DumpCodec.JsonOptions) as JsonObject ?? new JsonObject();
            var fields = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var property in node)
            {
                if (BodyKeys.Contains(property.Key, StringComparer.Ordinal))
                {
                    continue;
                }

                Walk(property.Value, property.Key, fields);
            }

            return fields;
        }

        private static void Walk(JsonNode? node, string path, Dictionary<string, string> into)
        {
            switch (node)
            {
                case JsonObject obj when obj.Count > 0:
                    foreach (var property in obj)
                    {
                        Walk(property.Value, path + "." + property.Key, into);
                    }

                    break;
                case JsonArray array when array.Count > 0:
                    for (var i = 0; i < array.Count; i++)
                    {
                        Walk(array[i], path + "[" + i.ToString(System.Globalization.CultureInfo.InvariantCulture) + "]", into);
                    }

                    break;
                case JsonObject:
                    into[path] = "{}";
                    break;
                case JsonArray:
                    into[path] = "[]";
                    break;
                case null:
                    into[path] = "null";
                    break;
                default:
                    into[path] = node.ToJsonString();
                    break;
            }
        }
    }
}
