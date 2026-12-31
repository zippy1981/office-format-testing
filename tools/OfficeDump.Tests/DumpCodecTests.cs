// <copyright file="DumpCodecTests.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump.Tests
{
    using System;
    using System.IO;
    using Xunit;

    /// <summary>Round-trip tests for the JSON, XML, and YAML dump formats.</summary>
    public sealed class DumpCodecTests
    {
        /// <summary>A report with every kind of value: strings, numbers, booleans, nulls, and control characters.</summary>
        /// <param name="name">The test input.</param>
        [Theory]
        [InlineData("json")]
        [InlineData("xml")]
        [InlineData("yaml")]
        public void RoundTripsFullReport(string name)
        {
            var format = Parse(name);
            var original = SampleReport();

            AssertRoundTrip(original, format);
        }

        /// <summary>A file that could not be read keeps its error and has no FIB.</summary>
        /// <param name="name">The test input.</param>
        [Theory]
        [InlineData("json")]
        [InlineData("xml")]
        [InlineData("yaml")]
        public void RoundTripsErrorOnlyReport(string name)
        {
            var format = Parse(name);
            var original = new Report { File = "bad.doc", Error = "not a readable compound file: x" };

            AssertRoundTrip(original, format);
        }

        /// <summary>An encrypted FIB has fewer fields, and the missing ones stay null.</summary>
        /// <param name="name">The test input.</param>
        [Theory]
        [InlineData("json")]
        [InlineData("xml")]
        [InlineData("yaml")]
        public void RoundTripsEncryptedFibWithNullFields(string name)
        {
            var format = Parse(name);
            var original = new Report
            {
                File = "enc.doc",
                Fib = new FibInfo { WIdent = "0xA5EC", NFib = "0x00C1", FEncrypted = true, FWhichTblStm = "1Table" },
            };
            original.Fib.Notes.Add("fEncrypted is 1: only the first 68 bytes are plain (2.2.6); later FIB fields are not read");

            AssertRoundTrip(original, format);

            var read = DumpCodec.Read(DumpCodec.Write(original, format), format);
            Assert.Null(read.Fib!.CcpText);
            Assert.True(read.Fib.FEncrypted);
        }

        /// <summary>XML cannot carry control characters, so such names are base64 encoded and come back unchanged.</summary>
        [Fact]
        public void XmlKeepsControlCharactersInEntryNames()
        {
            var original = new Report { File = "x.doc" };
            original.Entries.Add(new DumpEntry { Name = "\u0005SummaryInformation", Kind = "stream", Size = 4096 });

            AssertRoundTrip(original, DumpFormat.Xml);

            var read = DumpCodec.Read(DumpCodec.Write(original, DumpFormat.Xml), DumpFormat.Xml);
            Assert.Equal("\u0005SummaryInformation", read.Entries[0].Name);
        }

        /// <summary>A whitespace-only string, such as a single-space author name, survives XML.</summary>
        [Fact]
        public void XmlKeepsWhitespaceOnlyStrings()
        {
            var original = new Report { File = "x.doc" };
            original.Fib = new FibInfo { WIdent = "0xA5EC" };
            original.Fib.SetRevisionAuthors(new System.Collections.Generic.List<string> { "Unknown", " ", "Ryan Lauck" });

            AssertRoundTrip(original, DumpFormat.Xml);
        }

        /// <summary>
        /// A carriage return in text (a paragraph mark in a revision or comment) must come back as a carriage return.
        /// XML parsers and YAML block scalars both turn it into a line feed unless the writer escapes it.
        /// </summary>
        /// <param name="name">The format name: json, xml, or yaml.</param>
        [Theory]
        [InlineData("json")]
        [InlineData("xml")]
        [InlineData("yaml")]
        public void RoundTripsCarriageReturnInRevisionText(string name)
        {
            var format = Parse(name);
            var original = new Report { File = "x.doc" };
            original.InitContentLists();
            original.Revisions!.Add(new Revision
            {
                Kind = "insertion",
                Author = " ",
                CpStart = 1653,
                CpEnd = 1695,
                Text = "\rAdding something else for tracked changes",
            });

            var read = DumpCodec.Read(DumpCodec.Write(original, format), format);

            Assert.Equal("\rAdding something else for tracked changes", read.Revisions![0].Text);
        }

        /// <summary>Malformed input is reported as FormatException, not as a crash.</summary>
        /// <param name="name">The format name: json, xml, or yaml.</param>
        /// <param name="text">The malformed dump text.</param>
        [Theory]
        [InlineData("json", "{ not json")]
        [InlineData("xml", "<report><unclosed>")]
        [InlineData("xml", "<other type=\"object\"/>")]
        [InlineData("xml", "<report type=\"object\"><fib type=\"weird\"/></report>")]
        [InlineData("yaml", "file: [unclosed")]
        public void RejectsMalformedDump(string name, string text)
        {
            var format = Parse(name);
            Assert.Throws<FormatException>(() => DumpCodec.Read(text, format));
        }

        /// <summary>The importer picks the format from the file name.</summary>
        /// <param name="path">The dump file name.</param>
        /// <param name="name">The format the extension should give.</param>
        [Theory]
        [InlineData("dump.json", "json")]
        [InlineData("dump.XML", "xml")]
        [InlineData("dump.yaml", "yaml")]
        [InlineData("dump.yml", "yaml")]
        public void FormatFromExtension(string path, string name)
        {
            Assert.Equal(Parse(name), DumpCodec.FormatFromPath(path));
        }

        /// <summary>An unknown extension gives no format.</summary>
        [Fact]
        public void UnknownExtensionHasNoFormat()
        {
            Assert.Null(DumpCodec.FormatFromPath("dump.txt"));
        }

        private static DumpFormat Parse(string name) => Enum.Parse<DumpFormat>(name, ignoreCase: true);

        // Writes the report in a format, reads it back, and checks that the JSON of both matches.
        private static void AssertRoundTrip(Report original, DumpFormat format)
        {
            var text = DumpCodec.Write(original, format);
            var read = DumpCodec.Read(text, format);

            var expected = DumpCodec.Write(original, DumpFormat.Json);
            var actual = DumpCodec.Write(read, DumpFormat.Json);
            Assert.Equal(expected, actual);
        }

        private static Report SampleReport()
        {
            var report = new Report { File = "hello.doc" };
            report.Entries.Add(new DumpEntry { Name = "WordDocument", Kind = "stream", Size = 9216 });
            report.Entries.Add(new DumpEntry { Name = "ObjectPool/", Kind = "storage" });
            report.Entries.Add(new DumpEntry { Name = "ObjectPool/_1234/\u0003ObjInfo", Kind = "stream", Size = 6 });
            report.Fib = new FibInfo
            {
                WIdent = "0xA5EC",
                NFib = "0x00C1",
                FDot = false,
                FEncrypted = false,
                FWhichTblStm = "1Table",
                CQuickSaves = 0,
                CbRgFcLcb = 5,
                CswNew = 5,
                NFibNew = "0x0112",
                EffectiveNFib = "0x0112",
                CbMac = 9216,
                CcpText = 38,
                CcpAtn = 0,
            };
            report.Fib.Notes.Add("FibBase.nFib is 0x00C1 but FibRgCswNew.nFibNew is 0x0112; 2.5.14 uses nFibNew");
            return report;
        }
    }
}
