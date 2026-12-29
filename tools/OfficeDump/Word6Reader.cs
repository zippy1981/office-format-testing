// <copyright file="Word6Reader.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    using System;
    using System.Buffers.Binary;

    /// <summary>
    /// Reads the FIB and the main text of a Word 6.0 or Word 95 file. These files are compound files whose
    /// WordDocument stream holds everything (there are no table or data streams); the main text is one run of 8-bit
    /// Windows-1252 characters from fcMin to fcMac, with no piece table. The layout follows Pandoc's Word 6 reader
    /// (GPL-2.0-or-later, src/Text/Pandoc/Readers/Doc/Fib.hs at commit cff7ff2692, fibStart and fib6), checked against
    /// the corpus files. It is not a Microsoft specification: MS-DOC covers Word 97 and later only.
    /// Revision marks, comments and the field and style structures are not read for this format.
    /// </summary>
    internal static class Word6Reader
    {
        /// <summary>The wIdent of a Word 6.0 or Word 95 FIB.</summary>
        internal const ushort WIdentWord6 = 0xA5DC;

        private const int NFibOffset = 0x02;
        private const int FlagsOffset = 0x0A;
        private const int FcMinOffset = 0x18;
        private const int FcMacOffset = 0x1C;
        private const int CbMacOffset = 0x20;
        private const int CcpOffset = 0x34;
        private const int MinimumLength = CcpOffset + (8 * 4);
        private const ushort FlagComplex = 0x0004;
        private const ushort FlagEncrypted = 0x0100;

        /// <summary>Gets a value indicating whether the WordDocument stream starts with the Word 6.0/95 wIdent.</summary>
        /// <param name="wordDocument">The WordDocument stream.</param>
        /// <returns>True for a Word 6.0 or Word 95 file.</returns>
        internal static bool IsWord6(byte[] wordDocument)
        {
            ArgumentNullException.ThrowIfNull(wordDocument);
            return wordDocument.Length >= 2 && BinaryPrimitives.ReadUInt16LittleEndian(wordDocument) == WIdentWord6;
        }

        /// <summary>Reads the FIB and the main text into the report. Errors and unread parts are recorded in the report.</summary>
        /// <param name="data">The WordDocument stream, which starts with the FIB.</param>
        /// <param name="report">The report that receives the FIB, the body, and any error or note.</param>
        /// <param name="headersOnly">When true, the body text is not read; only the FIB, the format and the notes are set.</param>
        internal static void Read(byte[] data, Report report, bool headersOnly = false)
        {
            ArgumentNullException.ThrowIfNull(data);
            ArgumentNullException.ThrowIfNull(report);

            if (data.Length < MinimumLength)
            {
                report.Error = "WordDocument stream too short for a Word 6.0/95 FIB";
                return;
            }

            var flags = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(FlagsOffset));
            var fib = new FibInfo
            {
                WIdent = $"0x{WIdentWord6:X4}",
                NFib = $"0x{BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(NFibOffset)):X4}",
                FComplex = (flags & FlagComplex) != 0,
                FEncrypted = (flags & FlagEncrypted) != 0,
                CbMac = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(CbMacOffset)),
                CcpText = Ccp(data, 0),
                CcpFtn = Ccp(data, 1),
                CcpHdd = Ccp(data, 2),
                CcpAtn = Ccp(data, 4),
                CcpEdn = Ccp(data, 5),
                CcpTxbx = Ccp(data, 6),
                CcpHdrTxbx = Ccp(data, 7),
            };
            report.Fib = fib;
            report.Format = "word";
            report.Notes.Add(headersOnly
                ? "Word 6.0/95 file: headers only, so the body is not read. Revision marks, comments and the other structures are not read for this format."
                : "Word 6.0/95 file: the body is read from the 8-bit text run. Revision marks, comments and the "
                  + "other structures are not read for this format.");

            if (fib.FEncrypted)
            {
                report.Error = "Word 6.0/95 file is encrypted: the text is not read";
                return;
            }

            if (fib.FComplex)
            {
                report.Error = "Word 6.0/95 file is complex (has a piece table): not read";
                return;
            }

            var fcMin = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(FcMinOffset));
            var fcMac = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(FcMacOffset));
            var ccpText = Ccp(data, 0);
            if (fcMin < 0 || fcMac < fcMin || fcMac > data.Length || ccpText > fcMac - fcMin)
            {
                report.Error = $"Word 6.0/95 text range is outside the stream: fcMin {fcMin}, fcMac {fcMac}, ccpText {ccpText}";
                return;
            }

            if (!headersOnly)
            {
                report.Body = PieceTable.Ansi.GetString(data, fcMin, (int)ccpText);
            }
        }

        // The eight ccp counts are 32-bit signed, from offset 0x34. A negative count is read as zero.
        private static long Ccp(byte[] data, int index) =>
            Math.Max(0, BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(CcpOffset + (index * 4))));
    }
}
