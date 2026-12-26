# Word round-trip matrix (Phase 2)

**Date:** 2026-12-26
**Tool:** `scripts/roundtrip_matrix.py`, run in the dev container with LibreOffice 24.2.7.2 (headless) and OfficeDump from this branch.
**Output:** `artifacts/roundtrip/` (gitignored): `matrix.tsv` (Word), `matrix-binary.tsv` (Excel and PowerPoint), each original and final dump, and each intermediate file.

## What is run

For each `.doc` under `corpus/files`:

- Path A: `.doc` to `.docx` to `.doc`.
- Path B: `.doc` to `.odt` to `.doc`.

The original and each final `.doc` are dumped with OfficeDump. The script compares the plain `body`, the revision counts (insertions and deletions), and the comments (author and text). It also counts the revision marks in each intermediate file: `w:ins` and `w:del` in `word/document.xml` for DOCX, and `text:changed-region` in `content.xml` for ODT. OfficeDump reads only `.doc`, so the intermediate files are checked by these counts, not by a dump.

LibreOffice is the baseline converter. Its output is checked, not trusted: a difference below is a finding to record, not a fact to accept.

## Results

| File | Original | Path A (DOCX) | Path B (ODT) | Notes |
| --- | --- | --- | --- | --- |
| libreoffice/commented-table | 1 comment | body and comments kept | body and comments kept | |
| libreoffice/comments-nested | 3 comments | body and comments kept | body and comments kept | |
| libreoffice/continuous-sections | no marks | body kept | body kept | |
| libreoffice/gutter-left | no marks | body kept | body kept | |
| libreoffice/image-comment-at-char | 1 comment | body and comments kept | body and comments kept | |
| libreoffice/mailmerge | no marks | body kept | body differs (L7) | merge field text lost |
| libreoffice/redline-1 | unreadable | not run | not run | damaged header, byte order 0xFF20 (expected rejection) |
| libreoffice/shapes-line-ellipse | no marks | body differs (L7) | body kept | U+0008 added |
| libreoffice/tdf104239_numbering | no marks | body differs (L7) | body differs (L7) | page break and space lost |
| poi/FloatingPictures | 1 comment | body differs (L7) | body differs (L7) | quotes added, spaces lost |
| poi/MarkAuthorsTable | 9 insertions (one a paragraph mark), 5 deletions, 3 comments | 9 insertions, 4 deletions (L6), 3 comments | 9 insertions, 4 deletions (L6), 3 comments | body kept |
| poi/Picture_Alternative_Text | no marks | body kept | body kept | |
| poi/PasswordProtected | encrypted | not run | not run | LibreOffice asks for a password |
| poi/password_password_cryptoapi | encrypted | not run | not run | LibreOffice asks for a password |

All comments match on every file where the original has comments, both paths.

## Findings

- L2 (the paragraph-mark count): resolved in the dump. The dump reports the paragraph mark separately, so its 9 insertions match DOCX.
- L6 (new): two adjacent deletions by one author merge into one, and the second date is lost. This is the only revision-count change left on `MarkAuthorsTable.doc`.
- L8 (new): PowerPoint comment text loses carriage returns. See the Excel and PowerPoint section.
- L7 (new): body text changes on the round trip for five files. Only the page break and the merge field text look like content loss. Not yet reduced to small files.
- Reader fix found by this matrix: 8-bit text was decoded as Latin-1, not Windows-1252. Fixed in `PieceTable.cs`, with a test (`BodyTextTests.EightBitTextIsWindows1252`).

## Excel and PowerPoint

Each binary file goes through one OOXML format and one ODF format and back: `.xls` through XLSX and ODS, and `.ppt` through PPTX and ODP. The script compares comments only (cell comments for `.xls`, slide comments for `.ppt`): the count, the text, and the author.

| File | Original | Path A (XLSX / PPTX) | Path B (ODS / ODP) |
| --- | --- | --- | --- |
| poi/comments.xls | 3 cell comments, author "Sven Nissel" | 3 comments, author "Unknown Author" (L5) | 3 comments, author "Unknown Author" (L5) |
| poi/SimpleWithComments.xls | 3 cell comments, author "Yegor Kozlov" | 3 comments, author "Unknown Author" (L5), text kept | same as A |
| poi/WithComments.ppt | 1 slide comment, author "Administrator" | 1 comment, author kept, CR/LF changed (L8) | same as A |

- L5 (XLS author dropped) is confirmed on both paths.
- L8 (new): PowerPoint comment text loses carriage returns.

## Not covered yet

- Encrypted files. They need a password, which the corpus does not supply, so they are not converted.
- Any comparison that uses the XML or YAML forms of the intermediate files.
- Pandoc (Phase 3).
