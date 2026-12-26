# MS-PPT research notes

Source: [MS-PPT: PowerPoint (.ppt) Binary File Format](https://learn.microsoft.com/en-us/openspecs/office_file_formats/ms-ppt/)

- Protocol revision read: v20241112 (released 2024-11-12). PDF of 1126 pages. Page numbers are the spec's printed page numbers.
- Scope: the PowerPoint 97-2003 binary format. Comments are the part this project needs first.
- Status: the streams, the record header, the Current User stream, and the comment records are summarised. Slide and shape records are not transcribed.

## Document map

| Spec section | Printed page | What it covers |
| --- | --- | --- |
| 2.1.1 Current User stream | 28 | Stream name `Current User`, holds CurrentUserAtom |
| 2.1.2 PowerPoint Document stream | 28 | The records of the presentation |
| 2.1.3 Pictures stream | 32 | Picture data (BLIPs) |
| 2.3.1 RecordHeader | 39 | The 8-byte record header |
| 2.3.2 CurrentUserAtom | 39 | Last editor and the offset of the latest user edit |
| 2.4.19 Comment author types | 96 | CommentIndex10Container and related records |
| 2.5.25 Comment10Container | 174 | A presentation comment |
| 2.5.26 to 2.5.29 Comment10 atoms | 175 to 177 | Author, text, initials, and display settings |

## Record type numbers (2.13.24)

- RT_Comment10 (container) 0x2EE0; RT_Comment10Atom 0x2EE1; RT_CString 0x0FBA; RT_BinaryTagDataBlob 0x138B; RT_ProgBinaryTag 0x138A.

## Record header (2.3.1, page 39)

- recVer (4 bits) and recInstance (12 bits) share the first 2 bytes. A recVer of `0xF` marks a container record.
- recType (2 bytes) names the record type (2.13.24 enumerates the types).
- recLen (4 bytes) is the length of the data that follows.

## Streams (2.1, page 28)

- `Current User`: one CurrentUserAtom (2.3.2). It says where the most recent user edit is in the PowerPoint Document stream.
- `PowerPoint Document`: the records of the presentation. Edits are appended, so the persist directory (2.3.4, page 42) says where each object is.
- `Pictures`: picture data, referenced by BLIP records.

## Comments (2.5.25 to 2.5.29, pages 174 to 177)

- A comment is a Comment10Container (2.5.25) with an author atom (2.5.26), a text atom (2.5.27), an optional initials atom (2.5.28), and a Comment10Atom (2.5.29). The Comment10Atom holds the display settings for the comment, and its date and time (a datetime of 16 bytes).
- The corpus file `poi/WithComments.ppt` has the comment "This is a test comment" (POI's `TestExtractor.testWithComments`). LibreOffice keeps that text when it writes PPTX.

## Where the comments are (2.5.24)

- A PP10SlideBinaryTagExtension is an rh (ProgBinaryTag) atom with a 16-byte tagName, then an rhData (BinaryTagDataBlob, 0x138B). The Comment10 containers are records in the body of that blob, after the other tag records.
- The reader walks containers (recVer 0xF) and BinaryTagDataBlob bodies, and reads each Comment10 container (0x2EE0): Comment10Atom (0x2EE1, index), CString (0x0FBA) with instance 0 for the author, 1 for the text, 2 for the initials. Text is UTF-16LE with trailing NULs removed.

## Result on the corpus

- `poi/WithComments.ppt`: one comment by Administrator (initials A), index 1, with the text "This is a test comment" (POI's test expects that text). LibreOffice's PPTX output has the same author, initials, index, and text.

## Open items

- The reader walks the whole record tree, not the current edit. PowerPoint appends edits, so an old copy of a comment may remain in the stream. Test this on a file that has a comment deleted or edited, before relying on the count.
- Comment dates (DateTimeStruct, 16 bytes) are not read.
