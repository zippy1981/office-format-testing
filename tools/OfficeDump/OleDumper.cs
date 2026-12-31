// <copyright file="OleDumper.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using OpenMcdf;

    /// <summary>Opens a Word Binary File and builds the dump: OLE entries plus the FIB.</summary>
    internal static class OleDumper
    {
        /// <summary>Dumps one file.</summary>
        /// <param name="path">The path of the .doc file.</param>
        /// <param name="mode">Whether the body is written plain or as annotated segments.</param>
        /// <param name="headersOnly">When true, only the file's structure and header fields are read: the entries, the FIB, the
        /// Publisher version and the revision authors. The body, revisions and comments are not read.</param>
        /// <returns>The report, which carries an error when the file is not a Word Binary File.</returns>
        public static Report Dump(string path, BodyMode mode = BodyMode.Plain, bool headersOnly = false)
        {
            ArgumentNullException.ThrowIfNull(path);

            var report = new Report { File = Path.GetFileName(path) };
            if (headersOnly)
            {
                // The four lists of body-level content are left out of the output, not left empty.
                report.RemoveContentLists();
            }
            else
            {
                report.InitContentLists();
            }

            try
            {
                using var root = RootStorage.OpenRead(path);
                ListEntries(root, string.Empty, report.Entries);

                if (!root.ContainsEntry("WordDocument") && root.ContainsEntry("Workbook"))
                {
                    // An Excel 97-2003 workbook (MS-XLS 2.1.7.20). The Workbook stream holds the records.
                    report.Format = "excel";
                    using var workbookStream = root.OpenStream("Workbook");
                    var workbook = new byte[workbookStream.Length];
                    workbookStream.ReadExactly(workbook, 0, workbook.Length);
                    if (!headersOnly)
                    {
                        report.CellComments!.AddRange(WorkbookReader.ReadComments(workbook, report.Notes));
                    }

                    return report;
                }

                if (!root.ContainsEntry("WordDocument") && !root.ContainsEntry("Workbook") && !root.ContainsEntry("PowerPoint Document") && PublisherReader.IsPublisher(root))
                {
                    // A Publisher file (.pub). Its content is not parsed: no public format specification exists.
                    report.Format = "publisher";
                    (report.PublisherVersionRaw, report.PublisherVersion) = PublisherReader.ReadVersion(root);
                    report.Notes.Add("Publisher content is not parsed: Microsoft publishes no Publisher format specification (docs/formats/ms-pub/README.md)");
                    return report;
                }

                if (!root.ContainsEntry("WordDocument") && root.ContainsEntry("PowerPoint Document"))
                {
                    // A PowerPoint 97-2003 presentation (MS-PPT 2.1.2). Comments are read from the record tree.
                    report.Format = "powerpoint";
                    using var pptStream = root.OpenStream("PowerPoint Document");
                    var document = new byte[pptStream.Length];
                    pptStream.ReadExactly(document, 0, document.Length);
                    if (!headersOnly)
                    {
                        report.SlideComments!.AddRange(PptReader.ReadComments(document, report.Notes));
                    }

                    return report;
                }

                if (!root.ContainsEntry("WordDocument"))
                {
                    report.Error = "no WordDocument stream: not a Word Binary File (MS-DOC 2.1.1)";
                    return report;
                }

                report.Format = "word";

                using var wordStream = root.OpenStream("WordDocument");
                var data = new byte[wordStream.Length];
                wordStream.ReadExactly(data, 0, data.Length);
                if (Word6Reader.IsWord6(data))
                {
                    // Word 6.0 and Word 95 (wIdent 0xA5DC): the text only; the Word 97 structures do not apply.
                    Word6Reader.Read(data, report, headersOnly);
                    return report;
                }

                var (fib, error) = FibReader.Read(data);
                report.Fib = fib;
                report.Error = error;

                // The author table lives in the table stream that fWhichTblStm names (2.5.2).
                if (fib is not null && fib.FWhichTblStm is { Length: > 0 } tableName && root.ContainsEntry(tableName))
                {
                    using var tableStream = root.OpenStream(tableName);
                    var table = new byte[tableStream.Length];
                    tableStream.ReadExactly(table, 0, table.Length);
                    FibReader.ReadRevisionAuthors(data, table, fib);
                    if (!headersOnly)
                    {
                        report.Revisions!.AddRange(RevisionReader.Read(data, table, fib));
                        report.Comments!.AddRange(CommentReader.Read(data, table, fib));
                        report.Body = ReadBody(data, table, fib);
                        if (mode == BodyMode.Annotated && report.Body is not null)
                        {
                            // The segments replace the plain body, so the dump holds one or the other.
                            report.AnnotatedBody = BodySegmenter.Build(report.Body, report.Revisions!, report.Comments!);
                            report.Body = null;
                        }
                    }
                }
            }
            catch (Exception ex) when (ex is FileFormatException or InvalidDataException or IOException or ArgumentException)
            {
                // A file that is not a compound file, or is damaged, is reported rather than crashing the tool.
                report.Entries.Clear();
                report.Fib = null;
                report.Error = $"not a readable compound file: {ex.Message}";
            }

            return report;
        }

        /// <summary>Walks every storage and stream depth first, recording paths such as "ObjectPool/_123/\u0003ObjInfo".</summary>
        /// <param name="storage">The storage to walk.</param>
        /// <param name="prefix">The path of the storage, with a trailing "/" when not empty.</param>
        /// <param name="into">The list that receives the entries.</param>
        public static void ListEntries(Storage storage, string prefix, List<DumpEntry> into)
        {
            foreach (var entry in storage.EnumerateEntries())
            {
                var path = prefix + entry.Name;
                if (entry.Type == EntryType.Stream)
                {
                    into.Add(new DumpEntry { Name = path, Kind = "stream", Size = entry.Length });
                }
                else if (entry.Type == EntryType.Storage)
                {
                    into.Add(new DumpEntry { Name = path + "/", Kind = "storage", Size = null });
                    if (storage.TryOpenStorage(entry.Name, out var child) && child is not null)
                    {
                        ListEntries(child, path + "/", into);
                    }
                }
            }
        }

        // The main document text: characters 0 to ccpText of the piece table. Encrypted text is not read.
        private static string? ReadBody(byte[] word, byte[] table, FibInfo fib)
        {
            if (fib.FEncrypted || fib.CcpText is not long ccpText)
            {
                return null;
            }

            var pieces = PieceTable.Read(table, word);
            if (pieces is null)
            {
                fib.Notes.Add("piece table is missing or malformed; body text not read");
                return null;
            }

            return PieceTable.TextBetween(word, pieces, 0, ccpText);
        }
    }
}
