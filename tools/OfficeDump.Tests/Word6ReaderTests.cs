// <copyright file="Word6ReaderTests.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump.Tests
{
    using System;
    using System.Buffers.Binary;
    using System.IO;
    using Xunit;

    /// <summary>
    /// Tests for the Word 6.0/95 reader. The synthetic streams cover the error paths. The corpus files
    /// (tika/testWORD6.doc, pandoc/word95-lists.doc) are checked against their text in LibreOffice's output.
    /// </summary>
    public sealed class Word6ReaderTests
    {
        private const int TextOffset = 0x100;

        /// <summary>A synthetic Word 6 stream with a short text run is read as Windows-1252 text.</summary>
        [Fact]
        public void ReadsTheTextRun()
        {
            var data = Synthetic("Caf\u00e9.\r", 0);
            var report = new Report();

            Word6Reader.Read(data, report);

            Assert.Null(report.Error);
            Assert.Equal("Caf\u00e9.\r", report.Body);
            Assert.Equal("0xA5DC", report.Fib!.WIdent);
            Assert.Equal(6, report.Fib.CcpText);
            Assert.Equal("word", report.Format);
            Assert.Contains(report.Notes, n => n.Contains("Word 6.0/95", StringComparison.Ordinal));
        }

        /// <summary>The Word 6 wIdent is recognised, and the Word 97 wIdent is not.</summary>
        [Fact]
        public void RecognisesTheWord6Signature()
        {
            Assert.True(Word6Reader.IsWord6(Synthetic("x", 0)));
            Assert.False(Word6Reader.IsWord6(new byte[] { 0xEC, 0xA5 }));
            Assert.False(Word6Reader.IsWord6(new byte[] { 0xDC }));
        }

        /// <summary>An encrypted Word 6 file is reported, and its text is not read.</summary>
        [Fact]
        public void EncryptedFileIsNotRead()
        {
            var report = new Report();

            Word6Reader.Read(Synthetic("text", 0x0100), report);

            Assert.Null(report.Body);
            Assert.True(report.Fib!.FEncrypted);
            Assert.Contains("encrypted", report.Error, StringComparison.Ordinal);
        }

        /// <summary>A complex Word 6 file (with a piece table) is reported as not read.</summary>
        [Fact]
        public void ComplexFileIsNotRead()
        {
            var report = new Report();

            Word6Reader.Read(Synthetic("text", 0x0004), report);

            Assert.Null(report.Body);
            Assert.True(report.Fib!.FComplex);
            Assert.Contains("complex", report.Error, StringComparison.Ordinal);
        }

        /// <summary>A text run that runs past the end of the stream is reported, not read.</summary>
        [Fact]
        public void TextRunOutsideTheStreamIsReported()
        {
            var data = Synthetic("abc", 0);
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(0x1C), data.Length + 10);
            var report = new Report();

            Word6Reader.Read(data, report);

            Assert.Null(report.Body);
            Assert.Contains("outside the stream", report.Error, StringComparison.Ordinal);
        }

        /// <summary>A stream shorter than the FIB is reported.</summary>
        [Fact]
        public void ShortStreamIsReported()
        {
            var report = new Report();

            Word6Reader.Read(new byte[] { 0xDC, 0xA5, 0x00, 0x00 }, report);

            Assert.Null(report.Body);
            Assert.Contains("too short", report.Error, StringComparison.Ordinal);
        }

        /// <summary>The Word 6 sample reads to the same text as LibreOffice's text export.</summary>
        [Fact]
        public void Word6SampleMatchesLibreOffice()
        {
            var path = FindFromRepoRoot(Path.Combine("corpus", "files", "tika", "testWORD6.doc"));
            Assert.NotNull(path);

            var report = OleDumper.Dump(path);

            Assert.Null(report.Error);
            Assert.Equal("The quick brown fox jumps over the lazy dog\r", report.Body);
            Assert.Equal(44, report.Fib!.CcpText);
        }

        /// <summary>The Word 95 outline sample has the body length its FIB gives.</summary>
        [Fact]
        public void Word95SampleHasItsCcpTextLength()
        {
            var path = FindFromRepoRoot(Path.Combine("corpus", "files", "pandoc", "word95-lists.doc"));
            Assert.NotNull(path);

            var report = OleDumper.Dump(path);

            Assert.Null(report.Error);
            Assert.NotNull(report.Body);
            Assert.Equal(147, report.Body!.Length);
            Assert.StartsWith("Test for tested outline numbers.\r", report.Body, StringComparison.Ordinal);
            Assert.EndsWith("End of Doc.\r", report.Body, StringComparison.Ordinal);
        }

        // A Word 6 WordDocument stream with the text at TextOffset. The text is Windows-1252 bytes.
        private static byte[] Synthetic(string text, ushort flags)
        {
            var bytes = PieceTable.Ansi.GetBytes(text);
            var data = new byte[TextOffset + bytes.Length + 0x10];
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(0), 0xA5DC);
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(0x02), 0x0065);
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(0x0A), flags);
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(0x18), TextOffset);
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(0x1C), TextOffset + bytes.Length);
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(0x34), bytes.Length);
            bytes.CopyTo(data, TextOffset);
            return data;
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
