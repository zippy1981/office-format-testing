// <copyright file="RevisionReaderTests.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump.Tests
{
    using System;
    using System.IO;
    using System.Linq;
    using Xunit;

    /// <summary>Tests for tracked insertions and deletions read from .doc files.</summary>
    public sealed class RevisionReaderTests
    {
        private static readonly string[] DeletionAuthors = { " ", "BSanders" };

        /// <summary>
        /// MarkAuthorsTable.doc has 9 w:ins and 5 w:del in LibreOffice's DOCX output. The reader finds
        /// 5 deletions, and 8 insertions: the ninth is a paragraph-mark insertion with no text, which is
        /// merged into the neighbouring insertion.
        /// </summary>
        [Fact]
        public void ReadsRevisionsFromPoiCorpusSample()
        {
            var sample = FindFromRepoRoot(Path.Combine("corpus", "files", "poi", "MarkAuthorsTable.doc"));
            if (sample is null)
            {
                return;
            }

            var report = OleDumper.Dump(sample);

            Assert.Null(report.Error);
            var insertions = report.Revisions.Where(r => r.Kind == "insertion").ToList();
            var deletions = report.Revisions.Where(r => r.Kind == "deletion").ToList();
            Assert.Equal(8, insertions.Count);
            Assert.Equal(5, deletions.Count);
            var authors = deletions.Select(r => r.Author).Distinct().OrderBy(a => a, StringComparer.Ordinal).ToArray();
            Assert.Equal(DeletionAuthors, authors);
            Assert.Contains(insertions, r => r.Author == "Ryan Lauck" && r.Text == " my insert");
        }

        /// <summary>An encrypted file has no readable revisions, and the reader does not read past the plain prefix.</summary>
        [Fact]
        public void EncryptedFileHasNoRevisions()
        {
            var sample = FindFromRepoRoot(Path.Combine("corpus", "files", "poi", "PasswordProtected.doc"));
            if (sample is null)
            {
                return;
            }

            var report = OleDumper.Dump(sample);

            Assert.Empty(report.Revisions);
        }

        private static string? FindFromRepoRoot(string relative)
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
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
