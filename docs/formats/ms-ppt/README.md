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

## Relevance to this project

- The dump reports PPT files as "not a Word file", which is correct. It does not read the `PowerPoint Document` stream yet.
- Records are nested, so the reader must handle container records before it can read comments.

## Open items

- Transcribe the Comment10 records and check the text against `WithComments.ppt`.
- Decide whether the dump reads only the record tree or also the comments.
