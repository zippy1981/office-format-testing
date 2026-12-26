# Word round-trip matrix (Phase 2)

**Date:** 2026-12-26
**Tool:** `scripts/roundtrip_matrix.py`, run in the dev container with LibreOffice 24.2.7.2 (headless) and OfficeDump from this branch.
**Output:** `artifacts/roundtrip/` (gitignored): `matrix.tsv`, each original and final dump (`orig.json`, `A-final.json`, `B-final.json`), and each intermediate file.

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
| poi/MarkAuthorsTable | 8 insertions, 5 deletions, 3 comments | 8 insertions (9 in DOCX marks, L2), 4 deletions (L6), 3 comments | 8 insertions, 4 deletions (L6), 3 comments | body kept |
| poi/Picture_Alternative_Text | no marks | body kept | body kept | |
| poi/PasswordProtected | encrypted | not run | not run | LibreOffice asks for a password |
| poi/password_password_cryptoapi | encrypted | not run | not run | LibreOffice asks for a password |

All comments match on every file where the original has comments, both paths.

## Findings

- L2 (DOCX has 9 insertion marks, ODT and the dump show 8): still open. Seen again here on `MarkAuthorsTable.doc`.
- L6 (new): two adjacent deletions by one author merge into one, and the second date is lost. This is the only revision-count change on `MarkAuthorsTable.doc` apart from L2.
- L7 (new): body text changes on the round trip for five files. Only the page break and the merge field text look like content loss. Not yet reduced to small files.
- Reader fix found by this matrix: 8-bit text was decoded as Latin-1, not Windows-1252. Fixed in `PieceTable.cs`, with a test (`BodyTextTests.EightBitTextIsWindows1252`).

## Not covered yet

- `.xls` and `.ppt` round trips. The plan puts them in the XLS and PPT corpus work, and no matrix has been run for them.
- Encrypted files. They need a password, which the corpus does not supply, so they are not converted.
- Any comparison that uses the XML or YAML forms of the intermediate files.
- Pandoc (Phase 3).
