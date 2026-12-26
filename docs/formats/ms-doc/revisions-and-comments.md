# Tracked changes and comments in Word binary (.doc) files

This note records what revisions (tracked changes) and comments look like inside a `.doc`, using MS-DOC [rev 2026-02-17] section numbers. It also records what the test corpus shows, and which tool produced each observation. Only the spec text is a source for the structure. Observations from LibreOffice are its reading of the file, not the truth.

## 1. Tracked insertions and deletions

Revision marks are character formatting. The text stays in the piece table, and a property marks it as inserted or deleted.

- `sprmCFRMarkIns` (0x0801) marks text as inserted revision text. Its operand is a ToggleOperand.
- `sprmCFRMarkDel` (0x0800) marks text as deleted revision text. Its operand is a ToggleOperand.
- `sprmCIbstRMark` (0x4804) gives the author of an insertion. It is an index (zero-based) into `SttbfRMark`. Index 0 is the "unknown" author.
- `sprmCDttmRMark` (0x6805) gives the date and time of an insertion, as a DTTM.
- These are recorded only when revision marking was on at the time of the edit.
- `SttbfRMark` (2.9.290) is the author-name table. Its offset is `fcSttbfRMark` in the Table stream, from FibRgFcLcb97.
- Property revisions (formatting changes) keep the old properties under a separate property revision mark, and the spec describes preserved paragraph properties for it. The exact sprms for these are not yet identified, so they are an open item.

Observed (corpus file `poi/MarkAuthorsTable.doc`):

- POI's `TestRevisionMarkAuthorTable` expects four authors in the table: `Unknown`, `BSanders`, a single space, and `Ryan Lauck`. This is the expected value for the author table.
- LibreOffice to DOCX: 9 `w:ins`, 5 `w:del`. LibreOffice to ODT: 8 insertions, 4 deletions, 12 changed regions.
- The dump reads `SttbfRMark` and reports the author names as `revisionAuthors`. It matches POI's expected list exactly.
- Deletions have their own author and date sprms: `sprmCIbstRMarkDel` (0x4863) and `sprmCDttmRMarkDel` (0x6864), per the MS-DOC sprm table. An absent author means index 0, and a date of 1/1/1900 means not recorded.
- The dump reads these sprms (`revisions` in the JSON). On `MarkAuthorsTable.doc` it finds 5 deletions and 9 insertions. LibreOffice writes 5 `w:del` and 9 `w:ins`. The deletion authors match. One of the insertions is a paragraph mark (the CR at CP 1653, which starts the run "Adding something else for tracked change"). The mark carries the same insertion sprm as text, so the reader splits each CR out of its run and sets `paragraphMark` true.

Where the author table is: `fcSttbfRMark` is the 52nd fc/lcb pair in `FibRgFcLcb97` (index 51, counted from `fcStshfOrig` at index 0). Its 8-byte entry is at FIB offset 154 + 8 × 51 = 562. This is verified against `poi/MarkAuthorsTable.doc`: the entry gives `fc` 5626 and `lcb` 66, and the Sttbf there has `fExtend` 0xFFFF, `cData` 4, and the four names.

## 2. Comments

A comment has three parts: an anchor in the main text, the comment text, and metadata.

- The anchor is character `U+0005` in the main text, which the spec calls an annotation reference character (see `PlcfandRef`). The range it marks is the comment range.
- `PlcfandRef` (2.8.7, at `fcPlcfandRef`) holds one `ATRDPre10` (30 bytes) per comment. The `ATRDPre10` gives the author initials, `ibst` (an index into the author names), and `lTagBkmk` (a bookmark identifier).
- `PlcfandTxt` (2.8.8) gives the comment text, in the annotation subdocument. Its length is `ccpAtn` in the FIB (2.5.4).
- `AtrdExtra` (2.9.5) and `ATRDPost10` (2.9.6) give the reply tree: each comment's depth and the index of its parent, plus extra fields.
- `ATRDPre10` is defined in 2.9.7.

Observed:

| File | Dump `ccpAtn` | LibreOffice to DOCX |
| --- | --- | --- |
| `libreoffice/comments-nested.doc` | 30 | 2 comment ranges, 3 references |
| `libreoffice/commented-table.doc` | 8 | 1 comment |
| `libreoffice/image-comment-at-char.doc` | 5 | 1 comment |
| `poi/FloatingPictures.doc` | 21 | 1 comment |
| `poi/MarkAuthorsTable.doc` | 60 | 3 comment references |

The dump reads these comments (`comments` in the JSON): anchor CP, author, initials, and text. On the three LibreOffice files and `MarkAuthorsTable.doc`, the authors and texts match LibreOffice's `comments.xml` exactly. `FloatingPictures.doc` is not compared yet.

Layout used (checked against the spec text; field pairs counted from `fcStshfOrig`):

- `PlcfandRef` (pair 4): n+1 CPs, then n `ATRDPre10` of 30 bytes each. The initials are an `LPXCharBuffer9`, then `ibst` (author index), then `bitsNotUsed`, `grfNotused`, and `lTagBkmk`.
- `PlcfandTxt` (pair 5): n+2 CPs. Range i runs from CP i to CP i+1, relative to the comment subdocument, which begins at `ccpText + ccpFtn + ccpHdd`.
- `GrpXstAtnOwners` (pair 36): XSTs back to back, each a 2-byte count and UTF-16 characters. `ibst` indexes this list.

Files with `ccpAtn` of zero (`continuous-sections`, `gutter-left`, `mailmerge`, `shapes-line-ellipse`, `tdf104239_numbering`) produced no comment markers in LibreOffice's DOCX output. The FIB count and the converted output agree on all of these.

## 3. What the converted formats look like

These are the target forms that LibreOffice writes. They are the conversion targets for the matrix, not the truth.

- DOCX: `w:ins` and `w:del` around revised runs, `w:rPrChange` and `w:pPrChange` for property changes, `w:commentRangeStart`, `w:commentRangeEnd`, `w:commentReference`, and `word/comments.xml`.
- ODT: `text:changed-region` with `text:insertion` and `text:deletion` (both observed), plus `office:annotation` for comments (observed). A `text:format-change` for property revisions is expected in ODF but is not in the corpus yet.

## 4. Open items

- Find a `.doc` with a tracked paragraph-mark deletion and a format change. None of the current corpus files has one.
- Paragraph-mark deletions: none in the corpus yet. Insertions are read (see above). A paragraph mark carries the same sprms as text, found on its own CR character (CP), so no separate paragraph-property reading is needed for it.
- Read `PlcfandRef` and `PlcfandTxt` so the dump can list each comment's author and text range.
- Decide the first-release scope for revisions in the dump tool (see plan Phase 1d).

## Corpus files used

See `corpus/MANIFEST.md`. The files are `poi/MarkAuthorsTable.doc`, `poi/FloatingPictures.doc`, `libreoffice/comments-nested.doc`, `libreoffice/commented-table.doc`, and `libreoffice/image-comment-at-char.doc`.
