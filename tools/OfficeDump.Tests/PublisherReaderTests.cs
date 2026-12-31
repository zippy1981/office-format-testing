// <copyright file="PublisherReaderTests.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump.Tests
{
    using System.IO;
    using Xunit;

    /// <summary>
    /// Tests for Publisher (.pub) detection. The content is not parsed: Microsoft publishes no Publisher specification.
    /// The versions come from the Contents header, as libmspub reads them.
    /// </summary>
    public sealed class PublisherReaderTests
    {
        /// <summary>Sample.pub has the 2002 header, and the dump reports the file as Publisher without reading its content.</summary>
        [Fact]
        public void DetectsPublisher2002Sample()
        {
            var sample = FindSample("Sample.pub");
            if (sample is null)
            {
                return;
            }

            var report = OleDumper.Dump(sample);

            Assert.Equal("publisher", report.Format);
            Assert.Equal(PublisherVersion.Publisher2002, report.PublisherVersion);
            Assert.Equal("0x2C", report.PublisherVersionRaw);
            Assert.Null(report.Error);
            Assert.Contains(report.Notes, n => n.Contains("not parsed", System.StringComparison.Ordinal));
        }

        /// <summary>Sample2000.pub has the 2000 header.</summary>
        [Fact]
        public void DetectsPublisher2000Sample()
        {
            var sample = FindSample("Sample2000.pub");
            if (sample is null)
            {
                return;
            }

            var report = OleDumper.Dump(sample);

            Assert.Equal(PublisherVersion.Publisher2000, report.PublisherVersion);
            Assert.Equal("0x22", report.PublisherVersionRaw);
        }

        /// <summary>A damaged Publisher file is reported as an error, not a crash.</summary>
        [Fact]
        public void DamagedPublisherFileIsReported()
        {
            var sample = FindSample("clusterfuzz-testcase-minimized-POIHPBFFuzzer-4701121678278656.pub");
            if (sample is null)
            {
                return;
            }

            var report = OleDumper.Dump(sample);

            Assert.NotNull(report.Error);
            Assert.Null(report.Format);
        }

        // Publisher samples are not committed. They are read from the gitignored artifacts/pub-samples folder, if present.
        private static string? FindSample(string name)
        {
            var dir = new DirectoryInfo(System.AppContext.BaseDirectory);
            while (dir is not null)
            {
                var candidate = Path.Combine(dir.FullName, "artifacts", "pub-samples", name);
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
