// <copyright file="DiffOutput.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Net;
    using System.Text;

    /// <summary>Writes a diff of two reports as plain text (for the terminal) or as one self-contained HTML page.</summary>
    internal static class DiffOutput
    {
        private const string Style = @"<style>
body { font-family: system-ui, sans-serif; margin: 2em; color: #1d1d1f; }
h1 { font-size: 1.4em; } h2 { font-size: 1.1em; margin-top: 1.6em; }
table { border-collapse: collapse; width: 100%; font-size: 0.9em; }
th, td { border-bottom: 1px solid #d0d0d5; padding: 0.3em 0.6em; text-align: left; vertical-align: top; }
td code { white-space: pre-wrap; word-break: break-all; }
tr.added td:first-child, span.added { color: #0a6b2a; }
tr.removed td:first-child, span.removed { color: #a4262c; }
tr.changed td:first-child { color: #7a5a00; }
span.added { background: #e6f4ea; display: block; }
span.removed { background: #fbe9ea; display: block; }
span.same { display: block; color: #555; }
pre.body { font-size: 0.9em; line-height: 1.4; white-space: pre-wrap; background: #fafafa; padding: 1em; border: 1px solid #e0e0e0; }
.files .a { color: #0a4da2; } .files .b { color: #7a3d00; }
.none { color: #555; }
</style>
";

        /// <summary>Writes the plain-text summary: the field changes, then the body lines that differ.</summary>
        /// <param name="nameA">The name of the first file.</param>
        /// <param name="nameB">The name of the second file.</param>
        /// <param name="fields">The field changes.</param>
        /// <param name="lines">The body diff, or null when neither report has body text.</param>
        /// <returns>The text.</returns>
        public static string Text(string nameA, string nameB, IReadOnlyList<FieldChange> fields, IReadOnlyList<LineChange>? lines)
        {
            ArgumentNullException.ThrowIfNull(fields);

            var sb = new StringBuilder();
            sb.AppendLine(CultureInfo.InvariantCulture, $"--- {nameA}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"+++ {nameB}");
            if (fields.Count == 0 && (lines is null || lines.All(line => line.Kind == "same")))
            {
                sb.AppendLine("No differences.");
                return sb.ToString();
            }

            sb.AppendLine(CultureInfo.InvariantCulture, $"{fields.Count} field(s) differ.");
            foreach (var change in fields)
            {
                sb.AppendLine(CultureInfo.InvariantCulture, $"{change.Kind,-8} {change.Path}: {change.Before ?? "(absent)"} -> {change.After ?? "(absent)"}");
            }

            if (lines is not null)
            {
                var counts = lines.GroupBy(line => line.Kind).ToDictionary(group => group.Key, group => group.Count());
                sb.AppendLine(CultureInfo.InvariantCulture, $"body: {Count(counts, "same")} same, {Count(counts, "removed")} removed, {Count(counts, "added")} added line(s).");
                foreach (var line in lines.Where(line => line.Kind != "same"))
                {
                    var marker = line.Kind == "removed" ? "-" : "+";
                    sb.AppendLine(CultureInfo.InvariantCulture, $"{marker} {line.Text}");
                }
            }

            return sb.ToString();
        }

        /// <summary>Writes the diff as one HTML page with no scripts and no external files.</summary>
        /// <param name="nameA">The name of the first file.</param>
        /// <param name="nameB">The name of the second file.</param>
        /// <param name="fields">The field changes.</param>
        /// <param name="lines">The body diff, or null when neither report has body text.</param>
        /// <returns>The HTML.</returns>
        public static string Html(string nameA, string nameB, IReadOnlyList<FieldChange> fields, IReadOnlyList<LineChange>? lines)
        {
            ArgumentNullException.ThrowIfNull(fields);

            var sb = new StringBuilder();
            sb.Append("<!DOCTYPE html>\n<html lang=\"en\">\n<head>\n<meta charset=\"utf-8\">\n");
            sb.Append("<title>").Append(Enc(nameA)).Append(" and ").Append(Enc(nameB)).Append(" diff</title>\n");
            sb.Append(Style);
            sb.Append("</head>\n<body>\n");
            sb.Append("<h1>OfficeDump diff</h1>\n");
            sb.Append("<p class=\"files\"><span class=\"a\">").Append(Enc(nameA)).Append("</span> and <span class=\"b\">")
                .Append(Enc(nameB)).Append("</span></p>\n");

            var bodyDiffers = lines is not null && lines.Any(line => line.Kind != "same");
            if (fields.Count == 0 && !bodyDiffers)
            {
                sb.Append("<p class=\"none\">No differences.</p>\n");
            }

            sb.Append("<h2>Fields (").Append(fields.Count.ToString(CultureInfo.InvariantCulture)).Append(" differ)</h2>\n");
            if (fields.Count > 0)
            {
                sb.Append("<table>\n<thead><tr><th>Change</th><th>Field</th><th>").Append(Enc(nameA))
                    .Append("</th><th>").Append(Enc(nameB)).Append("</th></tr></thead>\n<tbody>\n");
                foreach (var change in fields)
                {
                    sb.Append("<tr class=\"").Append(Enc(change.Kind)).Append("\"><td>").Append(Enc(change.Kind))
                        .Append("</td><td><code>").Append(Enc(change.Path)).Append("</code></td><td><code>")
                        .Append(Enc(change.Before ?? "(absent)")).Append("</code></td><td><code>")
                        .Append(Enc(change.After ?? "(absent)")).Append("</code></td></tr>\n");
                }

                sb.Append("</tbody>\n</table>\n");
            }

            if (lines is not null)
            {
                var counts = lines.GroupBy(line => line.Kind).ToDictionary(group => group.Key, group => group.Count());
                sb.Append("<h2>Body text</h2>\n<p>")
                    .Append(Count(counts, "same").ToString(CultureInfo.InvariantCulture)).Append(" same, ")
                    .Append(Count(counts, "removed").ToString(CultureInfo.InvariantCulture)).Append(" removed, ")
                    .Append(Count(counts, "added").ToString(CultureInfo.InvariantCulture)).Append(" added line(s).</p>\n");
                if (bodyDiffers)
                {
                    sb.Append("<pre class=\"body\">\n");
                    foreach (var line in lines)
                    {
                        sb.Append("<span class=\"").Append(Enc(line.Kind)).Append("\">").Append(Enc(line.Text)).Append("</span>\n");
                    }

                    sb.Append("</pre>\n");
                }
            }

            sb.Append("</body>\n</html>\n");
            return sb.ToString();
        }

        private static int Count(Dictionary<string, int> counts, string kind) => counts.TryGetValue(kind, out var n) ? n : 0;

        private static string Enc(string text) => WebUtility.HtmlEncode(text);
    }
}
