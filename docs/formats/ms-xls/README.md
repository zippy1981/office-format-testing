# MS-XLS research notes

Source: [MS-XLS: Excel Binary File Format (.xls) Structure](https://learn.microsoft.com/en-us/openspecs/office_file_formats/ms-xls/)

- Protocol revision read: v20250819 (released 2025-08-19). PDF of 647 pages. Page numbers are the spec's printed page numbers.
- Scope: the BIFF8 workbook format. Comments and shared-workbook revisions are the parts this project needs.
- Status: the file structure, the record header, the Workbook stream, and the records for comments, encryption, and revisions are summarised. Individual record bodies are not transcribed.

## Document map

| Spec section | Printed page | What it covers |
| --- | --- | --- |
| 2.1.4 Record | 57 | Record type, size, and data |
| 2.1.7.20 Workbook stream | 68 | The stream name is `Workbook` |
| 2.2.10 Encryption (password to open) | 165 | FILEPASS and the encryption types |
| 2.2.11 Shared workbooks | 166 | Revision logs and revision records |
| 2.4.21 BOF | 213 | Start of each substream |
| 2.4.117 FilePass | 297 | Encryption type of the workbook |
| 2.4.179 Note | 348 | A cell comment, or revision information about one |
| 2.4.181 Obj | 349 | The object that holds a comment's drawing |
| 2.4.224 to 2.4.233 RRD records | 384 to 387 | Revision log records (RRDHead, RRDInfo, RRDInsDel, RRDMove, and others) |

## Records (2.1.4, page 57)

- Each record is a 2-byte type, a 2-byte size, and the data. The size is at most 8224 bytes. Larger data continues in CONTINUE records.
- Records in the Workbook stream are grouped into substreams. Each substream starts with BOF (2.4.21) and ends with EOF.

## Workbook stream (2.1.7.20, page 68)

- The stream name is exactly `Workbook`, and a file has exactly one.
- It holds the globals substream, then the sheet substreams.

## Comments (2.4.179 Note, page 348; 2.5.186 NoteSh)

Layout used by the reader, checked against the spec and the sample files:

- NoteSh: row (2), col (2), grbit (2), idObj (2), stAuthor (XLUnicodeString at offset 8).
- Obj: the first subrecord is ftCmo. Its id is at offset 6 of the Obj body (2.5.143). Note.idObj names it.
- TxO: cchText at offset 10 (cbRuns at 12). The text is in the Continue records that follow; each starts with a flags byte, bit 0 set when the characters are 16-bit.
- XLUnicodeString (2.5.294): cch (2 bytes), flags (1 byte; bit 0 is fHighByte), then the characters.

- A Note record specifies a comment associated with a cell. In the Workbook stream its body is a NoteSh structure, and it must sit in a worksheet, dialog sheet, or macro sheet substream.
- In the revision log the body is a NoteRR structure, which records a revision to a comment.
- The NoteSh layout is not transcribed yet, so the cell address and author fields are not documented here.

## Encryption (2.4.117 FilePass, page 297)

- A FilePass record means the workbook is encrypted. `wEncryptionType` is `0x0000` (XOR obfuscation) or `0x0001` (RC4). The details are in MS-OFFCRYPTO.

## Shared workbooks and revisions (2.2.11, page 166)

- A shared workbook has a set of users and revision logs. Each log has a revision header (RRDHead) and records of the changes (RRDInsDel, RRDMove, and others).
- This is the XLS counterpart of tracked changes in Word. The corpus has no shared-workbook sample yet.

## Relevance to this project

- The dump reads Note, Obj, TxO, and Continue records from the Workbook stream (`cellComments` in the report). The cell, author, and text match POI's expected values and LibreOffice's output on `comments.xls` and `SimpleWithComments.xls`. LibreOffice drops the author; see `docs/libreoffice/issues.md` (L5).
- Sheet names come from BoundSheet8, matched to the BOF offset (lbPlyPos).

## Open items

- Encrypted workbooks (FilePass) are reported and not read.
- Shared-workbook revision logs (RRD records) are not read. Find a sample first.
