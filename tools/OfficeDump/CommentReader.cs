// <copyright file="CommentReader.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    using System;
    using System.Buffers.Binary;
    using System.Collections.Generic;

    /// <summary>
    /// Reads comments: the anchors in the main document (PlcfandRef, MS-DOC 2.8.7), the ranges of comment text
    /// in the comment subdocument (PlcfandTxt, 2.8.8), the author and initials (ATRDPre10, 2.9.7), and the author
    /// table (GrpXstAtnOwners, FIB field fcGrpXstAtnOwners).
    /// </summary>
    internal static class CommentReader
    {
        // Pair indices in FibRgFcLcb97, counted from fcStshfOrig at 0. Checked against the field order in MS-DOC 2.5.9
        // and LibreOffice's WW8Fib layout.
        private const int FcPlcfandRefIndex = 4;
        private const int FcPlcfandTxtIndex = 5;
        private const int FcGrpStAtnOwnersIndex = 36;

        private const int AtrdPre10Size = 30;
        private const int InitialsLength = 9;
        private const int IbstOffset = 20;
        private const int MaxXstLength = 56;
        private const char AnnotationMark = '\u0005';
        private const char ParagraphMark = '\r';

        /// <summary>Reads the comments of the document.</summary>
        /// <param name="word">The WordDocument stream.</param>
        /// <param name="table">The table stream named by fWhichTblStm.</param>
        /// <param name="fib">The FIB read from the WordDocument stream.</param>
        /// <returns>The comments in document order, or an empty list when there are none or they cannot be read.</returns>
        internal static List<Comment> Read(byte[] word, byte[] table, FibInfo fib)
        {
            ArgumentNullException.ThrowIfNull(word);
            ArgumentNullException.ThrowIfNull(table);
            ArgumentNullException.ThrowIfNull(fib);

            var comments = new List<Comment>();
            if (fib.FEncrypted || fib.CcpAtn is not long ccpAtn || ccpAtn == 0)
            {
                return comments;
            }

            if (fib.CcpText is not long ccpText || fib.CcpFtn is not long ccpFtn || fib.CcpHdd is not long ccpHdd)
            {
                fib.Notes.Add("FibRgLw97 counts are not readable; comments not read");
                return comments;
            }

            var (refOff, refLen) = PieceTable.TableRange(table, word, FcPlcfandRefIndex);
            if (refLen == 0)
            {
                fib.Notes.Add("ccpAtn is nonzero but PlcfandRef is empty; comments not read");
                return comments;
            }

            // PlcfandRef: n+1 CPs (4 bytes each), then n ATRDPre10 (30 bytes each). So length = 4 + 34n.
            if (refLen < 4 + AtrdPre10Size + 4 || (refLen - 4) % (4 + AtrdPre10Size) != 0)
            {
                fib.Notes.Add("PlcfandRef length does not fit n CPs and n ATRDPre10; comments not read");
                return comments;
            }

            var n = (refLen - 4) / (4 + AtrdPre10Size);
            var (txtOff, txtLen) = PieceTable.TableRange(table, word, FcPlcfandTxtIndex);

            // PlcfandTxt has n+2 CPs: n range starts, the end of the last range, and one ignored CP (2.8.8).
            if (txtLen != 4 * (n + 2))
            {
                fib.Notes.Add("PlcfandTxt does not have n+2 CPs for n comments; comments not read");
                return comments;
            }

            var owners = ReadOwners(table, word, fib);
            var pieces = PieceTable.Read(table, word);
            if (pieces is null)
            {
                fib.Notes.Add("piece table (Clx) is missing or malformed; comments not read");
                return comments;
            }

            // The comment subdocument begins after the main, footnote, and header subdocuments (2.3.4).
            var commentBase = ccpText + ccpFtn + ccpHdd;
            for (var i = 0; i < n; i++)
            {
                var anchor = BinaryPrimitives.ReadInt32LittleEndian(table.AsSpan(refOff + (4 * i)));
                var atrd = refOff + (4 * (n + 1)) + (AtrdPre10Size * i);
                var ibst = BinaryPrimitives.ReadInt16LittleEndian(table.AsSpan(atrd + IbstOffset));
                var start = BinaryPrimitives.ReadInt32LittleEndian(table.AsSpan(txtOff + (4 * i)));
                var end = BinaryPrimitives.ReadInt32LittleEndian(table.AsSpan(txtOff + (4 * (i + 1))));

                if (CharAtOrNull(word, pieces, anchor) != AnnotationMark)
                {
                    fib.Notes.Add($"comment {i} anchor at CP {anchor} is not character 0x05");
                }

                var raw = PieceTable.TextBetween(word, pieces, commentBase + start, commentBase + end);
                comments.Add(new Comment
                {
                    Author = ibst >= 0 && ibst < owners.Count ? owners[ibst] : null,
                    Initials = ReadInitials(table, atrd),
                    AnchorCp = anchor,
                    Text = Trim(raw),
                });
            }

            return comments;
        }

        // GrpXstAtnOwners: XSTs back to back (a 2-byte cch, then cch UTF-16 characters), lcb bytes in all.
        private static List<string> ReadOwners(byte[] table, byte[] word, FibInfo fib)
        {
            var owners = new List<string>();
            var (offset, length) = PieceTable.TableRange(table, word, FcGrpStAtnOwnersIndex);
            var pos = offset;
            var end = offset + length;
            while (pos + 2 <= end)
            {
                var cch = BinaryPrimitives.ReadUInt16LittleEndian(table.AsSpan(pos));
                pos += 2;
                if (cch >= MaxXstLength || pos + (2 * cch) > end)
                {
                    fib.Notes.Add("GrpXstAtnOwners has a malformed name; the remaining names are not read");
                    break;
                }

                owners.Add(System.Text.Encoding.Unicode.GetString(table, pos, 2 * cch));
                pos += 2 * cch;
            }

            return owners;
        }

        // LPXCharBuffer9 (ATRDPre10.xstUsrInitl): a 2-byte cch, then up to 9 UTF-16 characters.
        private static string? ReadInitials(byte[] table, int atrd)
        {
            var cch = Math.Min((int)BinaryPrimitives.ReadUInt16LittleEndian(table.AsSpan(atrd)), InitialsLength);
            if (cch == 0)
            {
                return null;
            }

            return System.Text.Encoding.Unicode.GetString(table, atrd + 2, 2 * cch);
        }

        private static char? CharAtOrNull(byte[] word, List<PieceTable.Piece> pieces, long cp) => PieceTable.CharAt(word, pieces, cp);

        // The range starts with character 0x05 and ends with a paragraph mark (2.8.8). Neither belongs in the text.
        private static string Trim(string raw)
        {
            var text = raw;
            if (text.Length > 0 && text[0] == AnnotationMark)
            {
                text = text.Substring(1);
            }

            if (text.Length > 0 && text[text.Length - 1] == ParagraphMark)
            {
                text = text.Substring(0, text.Length - 1);
            }

            return text;
        }
    }
}
