// <copyright file="BodySegmenterTests.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump.Tests
{
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using Xunit;

    /// <summary>Tests for the annotated body (ADR PLT-0007).</summary>
    public sealed class BodySegmenterTests
    {
        private static readonly string[] SplitKinds = { "text", "commentAnchor", "insertion", "text" };
        private static readonly string[] SplitTexts = { "a", "\u0005", "bc", "d" };

        /// <summary>A comment anchor is its own segment, and a revision covers its characters. The segments cover the body in order.</summary>
        [Fact]
        public void SegmentsSplitAtRevisionsAndAnchors()
        {
            var body = "a\u0005bcd";
            var revisions = new List<Revision>
            {
                new Revision { Kind = "insertion", Author = "X", CpStart = 2, CpEnd = 4, Text = "bc" },
            };
            var comments = new List<Comment> { new Comment { AnchorCp = 1, Text = "note" } };

            var segments = BodySegmenter.Build(body, revisions, comments);

            Assert.Equal(SplitKinds, segments.Select(s => s.Kind).ToArray());
            Assert.Equal(SplitTexts, segments.Select(s => s.Text).ToArray());
            Assert.Equal(0, segments[1].CommentIndex);
            Assert.Equal("X", segments[2].Author);
        }

        /// <summary>A body with no marks is one text segment.</summary>
        [Fact]
        public void PlainBodyIsOneTextSegment()
        {
            var segments = BodySegmenter.Build("hello", new List<Revision>(), new List<Comment>());

            var only = Assert.Single(segments);
            Assert.Equal("text", only.Kind);
            Assert.Equal("hello", only.Text);
        }

        /// <summary>MarkAuthorsTable.doc: 9 insertions (one a paragraph mark), 5 deletions, 3 comment anchors, and the segments give back the plain body.</summary>
        [Fact]
        public void CorpusSegmentsRebuildThePlainBody()
        {
            var sample = FindFromRepoRoot(Path.Combine("corpus", "files", "poi", "MarkAuthorsTable.doc"));
            if (sample is null)
            {
                return;
            }

            var report = OleDumper.Dump(sample, BodyMode.Annotated);

            Assert.Null(report.Body);
            var segments = report.AnnotatedBody!;
            Assert.Equal(9, segments.Count(s => s.Kind == "insertion"));
            Assert.Equal(5, segments.Count(s => s.Kind == "deletion"));
            Assert.Equal(3, segments.Count(s => s.Kind == "commentAnchor"));
            var plain = OleDumper.Dump(sample);
            Assert.Equal(plain.Body, string.Concat(segments.Select(s => s.Text)));
        }

        /// <summary>The plain mode is the default, and it writes no annotated body.</summary>
        [Fact]
        public void PlainModeIsTheDefault()
        {
            var sample = FindFromRepoRoot(Path.Combine("corpus", "files", "poi", "MarkAuthorsTable.doc"));
            if (sample is null)
            {
                return;
            }

            var report = OleDumper.Dump(sample);

            Assert.NotNull(report.Body);
            Assert.Null(report.AnnotatedBody);
        }

        private static string? FindFromRepoRoot(string relative)
        {
            var dir = new DirectoryInfo(System.AppContext.BaseDirectory);
            while (dir is not null)
            {
                var candidate = Path.Combine(dir.FullName, relative);
                if (File.Exists(candidate))
                {
                    return candidate;
                }

                dir = dir.Parent;
            }

            return null;
        }
    }
}
