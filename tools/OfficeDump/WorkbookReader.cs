// <copyright file="WorkbookReader.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    using System;
    using System.Buffers.Binary;
    using System.Collections.Generic;
    using System.Text;

    /// <summary>
    /// Reads cell comments from the Workbook stream of an .xls file (MS-XLS 2.1.7.20). A Note record names a cell,
    /// an author, and an Obj record by id; the Obj record is followed by a TxO record and its Continue records,
    /// which hold the text. BoundSheet8 records give the sheet names, matched by the BOF offset (lbPlyPos).
    /// </summary>
    internal static class WorkbookReader
    {
        private const ushort RecordBof = 0x0809;
        private const ushort RecordBoundSheet8 = 0x0085;
        private const ushort RecordNote = 0x001C;
        private const ushort RecordObj = 0x005D;
        private const ushort RecordTxO = 0x01B6;
        private const ushort RecordContinue = 0x003C;
        private const ushort RecordFilePass = 0x002F;

        // TxO (2.4.329): cchText is at offset 10, after grbit, rot, and two reserved fields and one more reserved field.
        private const int TxOCchTextOffset = 10;

        // Within the Obj record, the ftCmo subrecord starts at offset 0 and its id field is at offset 6 (2.5.143).
        private const int FtCmoIdOffset = 6;

        /// <summary>Reads the cell comments of a workbook.</summary>
        /// <param name="workbook">The Workbook stream.</param>
        /// <param name="notes">Receives notes when something cannot be read.</param>
        /// <returns>The comments in stream order.</returns>
        internal static List<CellComment> ReadComments(byte[] workbook, List<string> notes)
        {
            ArgumentNullException.ThrowIfNull(workbook);
            ArgumentNullException.ThrowIfNull(notes);

            var records = ReadRecords(workbook, notes);
            var result = new List<CellComment>();
            if (records.Exists(r => r.Type == RecordFilePass))
            {
                notes.Add("workbook has FilePass: encrypted, comments not read");
                return result;
            }

            var sheets = BoundSheets(records);
            var sheetAtOffset = new Dictionary<int, string?>();
            foreach (var sheet in sheets)
            {
                sheetAtOffset[sheet.Offset] = sheet.Name;
            }

            // Pair each Obj id with the TxO text that follows it in the same substream.
            var textByObjId = new Dictionary<ushort, string>();
            var pendingObjId = (ushort?)null;
            string? currentSheet = null;
            foreach (var record in records)
            {
                switch (record.Type)
                {
                    case RecordBof:
                        currentSheet = sheetAtOffset.TryGetValue(record.Offset, out var name) ? name : null;
                        pendingObjId = null;
                        break;
                    case RecordObj when record.Data.Length >= FtCmoIdOffset + 2:
                        pendingObjId = BinaryPrimitives.ReadUInt16LittleEndian(record.Data.AsSpan(FtCmoIdOffset));
                        break;
                    case RecordTxO when pendingObjId is ushort id:
                        textByObjId[id] = ReadTxOText(records, record, notes);
                        pendingObjId = null;
                        break;
                    default:
                        break;
                }
            }

            currentSheet = null;
            foreach (var record in records)
            {
                if (record.Type == RecordBof)
                {
                    currentSheet = sheetAtOffset.TryGetValue(record.Offset, out var name) ? name : null;
                }
                else if (record.Type == RecordNote)
                {
                    result.Add(ReadNote(record, currentSheet, textByObjId, notes));
                }
            }

            return result;
        }

        // Each record is a 2-byte type, a 2-byte size, and the data (2.1.4). CONTINUE records are kept as records too.
        private static List<Record> ReadRecords(byte[] workbook, List<string> notes)
        {
            var records = new List<Record>();
            var pos = 0;
            while (pos + 4 <= workbook.Length)
            {
                var type = BinaryPrimitives.ReadUInt16LittleEndian(workbook.AsSpan(pos));
                var size = BinaryPrimitives.ReadUInt16LittleEndian(workbook.AsSpan(pos + 2));
                if (pos + 4 + size > workbook.Length)
                {
                    notes.Add($"record at offset {pos} runs past the end of the Workbook stream");
                    break;
                }

                records.Add(new Record(pos, type, workbook.AsSpan(pos + 4, size).ToArray()));
                pos += 4 + size;
            }

            return records;
        }

        // BoundSheet8 (2.4.28): lbPlyPos (4 bytes, the BOF offset of the sheet), hsState, dt, then a ShortXLUnicodeString name.
        private static List<(int Offset, string? Name)> BoundSheets(List<Record> records)
        {
            var sheets = new List<(int Offset, string? Name)>();
            foreach (var record in records)
            {
                if (record.Type != RecordBoundSheet8 || record.Data.Length < 8)
                {
                    continue;
                }

                var offset = (int)BinaryPrimitives.ReadUInt32LittleEndian(record.Data.AsSpan(0));
                var cch = record.Data[6];
                var flags = record.Data[7];
                var name = ReadChars(record.Data, 8, cch, (flags & 1) != 0);
                sheets.Add((offset, name));
            }

            return sheets;
        }

        // NoteSh (2.5.186): row (2), col (2), grbit (2), idObj (2), then stAuthor (an XLUnicodeString at offset 8).
        private static CellComment ReadNote(Record record, string? sheet, Dictionary<ushort, string> textByObjId, List<string> notes)
        {
            var data = record.Data;
            var row = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(0));
            var col = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(2));
            var idObj = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(6));
            var author = data.Length >= 10
                ? ReadXlUnicodeString(data, 8, out _)
                : null;

            if (!textByObjId.TryGetValue(idObj, out var text))
            {
                notes.Add($"comment at {CellAddress(row, col)} has no TxO text for object id {idObj}");
                text = string.Empty;
            }

            return new CellComment
            {
                Sheet = sheet,
                Cell = CellAddress(row, col),
                Author = author,
                Text = text,
            };
        }

        // TxO (2.4.329): the text itself is in the following Continue records,
        // each starting with a flags byte that says whether its characters are 16-bit.
        private static string ReadTxOText(List<Record> records, Record txo, List<string> notes)
        {
            var cchText = BinaryPrimitives.ReadUInt16LittleEndian(txo.Data.AsSpan(TxOCchTextOffset));
            if (cchText == 0)
            {
                return string.Empty;
            }

            var text = new StringBuilder();
            var remaining = (int)cchText;
            var index = records.IndexOf(txo);
            for (var i = index + 1; i < records.Count && remaining > 0; i++)
            {
                var next = records[i];
                if (next.Type != RecordContinue)
                {
                    break;
                }

                if (next.Data.Length == 0)
                {
                    break;
                }

                var wide = (next.Data[0] & 1) != 0;
                var width = wide ? 2 : 1;
                var available = (next.Data.Length - 1) / width;
                var take = Math.Min(remaining, available);
                text.Append(ReadChars(next.Data, 1, take, wide));
                remaining -= take;
            }

            if (remaining > 0)
            {
                notes.Add("TxO text is shorter than cchText; Continue records missing");
            }

            return text.ToString();
        }

        // XLUnicodeString (2.5.294): cch (2 bytes), flags (1 byte; bit 0 is fHighByte), then the characters.
        private static string? ReadXlUnicodeString(byte[] data, int offset, out int next)
        {
            next = offset;
            if (offset + 3 > data.Length)
            {
                return null;
            }

            var cch = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(offset));
            var wide = (data[offset + 2] & 1) != 0;
            var start = offset + 3;
            var bytes = cch * (wide ? 2 : 1);
            if (start + bytes > data.Length)
            {
                return null;
            }

            next = start + bytes;
            return ReadChars(data, start, cch, wide);
        }

        private static string ReadChars(byte[] data, int start, int count, bool wide)
        {
            if (wide)
            {
                return Encoding.Unicode.GetString(data, start, count * 2);
            }

            return Encoding.Latin1.GetString(data, start, count);
        }

        // Row and column are zero-based (2.5.186 uses Rw and Col). The column is written in letters, as in "A" to "XFD".
        private static string CellAddress(int row, int col)
        {
            var letters = new StringBuilder();
            var c = col + 1;
            while (c > 0)
            {
                var rem = (c - 1) % 26;
                letters.Insert(0, (char)('A' + rem));
                c = (c - 1) / 26;
            }

            return letters.ToString() + (row + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        private sealed record Record(int Offset, ushort Type, byte[] Data);
    }
}
