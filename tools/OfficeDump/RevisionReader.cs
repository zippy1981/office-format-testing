// <copyright file="RevisionReader.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    using System;
    using System.Buffers.Binary;
    using System.Collections.Generic;

    /// <summary>
    /// Finds tracked insertions and deletions. They are character properties (sprmCFRMarkIns 0x0801 and
    /// sprmCFRMarkDel 0x0800) stored in the character property pages (ChpxFkp, MS-DOC 2.9.33) that the
    /// PlcBteChpx (2.8.5) points to. The piece table maps those byte offsets to characters.
    /// </summary>
    internal static class RevisionReader
    {
        // Pair index of fcPlcfbteChpx in FibRgFcLcb97 (LibreOffice WW8Fib layout).
        private const int FcPlcfbteChpxIndex = 12;

        private const int FkpSize = 512;
        private const ushort SprmRevisionDelete = 0x0800;
        private const ushort SprmRevisionInsert = 0x0801;
        private const ushort SprmRevisionAuthor = 0x4804;
        private const ushort SprmRevisionDate = 0x6805;
        private const ushort SprmRevisionDeleteAuthor = 0x4863;
        private const ushort SprmRevisionDeleteDate = 0x6864;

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
            if (fib.FEncrypted)
            {
                return revisions;
            }

            var pieces = PieceTable.Read(table, wordDocument);
            if (pieces is null)
            {
                fib.Notes.Add("piece table (Clx) is missing or malformed; revisions not read");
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

            return SplitParagraphMarks(MergeAdjacent(revisions));
        }

        // PlcBteChpx (2.8.5): n+1 byte offsets, then n PnFkpChpx of 4 bytes (pn in the low 22 bits).
        // Each pn names a ChpxFkp page of 512 bytes at pn * 512 in the WordDocument stream (2.9.33).
        private static List<CharacterRun>? ReadCharacterRuns(byte[] word, byte[] table)
        {
            var (offset, length) = PieceTable.TableRange(table, word, FcPlcfbteChpxIndex);
            if (length < 8)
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

        // Prl (2.2.5.2): a 2-byte sprm, whose spra (2.2.5.1) gives the operand size.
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
                        size = 1;
                        break;
                    case 2:
                    case 4:
                    case 5:
                        size = 2;
                        break;
                    case 3:
                        size = 4;
                        break;
                    case 7:
                        size = 3;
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
        private static void AddRevisionRuns(List<Revision> into, CharacterRun run, List<PieceTable.Piece> pieces, byte[] word, FibInfo fib)
        {
            string? kind = null;
            var authorIndex = 0;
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
                    Text = PieceTable.TextBetween(word, new List<PieceTable.Piece> { piece }, cpStart, cpEnd),
                });
            }
        }

        // A paragraph mark (CR, 0x0D) is a character of its own. Word marks it with the same sprms as text, and
        // LibreOffice writes it as a separate w:ins or w:del in DOCX. Each CR in a run becomes its own revision, so the
        // count matches and the mark can be told apart from the text (ParagraphMark is true for it, null otherwise).
        private static List<Revision> SplitParagraphMarks(List<Revision> revisions)
        {
            const char ParagraphMarkChar = '\r';
            var split = new List<Revision>();
            foreach (var r in revisions)
            {
                var start = 0;
                for (var i = 0; i <= r.Text.Length; i++)
                {
                    var isMark = i < r.Text.Length && r.Text[i] == ParagraphMarkChar;
                    if (i < r.Text.Length && !isMark)
                    {
                        continue;
                    }

                    if (i > start)
                    {
                        split.Add(Piece(r, start, i, paragraphMark: null));
                    }

                    if (isMark)
                    {
                        split.Add(Piece(r, i, i + 1, paragraphMark: true));
                    }

                    start = i + 1;
                }
            }

            return split;
        }

        private static Revision Piece(Revision r, int from, int to, bool? paragraphMark) => new Revision
        {
            Kind = r.Kind,
            Author = r.Author,
            Date = r.Date,
            CpStart = r.CpStart + from,
            CpEnd = r.CpStart + to,
            Text = r.Text.Substring(from, to - from),
            ParagraphMark = paragraphMark,
        };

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

            var minute = raw & 0x3F;
            var hour = (raw >> 6) & 0x1F;
            var day = (raw >> 11) & 0x1F;
            var month = (raw >> 16) & 0xF;
            var year = 1900 + ((raw >> 20) & 0x1FF);

            // 1/1/1900 00:00 is the spec default: the date was not recorded.
            if (minute == 0 && hour == 0 && day == 1 && month == 1 && year == 1900)
            {
                return null;
            }

            if (month < 1 || month > 12 || day < 1 || day > DateTime.DaysInMonth((int)year, (int)month) || hour > 23 || minute > 59)
            {
                return null;
            }

            return $"{year:D4}-{month:D2}-{day:D2}T{hour:D2}:{minute:D2}";
        }

        // One character-property run, in byte offsets of the WordDocument stream, with the properties that apply to it.
        private sealed class CharacterRun
        {
            public long ByteStart { get; set; }

            public long ByteEnd { get; set; }

            public List<(ushort Sprm, byte[] Operand)> Sprms { get; } = new List<(ushort Sprm, byte[] Operand)>();
        }
    }
}
