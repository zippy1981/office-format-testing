// <copyright file="FibReaderTests.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump.Tests
{
    using System;
    using System.Buffers.Binary;
    using System.IO;
    using Xunit;

    /// <summary>Unit tests for <see cref="FibReader"/> and the sample-file dump.</summary>
    public sealed class FibReaderTests
    {
        private const ushort DefaultNFib = 0xC1;
        private const int CbRgFcLcbBaseOffset = 154;
        private const int CbRgFcLcbOffset = 152;
        private static readonly string[] ExpectedAuthors = { "Ann", "Bo" };
        private static readonly string[] PoiAuthors = { "Unknown", "BSanders", " ", "Ryan Lauck" };

        /// <summary>A wrong wIdent is rejected.</summary>
        [Fact]
        public void RejectsWrongWIdent()
        {
            var data = BuildFib();
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(0), 0xCFD0);

            var (fib, error) = FibReader.Read(data);

            Assert.Null(fib);
            Assert.Contains("expected 0xA5EC", error, StringComparison.Ordinal);
        }

        /// <summary>A stream too short for the FIB is rejected.</summary>
        [Fact]
        public void RejectsShortStream()
        {
            var (fib, error) = FibReader.Read(new byte[10]);

            Assert.Null(fib);
            Assert.Contains("too short", error, StringComparison.Ordinal);
        }

        /// <summary>When cswNew is zero, the FIB base nFib applies (2.5.14).</summary>
        [Fact]
        public void UsesFibBaseNFibWhenCswNewIsZero()
        {
            var (fib, error) = FibReader.Read(BuildFib(nFib: 0x0101, cswNew: 0));

            Assert.Null(error);
            Assert.NotNull(fib);
            Assert.Equal("0x0101", fib!.NFib);
            Assert.Equal("0x0101", fib.EffectiveNFib);
            Assert.Equal(WordFibVersion.Word2002, fib.Version);
            var note = Assert.Single(fib.Notes);
            Assert.Contains("2.7.1", note, StringComparison.Ordinal);
        }

        /// <summary>When cswNew is non-zero, nFibNew is the real version (2.5.14).</summary>
        [Fact]
        public void UsesNFibNewWhenCswNewIsNonZero()
        {
            var (fib, _) = FibReader.Read(BuildFib(nFib: 0x0101, cbRgFcLcb: 0x88, cswNew: 1, nFibNew: 0x010C));

            Assert.NotNull(fib);
            Assert.Equal("0x010C", fib!.NFibNew);
            Assert.Equal("0x010C", fib.EffectiveNFib);
            Assert.Contains(fib.Notes, n => n.Contains("2.5.14 uses nFibNew", StringComparison.Ordinal));
        }

        /// <summary>An nFibNew value outside the list in 2.5.11 is reported.</summary>
        [Fact]
        public void ReportsUnknownNFibNew()
        {
            var (fib, _) = FibReader.Read(BuildFib(cswNew: 1, nFibNew: 0x0999));

            Assert.NotNull(fib);
            Assert.Contains(fib!.Notes, n => n.Contains("not one of the values listed in 2.5.11", StringComparison.Ordinal));
        }

        /// <summary>The main document CP count is read from FibRgLw97.</summary>
        [Fact]
        public void ReadsCpCountsFromFibRgLw97()
        {
            var (fib, _) = FibReader.Read(BuildFib(ccpText: 38));

            Assert.NotNull(fib);
            Assert.Equal(38, fib!.CcpText);
        }

        /// <summary>Flag bits are read least significant bit first, in spec order.</summary>
        [Fact]
        public void ReadsFlagBitsLeastSignificantFirst()
        {
            var data = BuildFib();

            // Bit 9 is fWhichTblStm (G), bit 8 is fEncrypted (F), bit 15 is fObfuscated (M).
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(0x0A), (1 << 9) | (1 << 8) | (1 << 15));

            var (fib, _) = FibReader.Read(data);

            Assert.NotNull(fib);
            Assert.Equal("1Table", fib!.FWhichTblStm);
            Assert.True(fib.FEncrypted);
            Assert.True(fib.FObfuscated);
            Assert.False(fib.FDot);
        }

        /// <summary>The LibreOffice-generated sample reads correctly, when it is present.</summary>
        [Fact]
        public void ReadsSampleFileWhenPresent()
        {
            var sample = FindSample("hello.doc");
            if (sample is null)
            {
                // artifacts/ is not committed; without a sample there is nothing to check.
                return;
            }

            var report = OleDumper.Dump(sample);

            Assert.Null(report.Error);
            Assert.NotNull(report.Fib);
            Assert.Equal("0xA5EC", report.Fib!.WIdent);
            Assert.Equal("1Table", report.Fib.FWhichTblStm);
            Assert.Equal(38, report.Fib.CcpText);
            Assert.Contains(report.Entries, e => e.Name == "WordDocument");
        }

        /// <summary>An encrypted file does not expose FIB fields past byte 68 (2.2.6).</summary>
        [Fact]
        public void DoesNotReadCountsPastPlainPrefixWhenEncrypted()
        {
            var data = BuildFib(ccpText: 38);
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(0x0A), 1 << 8);

            var (fib, error) = FibReader.Read(data);

            Assert.Null(error);
            Assert.NotNull(fib);
            Assert.True(fib!.FEncrypted);
            Assert.Null(fib.CcpText);
            Assert.Null(fib.CswNew);
            Assert.Contains(fib.Notes, n => n.Contains("only the first 68 bytes", StringComparison.Ordinal));
        }

        /// <summary>A file that is not a compound file is reported, not thrown.</summary>
        [Fact]
        public void ReportsDamagedCompoundFileInsteadOfThrowing()
        {
            var path = Path.Combine(Path.GetTempPath(), $"officedump-{Guid.NewGuid():N}.doc");
            try
            {
                File.WriteAllBytes(path, new byte[] { 0xFF, 0x20, 0x00, 0x00, 0x01, 0x02, 0x03, 0x04 });

                var report = OleDumper.Dump(path);

                Assert.NotNull(report.Error);
                Assert.Contains("not a readable compound file", report.Error, StringComparison.Ordinal);
                Assert.Null(report.Fib);
            }
            finally
            {
                File.Delete(path);
            }
        }

        /// <summary>The author names come from SttbfRMark, which the FIB points at through FibRgFcLcb97.</summary>
        [Fact]
        public void ReadsRevisionAuthorsFromSttbfRMark()
        {
            var sttbf = BuildSttbf("Ann", "Bo");
            var word = BuildFibWithRMark(136, fc: 0, lcb: (uint)sttbf.Length);

            var (fib, error) = FibReader.Read(word);
            FibReader.ReadRevisionAuthors(word, sttbf, fib!);

            Assert.Null(error);
            Assert.Equal(ExpectedAuthors, fib!.RevisionAuthors);
        }

        /// <summary>An SttbfRMark that runs past the table stream is reported, not read.</summary>
        [Fact]
        public void ReportsSttbfRMarkOutsideTableStream()
        {
            var sttbf = BuildSttbf("Ann");
            var word = BuildFibWithRMark(136, fc: 0, lcb: (uint)sttbf.Length + 100);

            var (fib, _) = FibReader.Read(word);
            FibReader.ReadRevisionAuthors(word, sttbf, fib!);

            Assert.Null(fib!.RevisionAuthors);
            Assert.Contains(fib.Notes, n => n.Contains("outside the table stream", StringComparison.Ordinal));
        }

        /// <summary>The POI sample has four revision authors, which POI's own test expects.</summary>
        [Fact]
        public void ReadsPoiRevisionAuthorsFromCorpus()
        {
            var sample = FindFromRepoRoot(Path.Combine("corpus", "files", "poi", "MarkAuthorsTable.doc"));
            if (sample is null)
            {
                return;
            }

            var report = OleDumper.Dump(sample);

            Assert.Null(report.Error);
            Assert.Equal(PoiAuthors, report.Fib!.RevisionAuthors);
        }

        /// <summary>nFib 0x00C1 with cswNew 0 is Word 97, with no note (2.5.2 and 2.7.1).</summary>
        [Fact]
        public void NamesWord97WithoutNote()
        {
            var (fib, error) = FibReader.Read(BuildFib(nFib: 0x00C1));

            Assert.Null(error);
            Assert.Equal(WordFibVersion.Word97, fib!.Version);
            Assert.Empty(fib.Notes);
        }

        /// <summary>nFibNew 0x010C with cswNew non-zero is Word 2003, and the name follows nFibNew (2.5.14).</summary>
        [Fact]
        public void NamesWord2003FromNFibNew()
        {
            var (fib, _) = FibReader.Read(BuildFib(nFib: 0x00C1, cbRgFcLcb: 0x88, cswNew: 1, nFibNew: 0x010C));

            Assert.Equal(WordFibVersion.Word2003, fib!.Version);
            Assert.Equal("0x010C", fib.NFibNew);
        }

        /// <summary>A version value that no row lists is Unknown, and the raw value is kept.</summary>
        [Fact]
        public void UnlistedVersionIsUnknownWithRawValue()
        {
            var (fib, _) = FibReader.Read(BuildFib(nFib: 0x00C1, cbRgFcLcb: 0x88, cswNew: 1, nFibNew: 0x0999));

            Assert.Equal(WordFibVersion.Unknown, fib!.Version);
            Assert.Equal("0x0999", fib.NFibNew);
        }

        /// <summary>The second flag byte gives fWord97Saved (bit 4) and fWord2000Saved (bit 5), and csw, cslw and nFibBack are read.</summary>
        [Fact]
        public void ReadsSavedFlagsAndSizes()
        {
            var data = BuildFib(nFib: 0x0101);
            data[0x13] = 0x30;
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(0x0C), 0x00BF);
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(62), 22);

            var (fib, _) = FibReader.Read(data);

            Assert.True(fib!.FWord97Saved);
            Assert.True(fib.FWord2000Saved);
            Assert.Equal(14, fib.Csw);
            Assert.Equal(22, fib.Cslw);
            Assert.Equal("0x00BF", fib.NFibBack);
        }

        /// <summary>The 16-bit value at 0x5BC is read when the stream reaches it, and is null when it does not.</summary>
        [Fact]
        public void ReadsNFibAt0x5BCOnlyWhenPresent()
        {
            var wide = new byte[0x5C0];
            BuildFib(nFib: 0x0101).CopyTo(wide, 0);
            BinaryPrimitives.WriteUInt16LittleEndian(wide.AsSpan(0x5BC), 0x0101);

            var (withValue, _) = FibReader.Read(wide);
            var (withoutValue, _) = FibReader.Read(BuildFib(nFib: 0x0101));

            Assert.Equal("0x0101", withValue!.NFibAt0x5BC);
            Assert.Null(withoutValue!.NFibAt0x5BC);
        }

        // Builds a sttbf (2.9.290) holding the given names.
        private static byte[] BuildSttbf(params string[] names)
        {
            var bytes = new System.Collections.Generic.List<byte>();
            bytes.AddRange(new byte[] { 0xFF, 0xFF });
            bytes.AddRange(BitConverter.GetBytes((ushort)names.Length));
            bytes.AddRange(new byte[] { 0, 0 });
            foreach (var name in names)
            {
                bytes.AddRange(BitConverter.GetBytes((ushort)name.Length));
                bytes.AddRange(System.Text.Encoding.Unicode.GetBytes(name));
            }

            return bytes.ToArray();
        }

        // Builds a FIB with a FibRgFcLcb97 entry for fcSttbfRMark (index 51) set to the given values.
        private static byte[] BuildFibWithRMark(ushort cbRgFcLcb, uint fc, uint lcb)
        {
            var data = BuildFib(cbRgFcLcb: cbRgFcLcb);
            var entry = CbRgFcLcbBaseOffset + (8 * 51);
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(entry), fc);
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(entry + 4), lcb);
            return data;
        }

        // Walks up from the test binary to find a file under the repository root.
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

        // Builds a minimal WordDocument prefix with the fields FibReader reads.
        // Layout per MS-DOC 2.5.1: base at 0, csw at 32, FibRgLw97 at 64,
        // cbRgFcLcb at 152, FibRgFcLcb blob at 154, cswNew after the blob.
        private static byte[] BuildFib(
            ushort nFib = DefaultNFib,
            ushort cbRgFcLcb = 0,
            ushort cswNew = 0,
            ushort nFibNew = 0,
            int ccpText = 0)
        {
            int cswNewOffset = CbRgFcLcbBaseOffset + (8 * cbRgFcLcb);
            var data = new byte[cswNewOffset + 4];

            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(0), 0xA5EC);
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(2), nFib);
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(32), 14);
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(64), data.Length);
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(76), ccpText);
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(CbRgFcLcbOffset), cbRgFcLcb);
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(cswNewOffset), cswNew);
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(cswNewOffset + 2), nFibNew);
            return data;
        }

        // Looks for the generated sample by walking up from the test binary to the repo root.
        private static string? FindSample(string name)
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null)
            {
                var candidate = Path.Combine(dir.FullName, "artifacts", "samples", name);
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
