// <copyright file="FibReader.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    using System;
    using System.Buffers.Binary;

    /// <summary>
    /// Reads the FIB base and the fields that follow it from the WordDocument stream.
    /// Field offsets and rules come from MS-DOC section 2.5.
    /// </summary>
    internal static class FibReader
    {
        private const int FibBaseSize = 32;
        private const int CswOffset = 32;
        private const int CbMacOffset = 64;
        private const int CcpTextOffset = 76;
        private const int CcpFtnOffset = 80;
        private const int CcpHddOffset = 84;
        private const int CcpAtnOffset = 92;
        private const int CcpEdnOffset = 96;
        private const int CcpTxbxOffset = 100;
        private const int CcpHdrTxbxOffset = 104;
        private const int CbRgFcLcbOffset = 152;
        private const int FcLcbEntrySize = 8;
        private const int PlainPrefixWhenEncrypted = 68;
        private const ushort WIdentExpected = 0xA5EC;
        private const ushort ExpectedCsw = 14;
        private const int FibRgFcLcbBase = 154;
        private const int NFibBackOffset = 0x0C;
        private const int Flags2Offset = 0x13;
        private const int NFibAt0x5BCOffset = 0x5BC;
        private const byte FWord97SavedBit = 0x10;
        private const byte FWord2000SavedBit = 0x20;

        // Index of the fc/lcb pair for fcSttbfRMark in FibRgFcLcb97 (2.5.9), counted from fcStshfOrig at 0.
        // Checked against poi/MarkAuthorsTable.doc, whose SttbfRMark holds the four authors POI expects.
        private const int FcSttbfRMarkIndex = 51;
        private const ushort SttbfExtend = 0xFFFF;

        /// <summary>Reads the FIB from the start of a WordDocument stream.</summary>
        /// <param name="data">The whole WordDocument stream, or its first bytes.</param>
        /// <returns>The FIB, or null with an error message when the stream is not a Word Binary File.</returns>
        public static (FibInfo? Fib, string? Error) Read(byte[] data)
        {
            ArgumentNullException.ThrowIfNull(data);

            // Need csw as well as the base.
            if (data.Length < FibBaseSize + 2)
            {
                return (null, "WordDocument stream too short for a FIB");
            }

            // 2.5.2: wIdent MUST be 0xA5EC.
            ushort wIdent = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(0));
            if (wIdent != WIdentExpected)
            {
                return (null, $"wIdent is 0x{wIdent:X4}, expected 0xA5EC");
            }

            ushort nFib = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(2));
            ushort flags = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(0x0A));

            // Flag bits A..M are read least significant bit first, in the order
            // the spec lists them (A is bit 0). See 2.5.2.
            var fib = new FibInfo
            {
                WIdent = $"0x{wIdent:X4}",
                NFib = $"0x{nFib:X4}",
                FDot = (flags & (1 << 0)) != 0,
                FGlsy = (flags & (1 << 1)) != 0,
                FComplex = (flags & (1 << 2)) != 0,
                FHasPic = (flags & (1 << 3)) != 0,
                CQuickSaves = (flags >> 4) & 0xF,
                FEncrypted = (flags & (1 << 8)) != 0,
                FWhichTblStm = (flags & (1 << 9)) != 0 ? "1Table" : "0Table",
                FReadOnlyRecommended = (flags & (1 << 10)) != 0,
                FWriteReservation = (flags & (1 << 11)) != 0,
                FExtChar = (flags & (1 << 12)) != 0,
                FLoadOverride = (flags & (1 << 13)) != 0,
                FFarEast = (flags & (1 << 14)) != 0,
                FObfuscated = (flags & (1 << 15)) != 0,
            };

            // 2.2.6: when fEncrypted is set, only the first 68 bytes of the WordDocument
            // stream are plain. Fields beyond that are ciphertext, so they are not read.
            int readable = fib.FEncrypted ? Math.Min(data.Length, PlainPrefixWhenEncrypted) : data.Length;
            if (fib.FEncrypted)
            {
                fib.Notes.Add("fEncrypted is 1: only the first 68 bytes are plain (2.2.6); later FIB fields are not read");
            }

            // 2.5.1 layout: csw at 32, FibRgW97 (28 bytes) at 34, cslw at 62,
            // FibRgLw97 at 64. The text counts below assume csw = 14 and cslw = 22.
            ushort csw = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(CswOffset));
            fib.Csw = csw;
            if (csw != ExpectedCsw)
            {
                fib.Notes.Add($"csw={csw}, expected 14 (FibRgW97 is 28 bytes); text counts may be wrong");
            }

            // cslw follows FibRgW97, which is csw 16-bit values long (2.5.4).
            int cslwOffset = CswOffset + 2 + (2 * csw);
            if (readable >= cslwOffset + 2)
            {
                fib.Cslw = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(cslwOffset));
            }

            if (readable >= NFibBackOffset + 2)
            {
                fib.NFibBack = $"0x{BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(NFibBackOffset)):X4}";
            }

            if (readable > Flags2Offset)
            {
                byte flags2 = data[Flags2Offset];
                fib.FWord97Saved = (flags2 & FWord97SavedBit) != 0;
                fib.FWord2000Saved = (flags2 & FWord2000SavedBit) != 0;
            }

            if (readable >= NFibAt0x5BCOffset + 2)
            {
                fib.NFibAt0x5BC = $"0x{BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(NFibAt0x5BCOffset)):X4}";
            }

            if (readable >= CbMacOffset + 4)
            {
                fib.CbMac = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(CbMacOffset));
            }

            fib.CcpText = ReadInt32(data, readable, CcpTextOffset);
            fib.CcpFtn = ReadInt32(data, readable, CcpFtnOffset);
            fib.CcpHdd = ReadInt32(data, readable, CcpHddOffset);
            fib.CcpAtn = ReadInt32(data, readable, CcpAtnOffset);
            fib.CcpEdn = ReadInt32(data, readable, CcpEdnOffset);
            fib.CcpTxbx = ReadInt32(data, readable, CcpTxbxOffset);
            fib.CcpHdrTxbx = ReadInt32(data, readable, CcpHdrTxbxOffset);

            // Without FibRgCswNew the version is nFib (2.5.14). ReadCswNew replaces it when nFibNew applies.
            fib.Version = FibVersions.FromRaw(nFib);
            ReadCswNew(data, readable, fib);

            if (fib.EffectiveNFib is not null && fib.EffectiveNFib != fib.NFib)
            {
                fib.Notes.Add($"FibBase.nFib is {fib.NFib} but FibRgCswNew.nFibNew is {fib.EffectiveNFib}; 2.5.14 uses nFibNew");
            }

            // 2.7.1 gives a Dop row for cswNew = 0 only when nFib is below 0x00D9. Above that, a FIB with no
            // FibRgCswNew names a version that the spec does not place (see F1 in docs/formats/ms-doc/findings.md).
            if (fib.CswNew == 0 && nFib >= 0x00D9)
            {
                fib.Notes.Add($"cswNew is 0 and nFib is 0x{nFib:X4}; 2.7.1 has no Dop row for this combination, so the version name is from the value alone");
            }

            return (fib, null);
        }

        /// <summary>
        /// Reads the revision author names from SttbfRMark (2.9.290) in the table stream, and records them on the FIB.
        /// Does nothing when the table is encrypted, or when the FIB has no such entry.
        /// </summary>
        /// <param name="wordDocument">The WordDocument stream.</param>
        /// <param name="tableStream">The table stream named by fWhichTblStm.</param>
        /// <param name="fib">The FIB that was read from the WordDocument stream.</param>
        public static void ReadRevisionAuthors(byte[] wordDocument, byte[] tableStream, FibInfo fib)
        {
            ArgumentNullException.ThrowIfNull(wordDocument);
            ArgumentNullException.ThrowIfNull(tableStream);
            ArgumentNullException.ThrowIfNull(fib);

            // An encrypted table stream is ciphertext, so no names can be read from it.
            if (fib.FEncrypted || fib.CbRgFcLcb is not int pairs || pairs <= FcSttbfRMarkIndex)
            {
                return;
            }

            var entry = FibRgFcLcbBase + (8 * FcSttbfRMarkIndex);
            if (wordDocument.Length < entry + 8)
            {
                return;
            }

            var fc = BinaryPrimitives.ReadUInt32LittleEndian(wordDocument.AsSpan(entry));
            var lcb = BinaryPrimitives.ReadUInt32LittleEndian(wordDocument.AsSpan(entry + 4));
            if (lcb == 0)
            {
                fib.SetRevisionAuthors(new System.Collections.Generic.List<string>());
                return;
            }

            if (fc > tableStream.Length || lcb > tableStream.Length - fc)
            {
                fib.Notes.Add("SttbfRMark lies outside the table stream; revision authors not read");
                return;
            }

            var names = ParseSttbf(tableStream.AsSpan((int)fc, (int)lcb));
            if (names is null)
            {
                fib.Notes.Add("SttbfRMark is malformed; revision authors not read");
                return;
            }

            fib.SetRevisionAuthors(names);
        }

        // Sttbf (2.9.290 / 2.1.x): fExtend (0xFFFF), cData, cbExtra, then cData strings, each a 2-byte count and UTF-16 characters.
        private static System.Collections.Generic.List<string>? ParseSttbf(ReadOnlySpan<byte> data)
        {
            if (data.Length < 6 || BinaryPrimitives.ReadUInt16LittleEndian(data) != SttbfExtend)
            {
                return null;
            }

            var count = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(2));
            var names = new System.Collections.Generic.List<string>(count);
            var position = 6;
            for (var i = 0; i < count; i++)
            {
                if (position + 2 > data.Length)
                {
                    return null;
                }

                var chars = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(position));
                position += 2;
                var byteCount = 2 * chars;
                if (position + byteCount > data.Length)
                {
                    return null;
                }

                names.Add(System.Text.Encoding.Unicode.GetString(data.Slice(position, byteCount)));
                position += byteCount;
            }

            return names;
        }

        // 2.5.1 layout after FibRgLw97: cbRgFcLcb (2 bytes) at 152, the FibRgFcLcb
        // blob (cbRgFcLcb * 8 bytes) at 154, then cswNew (2 bytes). If cswNew is
        // non-zero, FibRgCswNew follows, and nFibNew (2.5.11) is the real version
        // (2.5.14).
        private static void ReadCswNew(byte[] data, int readable, FibInfo fib)
        {
            if (readable < CbRgFcLcbOffset + 2)
            {
                return;
            }

            ushort cbRgFcLcb = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(CbRgFcLcbOffset));
            fib.CbRgFcLcb = cbRgFcLcb;
            int cswNewOffset = CbRgFcLcbOffset + 2 + (FcLcbEntrySize * cbRgFcLcb);
            if (readable < cswNewOffset + 2)
            {
                return;
            }

            ushort cswNew = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(cswNewOffset));
            fib.CswNew = cswNew;

            if (cswNew != 0 && readable >= cswNewOffset + 4)
            {
                ushort nFibNew = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(cswNewOffset + 2));
                fib.NFibNew = $"0x{nFibNew:X4}";
                fib.EffectiveNFib = $"0x{nFibNew:X4}";
                fib.Version = FibVersions.FromRaw(nFibNew);
                if (nFibNew is not (0x00D9 or 0x0101 or 0x010C or 0x0112))
                {
                    fib.Notes.Add($"nFibNew 0x{nFibNew:X4} is not one of the values listed in 2.5.11");
                }
            }
            else
            {
                fib.EffectiveNFib = fib.NFib;
            }
        }

        private static long? ReadInt32(byte[] data, int readable, int offset)
        {
            if (offset + 4 > readable)
            {
                return null;
            }

            return BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(offset));
        }
    }
}
