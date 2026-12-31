// <copyright file="PptReaderTests.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump.Tests
{
    using System.IO;
    using Xunit;

    /// <summary>Tests for presentation comments read from .ppt files. Expected values match LibreOffice's PPTX output.</summary>
    public sealed class PptReaderTests
    {
        /// <summary>WithComments.ppt has one comment by Administrator (initials A), index 1, on the only slide.</summary>
        [Fact]
        public void ReadsTheCommentFromPoiSample()
        {
            var sample = FindFromRepoRoot(Path.Combine("corpus", "files", "poi", "WithComments.ppt"));
            if (sample is null)
            {
                return;
            }

            var report = OleDumper.Dump(sample);

            Assert.Equal("powerpoint", report.Format);
            Assert.Null(report.Error);
            Assert.Empty(report.Notes);
            var comment = Assert.Single(report.SlideComments!);
            Assert.Equal("Administrator", comment.Author);
            Assert.Equal("A", comment.Initials);
            Assert.Equal(1, comment.Index);
            Assert.StartsWith("This is a test comment", comment.Text, System.StringComparison.Ordinal);
        }

        /// <summary>A .doc file is not read as a presentation, and has no slide comments.</summary>
        [Fact]
        public void WordFileHasNoSlideComments()
        {
            var sample = FindFromRepoRoot(Path.Combine("corpus", "files", "libreoffice", "continuous-sections.doc"));
            if (sample is null)
            {
                return;
            }

            var report = OleDumper.Dump(sample);

            Assert.Equal("word", report.Format);
            Assert.Empty(report.SlideComments!);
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
