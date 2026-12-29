# Suspected LibreOffice issues

LibreOffice is the baseline converter in this project. Its output is checked, not trusted. This log records each place where LibreOffice may be wrong, incomplete, or inconsistent with the specs or with another tool. Each entry states how it was found and how far it has been confirmed.

Status values:

- **observed**: seen in our output; no cause identified.
- **reproduced**: the same result on a clean profile and a fixed command.
- **confirmed**: the cause is in LibreOffice's code or the spec, and a second source agrees.
- **filed**: an upstream report exists. Filing needs the user's go-ahead.

## L1: `doc:"MS Word 97"` export writes nFib 0x0101

- Status: confirmed against real Word 97 output. Not filed.
- Found by: converting a text document with LibreOffice 24.2.7.2 and reading the FIB.
- Real comparison (LibreOffice 26.2.7.3): the user's `corpus/files/ms-office-created/Office 97 On Reactos.doc`, made by Microsoft Word 8.0 (Word 97) on ReactOS, has nFib 0x00C1, cbRgFcLcb 93 and fComplex set. The LibreOffice export of the same text has nFib 0x0101, cbRgFcLcb 136 and fComplex clear, and no creating application in its metadata. The corpus survey agrees: every file that names Microsoft Word 8.0, 9.0 or 10.0 or Microsoft Office Word as its creator has nFib 0x00C1, and 17 corpus files have 0x0101 with no creator (see `docs/formats/ms-doc/findings.md`, F1, follow-up).
- Consequence found on the round trip: our dump gives the same 146 characters. antiword reads the real file (30 words) but refuses the export ("the text stream of this file is too small to handle"), so this readers' behaviour depends on the nFib header.
- Detail: see `docs/formats/ms-doc/findings.md` (F1). LibreOffice labels the output Word 97, but the FIB declares a Word 2000/2002-era structure.
- Next: check whether Word 2003 and pandoc read the file the same way.

## L2: revision counts differ between DOCX and ODT output

- Status: resolved in the dump. Its paragraph-mark count now matches DOCX. The ODT figure below is not re-checked.
- Found by: `corpus/files/poi/MarkAuthorsTable.doc`, converted to DOCX and ODT with the same LibreOffice build.
- Detail: DOCX has 9 `w:ins` and 5 `w:del`. The source has one paragraph-mark insertion that the dump used to fold into a text run (CP 1653, a CR at the start of the run "Adding something else for tracked change"). The dump now reports it as its own revision with `paragraphMark` true, so it counts 9 insertions and 5 deletions, the same as the DOCX `w:ins` and `w:del`.
- Not settled: the ODT count of 8 insertions in an earlier note. Our matrix counts ODT as `text:changed-region` elements (12 on this file), and that is a different unit, so the 8 was not reproduced here.

## L3: ww8scan.hxx offset comments do not match the FIB layout

- Status: confirmed as a documentation inconsistency in LibreOffice's source, not a runtime bug.
- Found by: reading `sw/source/filter/ww8/ww8scan.hxx` against MS-DOC FibRgFcLcb97 (pairs of 8 bytes from offset 154).
- Detail: some offset comments (for example `0x78`) do not match the 8-byte pair layout. The code uses the field names, and our reader uses the spec layout, so the mismatch does not change results. Our reader checks `fcSttbfRMark` against `poi/MarkAuthorsTable.doc` (fc 5626, lcb 66, four names), which supports the spec layout.
- Next: note the affected lines in a file-level comment in the reader, if it is useful. No filing.

## L4: the DOCX revision marks have no count for paragraph-mark changes

- Status: observed, and the dump now separates paragraph marks.
- Found by: the same file as L2.
- Detail: a paragraph-mark insertion appears as a `w:ins` with no text. Counting `w:ins` elements counts paragraph marks as revisions. The dump now reports each paragraph mark as its own revision with `paragraphMark` true, so its counts are per mark in the same way as `w:ins`. Counts that count text runs instead still differ, and a test that compares across formats must say which unit it counts.

## L5: XLS comment authors are dropped on import

- Status: observed, reproduced on two files.
- Found by: `corpus/files/poi/comments.xls` and `corpus/files/poi/SimpleWithComments.xls`, converted with LibreOffice 24.2.7.2 to XLSX and to ODS.
- Detail: the Note records name the authors ("Sven Nissel" for `comments.xls`, "Yegor Kozlov" for `SimpleWithComments.xls`, which POI's `TestExcelExtractor` also expects). LibreOffice writes "Unknown Author" for every comment in both outputs (`xl/comments1.xml` and the `dc:creator` in `content.xml`). The comment text is kept. For `SimpleWithComments.xls` the author also appears as a prefix in the text.
- Next: check whether LibreOffice reads `NoteSh.stAuthor` at all, using a file with no text prefix.

## L6: adjacent deletions by one author merge, and the second date is lost

- Status: observed on the round trip, reproduced on two paths (DOCX and ODT).
- Found by: `corpus/files/poi/MarkAuthorsTable.doc`, run through `scripts/roundtrip_matrix.py` with LibreOffice 24.2.7.2.
- Detail: the original has two deletions by " " at CPs 1262-1263 (dated 2010-05-26T09:55) and 1263-1265 (dated 09:54). After either round trip they are one deletion at 1262-1265 with the first date, 09:55. The text is kept ("ile"), but the count drops from 5 deletions to 4, and the 09:54 date is gone.
- Tracked in this repository as issue #21. Not filed upstream.
- Next: check whether LibreOffice merges any adjacent redlines by one author, or only when the dates are close.

## L7: body text changes on round trip (shapes, page break, space, merge fields)

- Status: observed on the round trip. Not analysed to the cause.
- Found by: `scripts/roundtrip_matrix.py` on the corpus .doc files, comparing the plain `body` of the original with the body after doc to docx to doc, and doc to odt to doc.
- Detail: `shapes-line-ellipse.doc` gains one U+0008 (drawing anchor) per shape in the body after the DOCX path. `tdf104239_numbering.doc` loses a space and a U+000C (page break) on the DOCX path, and the page break on the ODT path. `mailmerge.doc` loses its MERGEFIELD field text and field end marks (U+0013, U+0014, U+0015) on the ODT path. `FloatingPictures.doc` gains straight double quotes and loses spaces on both paths.
- Next: decide which of these are content loss, and reduce each to a small file. Only the page break and the merge fields look like content loss.

## Corrected: 8-bit text was read as Latin-1 (our bug, not LibreOffice)

- The matrix showed `FloatingPictures.doc` with U+0092 where LibreOffice has U+2019. Word stores 8-bit text in the ANSI code page, so the dump was decoding it wrongly. `tools/OfficeDump/PieceTable.cs` now uses Windows-1252 (commit on the `phase-2l-roundtrip-matrix` layer). This is right for Western documents. A document in another ANSI code page would still be decoded wrongly, because the reader does not yet read the document's code page.

## L8: PowerPoint comment text loses carriage returns on round trip

- Status: observed on the round trip, both paths (PPTX and ODP).
- Found by: `corpus/files/poi/WithComments.ppt`, through `scripts/roundtrip_matrix.py`.
- Detail: the comment text is "This is a test comment\r\n\r\nIt is on the first, only slide". After either round trip it is the same text with "\n" in place of "\r\n". The author ("Administrator") and the count are kept.
- Next: check whether this is LibreOffice normalising line breaks on import or on export.
