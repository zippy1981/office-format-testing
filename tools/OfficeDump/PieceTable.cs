// <copyright file="PieceTable.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    using System;
    using System.Buffers.Binary;
    using System.Collections.Generic;
    using System.Text;

    /// <summary>
    /// Maps character positions (CPs) of the document to byte offsets in the WordDocument stream, using the
    /// piece table in Clx (MS-DOC 2.9.178 Pcdt and 2.8.35 PlcPcd). Also reads table ranges from FibRgFcLcb97.
    /// </summary>
    internal static class PieceTable
    {
        /// <summary>The ANSI code page of 8-bit text. Windows-1252 covers the Western documents in the corpus.</summary>
        internal static readonly Encoding Ansi = CreateAnsi();

        // Byte offset of FibRgFcLcb97 in the WordDocument stream, and the index of the Clx pair (LibreOffice WW8Fib layout).
        private const int FibRgFcLcbBase = 154;
        private const int FcClxIndex = 33;
        private const uint FcCompressedBit = 0x40000000;
        private const uint FcMask = 0x3FFFFFFF;

        /// <summary>Reads the piece table, or returns null when Clx is missing or malformed.</summary>
        /// <param name="table">The table stream.</param>
        /// <param name="word">The WordDocument stream.</param>
        /// <returns>The pieces in CP order, or null.</returns>
        internal static List<Piece>? Read(byte[] table, byte[] word)
        {
            var (offset, length) = TableRange(table, word, FcClxIndex);
            if (length == 0)
            {
                return null;
            }

            var pos = offset;
            var end = offset + length;
            while (pos < end)
            {
                var clxt = table[pos];
                if (clxt == 0x01)
                {
                    if (pos + 3 > end)
                    {
                        return null;
                    }

                    pos += 3 + BinaryPrimitives.ReadUInt16LittleEndian(table.AsSpan(pos + 1));
                    continue;
                }

                if (clxt != 0x02 || pos + 5 > end)
                {
                    return null;
                }

                var plcLength = (int)BinaryPrimitives.ReadUInt32LittleEndian(table.AsSpan(pos + 1));
                var plc = pos + 5;
                if (plcLength < 4 || plc + plcLength > end)
                {
                    return null;
                }

                return ParsePlcPcd(table, plc, plcLength, word.Length);
            }

            return null;
        }

        /// <summary>Returns the characters between two CPs, reading each piece that covers them.</summary>
        /// <param name="word">The WordDocument stream.</param>
        /// <param name="pieces">The piece table.</param>
        /// <param name="cpStart">The first CP, inclusive.</param>
        /// <param name="cpEnd">The last CP, exclusive.</param>
        /// <returns>The text, which may be empty.</returns>
        internal static string TextBetween(byte[] word, List<Piece> pieces, long cpStart, long cpEnd)
        {
            var text = new StringBuilder();
            foreach (var piece in pieces)
            {
                var from = Math.Max(cpStart, piece.CpStart);
                var to = Math.Min(cpEnd, piece.CpEnd);
                if (from < to)
                {
                    text.Append(TextOf(word, piece, from, to));
                }
            }

            return text.ToString();
        }

        /// <summary>Returns the character at a CP, or null when no piece covers it.</summary>
        /// <param name="word">The WordDocument stream.</param>
        /// <param name="pieces">The piece table.</param>
        /// <param name="cp">The character position.</param>
        /// <returns>The character, or null.</returns>
        internal static char? CharAt(byte[] word, List<Piece> pieces, long cp)
        {
            foreach (var piece in pieces)
            {
                if (cp >= piece.CpStart && cp < piece.CpEnd)
                {
                    var text = TextOf(word, piece, cp, cp + 1);
                    return text.Length == 1 ? text[0] : null;
                }
            }

            return null;
        }

        /// <summary>Returns the offset and length in the table stream of FibRgFcLcb97 pair <paramref name="pair"/>.</summary>
        /// <param name="table">The table stream.</param>
        /// <param name="word">The WordDocument stream, which holds the FIB.</param>
        /// <param name="pair">The pair index, counted from fcStshfOrig at 0.</param>
        /// <returns>The offset and length, both zero when the pair is absent or out of range.</returns>
        internal static (int Offset, int Length) TableRange(byte[] table, byte[] word, int pair)
        {
            var entry = FibRgFcLcbBase + (8 * pair);
            if (word.Length < entry + 8)
            {
                return (0, 0);
            }

            var fc = BinaryPrimitives.ReadUInt32LittleEndian(word.AsSpan(entry));
            var lcb = BinaryPrimitives.ReadUInt32LittleEndian(word.AsSpan(entry + 4));
            if (lcb == 0 || fc > table.Length || lcb > table.Length - fc)
            {
                return (0, 0);
            }

            return ((int)fc, (int)lcb);
        }

        // PlcPcd (2.8.35): n+1 CPs of 4 bytes, then n Pcds of 8 bytes. A Pcd holds an FcCompressed at byte 2.
        private static List<Piece>? ParsePlcPcd(byte[] table, int start, int length, int wordLength)
        {
            var n = (length - 4) / 12;
            if (n <= 0)
            {
                return null;
            }

            var pieces = new List<Piece>(n);
            var pcdStart = start + (4 * (n + 1));
            for (var i = 0; i < n; i++)
            {
                var cpStart = BinaryPrimitives.ReadInt32LittleEndian(table.AsSpan(start + (4 * i)));
                var cpEnd = BinaryPrimitives.ReadInt32LittleEndian(table.AsSpan(start + (4 * (i + 1))));
                var fc = BinaryPrimitives.ReadUInt32LittleEndian(table.AsSpan(pcdStart + (8 * i) + 2));
                var compressed = (fc & FcCompressedBit) != 0;
                var raw = fc & FcMask;
                var piece = new Piece
                {
                    CpStart = cpStart,
                    CpEnd = cpEnd,
                    ByteStart = compressed ? raw / 2 : raw,
                    Compressed = compressed,
                };
                if (piece.CpEnd <= piece.CpStart || piece.ByteEnd > wordLength)
                {
                    return null;
                }

                pieces.Add(piece);
            }

            return pieces;
        }

        private static Encoding CreateAnsi()
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(1252);
        }

        private static string TextOf(byte[] word, Piece piece, long cpStart, long cpEnd)
        {
            var byteFrom = piece.ByteStart + ((cpStart - piece.CpStart) * piece.CharSize);
            var count = cpEnd - cpStart;
            if (piece.Compressed)
            {
                // 8-bit text is in the document's ANSI code page. Windows-1252 is the one Western documents use.
                return Ansi.GetString(word, (int)byteFrom, (int)count);
            }

            return Encoding.Unicode.GetString(word, (int)byteFrom, (int)(count * 2));
        }

        /// <summary>One piece: the characters from a range of CPs stored at one place in the WordDocument stream.</summary>
        internal sealed class Piece
        {
            /// <summary>Gets or sets the first CP of the piece.</summary>
            public long CpStart { get; set; }

            /// <summary>Gets or sets the CP after the piece.</summary>
            public long CpEnd { get; set; }

            /// <summary>Gets or sets the byte offset in the WordDocument stream where the piece starts.</summary>
            public long ByteStart { get; set; }

            /// <summary>Gets or sets a value indicating whether the text is 8-bit (fCompressed).</summary>
            public bool Compressed { get; set; }

            /// <summary>Gets the size of one character in bytes.</summary>
            public int CharSize => this.Compressed ? 1 : 2;

            /// <summary>Gets the byte offset just after the piece.</summary>
            public long ByteEnd => this.ByteStart + ((this.CpEnd - this.CpStart) * this.CharSize);
        }
    }
}
