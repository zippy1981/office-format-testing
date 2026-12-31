// <copyright file="HeadersOnlyTests.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump.Tests
{
    using System.IO;
    using System.Linq;
    using System.Text.Json.Nodes;
    using Xunit;

    /// <summary>Tests for <c>--headers-only</c>: the structure and header fields, with no body, revisions or comments.</summary>
    public sealed class HeadersOnlyTests
    {
        private const string RevisionSample = "poi/MarkAuthorsTable.doc";

        /// <summary>The keys the schema requires are present, and the four content keys are left out, not written empty.</summary>
        [Fact]
        public void OmitsContentKeysInJson()
        {
            var path = FindCorpusFile(RevisionSample);
            if (path is null)
            {
                return;
            }

            var report = OleDumper.Dump(path, BodyMode.Plain, headersOnly: true);
            var json = JsonNode.Parse(DumpCodec.Write(report, DumpFormat.Json))!.AsObject();

            foreach (var key in new[] { "file", "entries", "notes", "format", "fib" })
            {
                Assert.True(json.ContainsKey(key), $"missing key {key}");
            }

            foreach (var key in new[] { "revisions", "comments", "cellComments", "slideComments" })
            {
                Assert.False(json.ContainsKey(key), $"key {key} should not be written in headers-only mode");
            }
        }

        /// <summary>The body, revisions and comments are not read in headers-only mode, while the FIB and its revision authors are.</summary>
        [Fact]
        public void OmitsBodyRevisionsAndCommentsButKeepsFib()
        {
            var path = FindCorpusFile(RevisionSample);
            if (path is null)
            {
                return;
            }

            var full = OleDumper.Dump(path);
            var headers = OleDumper.Dump(path, BodyMode.Plain, headersOnly: true);

            Assert.NotEmpty(full.Revisions!);
            Assert.NotNull(full.Body);
            Assert.Null(headers.Revisions);
            Assert.Null(headers.Comments);
            Assert.Null(headers.Body);
            Assert.Null(headers.AnnotatedBody);
            Assert.NotNull(headers.Fib);
            Assert.Equal(full.Fib!.NFib, headers.Fib!.NFib);
            Assert.Equal(full.Fib.RevisionAuthors, headers.Fib.RevisionAuthors);
            Assert.Equal(full.Entries.Count, headers.Entries.Count);
        }

        /// <summary>The annotated body is also omitted when the mode asks for it.</summary>
        [Fact]
        public void AnnotatedModeIsIgnoredWhenHeadersOnly()
        {
            var path = FindCorpusFile(RevisionSample);
            if (path is null)
            {
                return;
            }

            var headers = OleDumper.Dump(path, BodyMode.Annotated, headersOnly: true);

            Assert.Null(headers.AnnotatedBody);
            Assert.Null(headers.Body);
        }

        private static string? FindCorpusFile(string relative)
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "corpus", "files")))
            {
                dir = dir.Parent;
            }

            var path = dir is null ? null : Path.Combine(dir.FullName, "corpus", "files", relative);
            return path is not null && File.Exists(path) ? path : null;
        }
    }
}
