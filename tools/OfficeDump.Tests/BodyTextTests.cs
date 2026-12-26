// <copyright file="BodyTextTests.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump.Tests
{
    using System.IO;
    using Xunit;

    /// <summary>Tests for the main document text in the dump.</summary>
    public sealed class BodyTextTests
    {
        /// <summary>The body is exactly ccpText characters long, and starts with the document's first text.</summary>
        [Fact]
        public void BodyHasCcpTextCharactersFromPoiSample()
        {
            var sample = FindFromRepoRoot(Path.Combine("corpus", "files", "poi", "MarkAuthorsTable.doc"));
            if (sample is null)
            {
                return;
            }

            var report = OleDumper.Dump(sample);

            Assert.NotNull(report.Body);
            Assert.Equal(report.Fib!.CcpText, report.Body!.Length);
            Assert.StartsWith("\u000bThe Lifecycle of a Project", report.Body, System.StringComparison.Ordinal);
        }

        /// <summary>8-bit text is decoded as Windows-1252: byte 0x92 is a right single quote, as LibreOffice reads it.</summary>
        [Fact]
        public void EightBitTextIsWindows1252()
        {
            var sample = FindFromRepoRoot(Path.Combine("corpus", "files", "poi", "FloatingPictures.doc"));
            if (sample is null)
            {
                return;
            }

            var body = OleDumper.Dump(sample).Body!;

            Assert.Contains('\u2019', body);
            Assert.DoesNotContain('\u0092', body);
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
