# Suspected LibreOffice issues

LibreOffice is the baseline converter in this project. Its output is checked, not trusted. This log records each place where LibreOffice may be wrong, incomplete, or inconsistent with the specs or with another tool. Each entry states how it was found and how far it has been confirmed.

Status values:

- **observed**: seen in our output; no cause identified.
- **reproduced**: the same result on a clean profile and a fixed command.
- **confirmed**: the cause is in LibreOffice's code or the spec, and a second source agrees.
- **filed**: an upstream report exists. Filing needs the user's go-ahead.

## L1: `doc:"MS Word 97"` export writes nFib 0x0101

- Status: confirmed (source trace), not filed.
- Found by: converting a text document with LibreOffice 24.2.7.2 and reading the FIB.
- Detail: see `docs/formats/ms-doc/findings.md` (F1). LibreOffice labels the output Word 97, but the FIB declares a Word 2000/2002-era structure.
- Next: check whether Word 2003 and pandoc read the file the same way.

## L2: revision counts differ between DOCX and ODT output

- Status: observed, not reproduced on a second file.
- Found by: `corpus/files/poi/MarkAuthorsTable.doc`, converted to DOCX and ODT with the same LibreOffice build.
- Detail: DOCX has 9 `w:ins` and 5 `w:del`. ODT has 8 insertions and 4 deletions. The source has one more paragraph-mark insertion than the text runs show.
- Open question: is the ninth insertion a paragraph-mark change that ODT folds into a neighbour, or a LibreOffice export bug? Our reader also folds it (see `docs/formats/ms-doc/revisions-and-comments.md`), so the cause is not yet settled.
- Next: read the paragraph-mark revision in the MS-DOC spec, then compare the two outputs at paragraph level.

## L3: ww8scan.hxx offset comments do not match the FIB layout

- Status: confirmed as a documentation inconsistency in LibreOffice's source, not a runtime bug.
- Found by: reading `sw/source/filter/ww8/ww8scan.hxx` against MS-DOC FibRgFcLcb97 (pairs of 8 bytes from offset 154).
- Detail: some offset comments (for example `0x78`) do not match the 8-byte pair layout. The code uses the field names, and our reader uses the spec layout, so the mismatch does not change results. Our reader checks `fcSttbfRMark` against `poi/MarkAuthorsTable.doc` (fc 5626, lcb 66, four names), which supports the spec layout.
- Next: note the affected lines in a file-level comment in the reader, if it is useful. No filing.

## L4: the DOCX revision marks have no count for paragraph-mark changes

- Status: observed.
- Found by: the same file as L2.
- Detail: a paragraph-mark insertion appears as a `w:ins` with no text. Counting `w:ins` elements therefore counts paragraph marks as separate revisions, while counting runs does not. Any test that compares counts across formats must say which unit it counts.

## L5: XLS comment authors are dropped on import

- Status: observed, reproduced on two files.
- Found by: `corpus/files/poi/comments.xls` and `corpus/files/poi/SimpleWithComments.xls`, converted with LibreOffice 24.2.7.2 to XLSX and to ODS.
- Detail: the Note records name the authors ("Sven Nissel" for `comments.xls`, "Yegor Kozlov" for `SimpleWithComments.xls`, which POI's `TestExcelExtractor` also expects). LibreOffice writes "Unknown Author" for every comment in both outputs (`xl/comments1.xml` and the `dc:creator` in `content.xml`). The comment text is kept. For `SimpleWithComments.xls` the author also appears as a prefix in the text.
- Next: check whether LibreOffice reads `NoteSh.stAuthor` at all, using a file with no text prefix.
