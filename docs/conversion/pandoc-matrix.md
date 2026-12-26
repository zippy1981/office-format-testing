# Pandoc matrix (Phase 3)

**Date:** 2026-12-26
**Tool:** `scripts/pandoc_matrix.py`, run in the dev container (pandoc 3.1.3, LibreOffice 24.2.7.2) and in CI (`.github/workflows/pandoc-matrix.yml`, which installs the distribution's LibreOffice and pandoc).
**Output:** `artifacts/pandoc/` (gitignored): `matrix.tsv`, and per file the LibreOffice DOCX, ODT and text, pandoc's span counts, and the round-trip DOCX.
**Check:** the script exits with 1 on any difference that is not in its known-difference tables. The CI job runs it, so a new difference fails CI.

## What is run

For each `.doc` under `corpus/files` that LibreOffice can open:

### DOCX path

1. LibreOffice writes a DOCX (pandoc's input) and a plain-text file (the reference text).
2. Pandoc reads the DOCX with `--track-changes=all` as JSON and counts its insertion, paragraph-insertion, deletion and comment-start spans.
3. The DOCX XML gives the reference counts: `w:ins`, `w:del`, comments, comment references, and comment ranges.
4. Pandoc writes plain text. It is compared with LibreOffice's text, character by character, with whitespace, table rules, list markers, image placeholders and comment text ignored.
5. Pandoc writes a DOCX again (the round trip). Its `w:ins`, `w:del` and comments are counted and compared with the original.

### ODT path

1. LibreOffice writes an ODT. The changed regions in `content.xml` are counted, pandoc reads the ODT as plain text (compared as in step 4), and pandoc's tracked-change spans are counted.

Pandoc and LibreOffice are both baselines. A difference is a finding to record, not a verdict.

## Results

| File | DOCX insertions (pandoc) | DOCX deletions (pandoc) | Comment ranges (pandoc) | Point comments | Text | ODT changes (pandoc spans) | Round trip ins / del / comments |
| --- | --- | --- | --- | --- | --- | --- | --- |
| libreoffice/commented-table | 0 (0) | 0 (0) | 1 (1) | 0 | 1.0000 | 0 (0) | 0 / 0 / 1 |
| libreoffice/comments-nested | 0 (0) | 0 (0) | 2 (2) | 1 | 1.0000 | 0 (0) | 0 / 0 / 2 |
| libreoffice/continuous-sections | 0 (0) | 0 (0) | 0 (0) | 0 | 1.0000 | 0 (0) | 0 / 0 / 0 |
| libreoffice/gutter-left | 0 (0) | 0 (0) | 0 (0) | 0 | 1.0000 | 0 (0) | 0 / 0 / 0 |
| libreoffice/image-comment-at-char | 0 (0) | 0 (0) | 1 (1) | 0 | 1.0000 | 0 (0) | 0 / 0 / 1 |
| libreoffice/mailmerge | 0 (0) | 0 (0) | 0 (0) | 0 | 1.0000 | 0 (0) | 0 / 0 / 0 |
| libreoffice/shapes-line-ellipse | 0 (0) | 0 (0) | 0 (0) | 0 | 1.0000 | 0 (0) | 0 / 0 / 0 |
| libreoffice/tdf104239_numbering | 0 (0) | 0 (0) | 0 (0) | 0 | 0.9876 | 0 (0) | 0 / 0 / 0 |
| poi/FloatingPictures | 0 (0) | 0 (0) | 1 (1) | 0 | 0.9971 | 0 (0) | 0 / 0 / 1 |
| poi/MarkAuthorsTable | 9 (8 + 1 paragraph) | 5 (4) | 0 (0) | 3 | 0.9987 | 12 (0) | 8 / 4 / 0 |
| poi/Picture_Alternative_Text | 0 (0) | 0 (0) | 0 (0) | 0 | 1.0000 | 0 (0) | 0 / 0 / 0 |

Not run: `libreoffice/redline-1` (damaged) and the two encrypted files (no password). LibreOffice cannot convert them.

The ODT text similarity is 0.9964 on MarkAuthorsTable, 0.9985 on FloatingPictures, and 1.0 on the rest, except `libreoffice/mailmerge` at 0.5 (see L7 below).

## Findings

- **Insertions match.** On MarkAuthorsTable, pandoc's 8 insertion spans and 1 paragraph-insertion span equal the 9 `w:ins`. Pandoc labels the paragraph mark separately, as the dump does (see `docs/formats/ms-doc/revisions-and-comments.md`).
- **Deletions differ by one.** The DOCX has 5 `w:del` and pandoc reports 4 spans. The "i" and "le" deletions were already one run in LibreOffice's DOCX (L6, issue #21). The fifth is a single-space deletion by BSanders, which pandoc does not report. That is inferred by elimination, not confirmed in the JSON.
- **Point comments are not read.** A comment with a reference but no range is not read by pandoc. MarkAuthorsTable has 3 of them, and comments-nested has 1. Pandoc reports no span for them, and their text ("Test comment", "What Diagram") does not appear in pandoc's output.
- **Pandoc's ODT reader reads no tracked changes.** MarkAuthorsTable's ODT has 12 changed regions, and pandoc reports none, in either mode.
- **Round trip loses revisions and comments.** Writing the DOCX again keeps 8 insertions, not 9, because the paragraph mark is dropped. Deletions go from 5 to 4 (the same merge as above). Comments are kept only when they have a range, so MarkAuthorsTable loses all 3 and comments-nested loses its point comment.
- **Text differences** on `tdf104239_numbering` (0.9876) and `FloatingPictures` (0.9971) are the L7 differences in LibreOffice's own DOCX export: page breaks and straight quotes. Pandoc is only passing them on. The ODT of `mailmerge` (0.5) loses its merge-field text, which is also L7.

## Known differences in the check

- `KNOWN_DELETION_DIFFERENCES`: MarkAuthorsTable's deletions (5 in the DOCX, 4 in pandoc).
- `KNOWN_POINT_COMMENTS`: MarkAuthorsTable (3) and comments-nested (1).
- `KNOWN_ODT_NO_TRACKING`: MarkAuthorsTable. A file with ODT changes that pandoc reads as none must be listed here; the check fails if pandoc later reads its changes, so the list is kept current.
- `KNOWN_ODT_TEXT`: `libreoffice/mailmerge` at 0.5.
- `KNOWN_ROUNDTRIP`: MarkAuthorsTable's round trip gives 8 insertions and 4 deletions.

Everything else must match: insertions, deletions, comment ranges, point comments, text at 0.98 or more, and the round trip as above.

## Not yet covered

- Point comments in the round trip are lost, and there is no fix yet. The check records the loss; it does not test a correct output.
- Pandoc's ODT writer is not tested. Only pandoc reading ODT is.
- The CI job is new and has not run yet. The first run may show a missing package or a different LibreOffice version from the dev container.
- The round-trip check compares counts, not each revision's author and date.
