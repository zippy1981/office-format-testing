// <copyright file="CommentReaderTests.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump.Tests
{
    using System.IO;
    using System.Linq;
    using Xunit;

    /// <summary>Tests for comments read from .doc files. The expected values match LibreOffice's comments.xml for each file.</summary>
    public sealed class CommentReaderTests
    {
        private static readonly string[] NestedTexts = { "Inner", "Outer", "As in non-range." };
        private static readonly string[] NestedAuthors = { "vmiklos", "vmiklos", "Miklos Vajna" };

        /// <summary>comments-nested.doc has a reply tree and a range comment. LibreOffice lists three comments.</summary>
        [Fact]
        public void ReadsNestedCommentsFromLibreOfficeSample()
        {
            var sample = FindFromRepoRoot(Path.Combine("corpus", "files", "libreoffice", "comments-nested.doc"));
            if (sample is null)
            {
                return;
            }

            var report = OleDumper.Dump(sample);

            Assert.Null(report.Error);
            Assert.Equal(NestedTexts, report.Comments!.Select(c => c.Text).ToArray());
            Assert.Equal(NestedAuthors, report.Comments!.Select(c => c.Author).ToArray());
        }

        /// <summary>MarkAuthorsTable.doc has three comments. Two authors have a single-space name, which must survive.</summary>
        [Fact]
        public void ReadsCommentAuthorsIncludingSpaceOnlyName()
        {
            var sample = FindFromRepoRoot(Path.Combine("corpus", "files", "poi", "MarkAuthorsTable.doc"));
            if (sample is null)
            {
                return;
            }

            var report = OleDumper.Dump(sample);

            Assert.Equal(3, report.Comments!.Count);
            Assert.Equal("Ryan Lauck", report.Comments![0].Author);
            Assert.Equal(" ", report.Comments![1].Author);
            Assert.Equal("Who are the Project Managers?", report.Comments![1].Text);
        }

        /// <summary>A file with no comments reads no comments and no notes about them.</summary>
        [Fact]
        public void FileWithoutCommentsHasNone()
        {
            var sample = FindFromRepoRoot(Path.Combine("corpus", "files", "libreoffice", "continuous-sections.doc"));
            if (sample is null)
            {
                return;
            }

            var report = OleDumper.Dump(sample);

            Assert.Empty(report.Comments!);
            Assert.DoesNotContain(report.Fib!.Notes, n => n.Contains("comment", System.StringComparison.OrdinalIgnoreCase));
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
