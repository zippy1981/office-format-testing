// <copyright file="ReportDiffTests.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Xunit;

    /// <summary>Tests for the diff command: field changes, body lines, and the HTML page.</summary>
    public sealed class ReportDiffTests
    {
        private static readonly string[] ExpectedLines = { "same:one", "removed:two", "added:TWO", "same:three" };

        /// <summary>Two identical reports have no field changes.</summary>
        [Fact]
        public void IdenticalReportsHaveNoFieldChanges()
        {
            var a = new Report { File = "a.doc", Format = "word", Body = "one" };
            var b = new Report { File = "a.doc", Format = "word", Body = "one" };

            Assert.Empty(ReportDiff.CompareFields(a, b));
        }

        /// <summary>A changed field gives its path and both values as JSON text.</summary>
        [Fact]
        public void ChangedFieldIsReportedWithBothValues()
        {
            var a = new Report { Format = "word" };
            var b = new Report { Format = "excel" };

            var change = Assert.Single(ReportDiff.CompareFields(a, b));
            Assert.Equal("format", change.Path);
            Assert.Equal("changed", change.Kind);
            Assert.Equal("\"word\"", change.Before);
            Assert.Equal("\"excel\"", change.After);
        }

        /// <summary>A key that is present in only one report is added or removed, not changed.</summary>
        [Fact]
        public void PresenceOfAKeyIsAddedOrRemoved()
        {
            var a = new Report { Format = null };
            var b = new Report { Format = "word" };

            var change = Assert.Single(ReportDiff.CompareFields(a, b));
            Assert.Equal("added", change.Kind);
            Assert.Null(change.Before);
        }

        /// <summary>The body is compared by line, not as a field, so it does not appear in the field changes.</summary>
        [Fact]
        public void BodyIsNotAFieldChange()
        {
            var a = new Report { Body = "one" };
            var b = new Report { Body = "two" };

            Assert.Empty(ReportDiff.CompareFields(a, b));
        }

        /// <summary>A list item that is inserted at the start shows as removed and added lines, keeping the common lines.</summary>
        [Fact]
        public void LineDiffKeepsCommonLines()
        {
            var lines = ReportDiff.DiffLines("one\rtwo\rthree", "one\rTWO\rthree");

            Assert.Equal(
                ExpectedLines,
                lines.Select(line => line.Kind + ":" + line.Text).ToArray());
        }

        /// <summary>Carriage returns and line feeds both end a line, so a Word body and a text body compare the same way.</summary>
        [Fact]
        public void LineDiffTreatsBothLineEndingsAsBreaks()
        {
            var lines = ReportDiff.DiffLines("a\r\nb", "a\nb");

            Assert.All(lines, line => Assert.Equal("same", line.Kind));
            Assert.Equal(2, lines.Count);
        }

        /// <summary>A headers-only JSON file has no content lists after import, and a full one has them empty, so the two differ.</summary>
        [Fact]
        public void ImportKeepsAbsentContentListsAbsent()
        {
            var headers = new Report { File = "a.doc", Format = "word" };
            headers.RemoveContentLists();
            var full = new Report { File = "a.doc", Format = "word" };
            full.InitContentLists();

            var readHeaders = DumpCodec.Read(DumpCodec.Write(headers, DumpFormat.Json), DumpFormat.Json);
            var readFull = DumpCodec.Read(DumpCodec.Write(full, DumpFormat.Json), DumpFormat.Json);

            Assert.Null(readHeaders.Revisions);
            Assert.Empty(readFull.Revisions!);
            Assert.NotEmpty(ReportDiff.CompareFields(readHeaders, readFull));
        }

        /// <summary>The plain body of an annotated report is its segments, joined in order.</summary>
        [Fact]
        public void PlainBodyJoinsAnnotatedSegments()
        {
            var report = new Report
            {
                AnnotatedBody = new List<BodySegment>
                {
                    new BodySegment { Kind = "text", Text = "Hello " },
                    new BodySegment { Kind = "deletion", Text = "old " },
                    new BodySegment { Kind = "insertion", Text = "world" },
                },
            };

            Assert.Equal("Hello old world", ReportDiff.PlainBody(report));
        }

        /// <summary>The HTML page escapes the text, so a body with markup is shown as text.</summary>
        [Fact]
        public void HtmlEscapesFieldsAndBody()
        {
            var lines = ReportDiff.DiffLines("<b>x</b>", "<b>y</b>");
            var html = DiffOutput.Html("a<.doc", "b.doc", new List<FieldChange>(), lines);

            Assert.Contains("&lt;b&gt;x&lt;/b&gt;", html, StringComparison.Ordinal);
            Assert.Contains("a&lt;.doc", html, StringComparison.Ordinal);
            Assert.DoesNotContain("<b>x</b>", html, StringComparison.Ordinal);
            Assert.DoesNotContain("<script", html, StringComparison.Ordinal);
        }

        /// <summary>The text summary lists the field changes and the body lines that differ, and says so when nothing differs.</summary>
        [Fact]
        public void TextSummaryListsChangesOrSaysNoDifferences()
        {
            var same = DiffOutput.Text("a.doc", "b.doc", new List<FieldChange>(), null);
            Assert.Contains("No differences.", same, StringComparison.Ordinal);

            var fields = new List<FieldChange>
            {
                new FieldChange { Path = "fib.nFib", Kind = "changed", Before = "\"0x00C1\"", After = "\"0x0101\"" },
            };
            var text = DiffOutput.Text("a.doc", "b.doc", fields, ReportDiff.DiffLines("x", "y"));
            Assert.Contains("fib.nFib", text, StringComparison.Ordinal);
            Assert.Contains("- x", text, StringComparison.Ordinal);
            Assert.Contains("+ y", text, StringComparison.Ordinal);
        }
    }
}
