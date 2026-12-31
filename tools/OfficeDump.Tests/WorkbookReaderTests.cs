// <copyright file="WorkbookReaderTests.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump.Tests
{
    using System.IO;
    using System.Linq;
    using Xunit;

    /// <summary>Tests for cell comments read from .xls workbooks. Expected values match POI's tests and LibreOffice's output.</summary>
    public sealed class WorkbookReaderTests
    {
        private static readonly string[] SimpleTexts =
        {
            "Yegor Kozlov:\nfirst cell",
            "Yegor Kozlov:\nsecond cell",
            "Yegor Kozlov:\nthird cell",
        };

        private static readonly string[] SimpleCells = { "B1", "B2", "B3" };

        private static readonly string[] SecondCells = { "A1", "A3", "A4" };

        /// <summary>SimpleWithComments.xls: POI's TestExcelExtractor expects these three comments on B1 to B3.</summary>
        [Fact]
        public void ReadsCommentsFromPoiSimpleWorkbook()
        {
            var sample = FindFromRepoRoot(Path.Combine("corpus", "files", "poi", "SimpleWithComments.xls"));
            if (sample is null)
            {
                return;
            }

            var report = OleDumper.Dump(sample);

            Assert.Equal("excel", report.Format);
            Assert.Null(report.Error);
            Assert.Empty(report.Notes);
            Assert.Equal(SimpleCells, report.CellComments!.Select(c => c.Cell).ToArray());
            Assert.Equal(SimpleTexts, report.CellComments!.Select(c => c.Text).ToArray());
            Assert.All(report.CellComments!, c => Assert.Equal("Yegor Kozlov", c.Author));
            Assert.All(report.CellComments!, c => Assert.Equal("Sheet1", c.Sheet));
        }

        /// <summary>comments.xls: comments on A1, A3, and A4, by Sven Nissel. LibreOffice shows the cells and texts.</summary>
        [Fact]
        public void ReadsCommentsWithAuthorsFromPoiWorkbook()
        {
            var sample = FindFromRepoRoot(Path.Combine("corpus", "files", "poi", "comments.xls"));
            if (sample is null)
            {
                return;
            }

            var report = OleDumper.Dump(sample);

            Assert.Equal(SecondCells, report.CellComments!.Select(c => c.Cell).ToArray());
            Assert.All(report.CellComments!, c => Assert.Equal("Sven Nissel", c.Author));
            Assert.Equal("comment top row1 (index0)\n", report.CellComments![0].Text);
        }

        /// <summary>A Word file is not read as a workbook, and has no cell comments.</summary>
        [Fact]
        public void WordFileHasNoCellComments()
        {
            var sample = FindFromRepoRoot(Path.Combine("corpus", "files", "libreoffice", "continuous-sections.doc"));
            if (sample is null)
            {
                return;
            }

            var report = OleDumper.Dump(sample);

            Assert.Equal("word", report.Format);
            Assert.Empty(report.CellComments!);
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
