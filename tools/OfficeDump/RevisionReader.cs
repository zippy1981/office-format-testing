// <copyright file="RevisionReader.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    using System;
    using System.Buffers.Binary;
    using System.Collections.Generic;
    using System.Text;

    /// <summary>
    /// Finds tracked insertions and deletions. They are character properties (sprmCFRMarkIns 0x0801 and
    /// sprmCFRMarkDel 0x0800) stored in the character property pages (ChpxFkp, MS-DOC 2.9.33) that the
    /// PlcBteChpx (2.8.5) points to. The piece table (Clx, 2.9.178 and 2.8.35) maps those byte offsets to characters.
    /// </summary>
    internal static class RevisionReader
    {
        // Pair indices in FibRgFcLcb97 (2.5.9), counted from fcStshfOrig at 0. Checked against
        // LibreOffice's WW8Fib layout, and fcSttbfRMark against poi/MarkAuthorsTable.doc.
        private const int FcPlcfbteChpxIndex = 12;
        private const int FcClxIndex = 33;
        private const int FibRgFcLcbBase = 154;

        private const int FkpSize = 512;
        private const ushort SprmRevisionDelete = 0x0800;
        private const ushort SprmRevisionInsert = 0x0801;
        private const ushort SprmRevisionAuthor = 0x4804;
        private const ushort SprmRevisionDate = 0x6805;
        private const ushort SprmRevisionDeleteAuthor = 0x4863;
        private const ushort SprmRevisionDeleteDate = 0x6864;
        private const uint FcCompressedBit = 0x40000000;
        private const uint FcMask = 0x3FFFFFFF;

        /// <summary>Reads the tracked insertions and deletions of the main document.</summary>
        /// <param name="wordDocument">The WordDocument stream.</param>
        /// <param name="table">The table stream named by fWhichTblStm.</param>
        /// <param name="fib">The FIB read from the WordDocument stream.</param>
        /// <returns>The revisions in document order, or an empty list when none can be read.</returns>
        internal static List<Revision> Read(byte[] wordDocument, byte[] table, FibInfo fib)
        {
            ArgumentNullException.ThrowIfNull(wordDocument);
            ArgumentNullException.ThrowIfNull(table);
            ArgumentNullException.ThrowIfNull(fib);

            var revisions = new List<Revision>();
            if (fib.FEncrypted || fib.CbRgFcLcb is not int pairs)
            {
                return revisions;
            }

            if (pairs <= FcPlcfbteChpxIndex || pairs <= FcClxIndex)
            {
                return revisions;
            }

            var pieces = ReadPieces(table, wordDocument);
            if (pieces is null)
            {
                fib.Notes.Add("piece table (Clx) is malformed; revisions not read");
                return revisions;
            }

            var runs = ReadCharacterRuns(wordDocument, table);
            if (runs is null)
            {
                fib.Notes.Add("character property pages (PlcBteChpx) are malformed; revisions not read");
                return revisions;
            }

            foreach (var run in runs)
            {
                AddRevisionRuns(revisions, run, pieces, wordDocument, fib);
            }

            return MergeAdjacent(revisions);
        }

        // Clx (2.9.17x): zero or more Prc entries, then one Pcdt holding the PlcPcd.: zero or more Prc entries, then one Pcdt holding the PlcPcd.
        private static List<Piece>? ReadPieces(byte[] table, byte[] word)
        {
            var (offset, length) = Fc(table, word, FcClxIndex);
            if (length == 0 || offset + length > table.Length)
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

                return ParsePlcPcd(table, plc, plcLength);
            }

            return null;
        }

        // PlcPcd (2.8.35): n+1 CPs of 4 bytes, then n Pcds of 8 bytes. A Pcd holds an FcCompressed at byte 2.
        private static List<Piece>? ParsePlcPcd(byte[] table, int start, int length)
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
                pieces.Add(new Piece
                {
                    CpStart = cpStart,
                    CpEnd = cpEnd,
                    ByteStart = compressed ? raw / 2 : raw,
                    Compressed = compressed,
                });
            }

            return pieces;
        }

        // PlcBteChpx (2.8.5): n+1 byte offsets, then n PnFkpChpx of 4 bytes (pn in the low 22 bits).
        // Each pn names a ChpxFkp page of 512 bytes at pn * 512 in the WordDocument stream (2.9.33).
        private static List<CharacterRun>? ReadCharacterRuns(byte[] word, byte[] table)
        {
            var (offset, length) = Fc(table, word, FcPlcfbteChpxIndex);
            if (length < 8 || offset + length > table.Length)
            {
                return null;
            }

            var n = (length - 4) / 8;
            var runs = new List<CharacterRun>();
            for (var i = 0; i < n; i++)
            {
                var pn = BinaryPrimitives.ReadUInt32LittleEndian(table.AsSpan(offset + (4 * (n + 1)) + (4 * i))) & 0x3FFFFF;
                var page = (long)pn * FkpSize;
                if (page + FkpSize > word.Length)
                {
                    return null;
                }

                ReadChpxPage(word, (int)page, runs);
            }

            return runs;
        }

        // ChpxFkp (2.9.33): crun is the last byte. rgfc holds crun+1 offsets, then rgb holds crun bytes, each a Chpx offset divided by 2.
        // A Chpx is a count byte, then that many bytes of Prl (sprm and operand).
        private static void ReadChpxPage(byte[] word, int page, List<CharacterRun> runs)
        {
            var crun = word[page + FkpSize - 1];
            for (var i = 0; i < crun; i++)
            {
                var fcStart = BinaryPrimitives.ReadUInt32LittleEndian(word.AsSpan(page + (4 * i)));
                var fcEnd = BinaryPrimitives.ReadUInt32LittleEndian(word.AsSpan(page + (4 * (i + 1))));
                var offset = word[page + (4 * (crun + 1)) + i] * 2;
                if (offset == 0 || offset >= FkpSize)
                {
                    continue;
                }

                var run = new CharacterRun { ByteStart = fcStart, ByteEnd = fcEnd };
                var cb = word[page + offset];
                var grpprlStart = page + offset + 1;
                var grpprlEnd = Math.Min(grpprlStart + cb, page + FkpSize);
                ParsePrl(word, grpprlStart, grpprlEnd, run.Sprms);
                runs.Add(run);
            }
        }

        // Prl (2.2.5.2): a 2-byte sprm, whose spra gives the operand size (2.2.5.1).
        private static void ParsePrl(byte[] word, int start, int end, List<(ushort Sprm, byte[] Operand)> into)
        {
            var pos = start;
            while (pos + 2 <= end)
            {
                var sprm = BinaryPrimitives.ReadUInt16LittleEndian(word.AsSpan(pos));
                pos += 2;
                var spra = (sprm >> 13) & 0x7;
                int size;
                switch (spra)
                {
                    case 0:
                    case 1:
                    case 7:
                        size = spra == 7 ? 3 : 1;
                        break;
                    case 2:
                    case 4:
                    case 5:
                        size = 2;
                        break;
                    case 3:
                        size = 4;
                        break;
                    default:
                        // spra 6: the first operand byte gives the size of the rest.
                        if (pos >= end)
                        {
                            return;
                        }

                        size = 1 + word[pos];
                        break;
                }

                if (pos + size > end)
                {
                    return;
                }

                into.Add((sprm, word.AsSpan(pos, size).ToArray()));
                pos += size;
            }
        }

        // Turns the tracked-change properties of one run into revisions. Insertions and deletions have their own
        // author and date sprms (MS-DOC 2.6.1: sprmCIbstRMark/sprmCDttmRMark and sprmCIbstRMarkDel/sprmCDttmRMarkDel).
        // An absent author means index 0 ("Unknown"), and an absent date is not recorded (2.6.1 defaults).
        private static void AddRevisionRuns(List<Revision> into, CharacterRun run, List<Piece> pieces, byte[] word, FibInfo fib)
        {
            string? kind = null;
            int authorIndex = 0;
            long? date = null;
            foreach (var (sprm, operand) in run.Sprms)
            {
                switch (sprm)
                {
                    case SprmRevisionInsert when operand.Length == 1 && operand[0] == 1:
                        kind = "insertion";
                        break;
                    case SprmRevisionDelete when operand.Length == 1 && operand[0] == 1:
                        kind = "deletion";
                        break;
                    case SprmRevisionAuthor when operand.Length == 2:
                    case SprmRevisionDeleteAuthor when operand.Length == 2:
                        authorIndex = BinaryPrimitives.ReadInt16LittleEndian(operand);
                        break;
                    case SprmRevisionDate when operand.Length == 4:
                    case SprmRevisionDeleteDate when operand.Length == 4:
                        date = BinaryPrimitives.ReadUInt32LittleEndian(operand);
                        break;
                }
            }

            if (kind is null)
            {
                return;
            }

            var authors = fib.RevisionAuthors;
            var author = authors is not null && authorIndex >= 0 && authorIndex < authors.Count ? authors[authorIndex] : null;
            var when = date is long dttm ? DecodeDttm(dttm) : null;

            foreach (var piece in pieces)
            {
                var from = Math.Max(run.ByteStart, piece.ByteStart);
                var to = Math.Min(run.ByteEnd, piece.ByteEnd);
                if (from >= to)
                {
                    continue;
                }

                var cpStart = piece.CpStart + ((from - piece.ByteStart) / piece.CharSize);
                var cpEnd = piece.CpStart + ((to - piece.ByteStart) / piece.CharSize);
                into.Add(new Revision
                {
                    Kind = kind,
                    Author = author,
                    Date = when,
                    CpStart = cpStart,
                    CpEnd = cpEnd,
                    Text = TextOf(word, piece, cpStart, cpEnd),
                });
            }
        }

        // Reads the characters between two CPs from the piece that holds them.
        private static string TextOf(byte[] word, Piece piece, long cpStart, long cpEnd)
        {
            var byteFrom = piece.ByteStart + ((cpStart - piece.CpStart) * piece.CharSize);
            var count = cpEnd - cpStart;
            if (piece.Compressed)
            {
                return Encoding.Latin1.GetString(word, (int)byteFrom, (int)count);
            }

            return Encoding.Unicode.GetString(word, (int)byteFrom, (int)(count * 2));
        }

        // Joins neighbouring revisions of the same kind, author, and date, so one edit is one revision.
        private static List<Revision> MergeAdjacent(List<Revision> revisions)
        {
            var merged = new List<Revision>();
            foreach (var r in revisions)
            {
                var last = merged.Count > 0 ? merged[merged.Count - 1] : null;
                if (last is not null && last.Kind == r.Kind && last.Author == r.Author && last.Date == r.Date && last.CpEnd == r.CpStart)
                {
                    last.CpEnd = r.CpEnd;
                    last.Text += r.Text;
                }
                else
                {
                    merged.Add(r);
                }
            }

            return merged;
        }

        // DTTM (2.2.?): minute 6 bits, hour 5, day 5, month 4, year-1900 9, weekday 3. Zero means not recorded.
        private static string? DecodeDttm(long raw)
        {
            if (raw == 0)
            {
                return null;
            }

            // 1/1/1900 00:00 is the spec default: the date was not recorded.
            if ((raw & 0x3F) == 0 && ((raw >> 6) & 0x1F) == 0 && ((raw >> 11) & 0x1F) == 1 && ((raw >> 16) & 0xF) == 1 && ((raw >> 20) & 0x1FF) == 0)
            {
                return null;
            }

            var minute = raw & 0x3F;
            var hour = (raw >> 6) & 0x1F;
            var day = (raw >> 11) & 0x1F;
            var month = (raw >> 16) & 0xF;
            var year = 1900 + ((raw >> 20) & 0x1FF);
            if (month < 1 || month > 12 || day < 1 || day > DateTime.DaysInMonth((int)year, (int)month) || hour > 23 || minute > 59)
            {
                return null;
            }

            return $"{year:D4}-{month:D2}-{day:D2}T{hour:D2}:{minute:D2}";
        }

        // Returns the offset and length in the table stream of FibRgFcLcb97 pair i.
        private static (int Offset, int Length) Fc(byte[] table, byte[] word, int pair)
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

        // One character-property run, in byte offsets of the WordDocument stream, with the properties that apply to it.
        private sealed class CharacterRun
        {
            public long ByteStart { get; set; }

            public long ByteEnd { get; set; }

            public List<(ushort Sprm, byte[] Operand)> Sprms { get; } = new List<(ushort Sprm, byte[] Operand)>();
        }

        // One piece of the piece table: characters from a range of CPs stored at one place in the stream.
        private sealed class Piece
        {
            public long CpStart { get; set; }

            public long CpEnd { get; set; }

            public long ByteStart { get; set; }

            public bool Compressed { get; set; }

            public int CharSize => this.Compressed ? 1 : 2;

            public long ByteEnd => this.ByteStart + ((this.CpEnd - this.CpStart) * this.CharSize);
        }
    }
}
