# Pandoc matrix (Phase 3)

**Date:** 2026-12-26
**Tool:** `scripts/pandoc_matrix.py`, in the dev container with pandoc 3.1.3 and LibreOffice 24.2.7.2.
**Output:** `artifacts/pandoc/` (gitignored): `matrix.tsv` and, per file, the LibreOffice DOCX and text and pandoc's span counts.
**Check:** the script exits with 1 when a file differs from its reference in a way not listed as known.

## What is run

For each `.doc` under `corpus/files` that LibreOffice can open:

1. LibreOffice converts it to DOCX (the pandoc input) and to plain text (the reference text).
2. Pandoc reads the DOCX with `--track-changes=all` as JSON. The script counts the spans marked as insertions, paragraph insertions, deletions and comment starts.
3. The reference counts come from the DOCX XML: `w:ins`, `w:del`, and `w:commentRangeStart`.
4. Pandoc writes plain text with `--track-changes=all`, with comment text removed, and the text is compared with LibreOffice's text, character by character, with whitespace, table rules, list markers and image placeholders ignored.

Pandoc and LibreOffice are both baselines. A difference is a finding to record, not a verdict.

## Results

| File | Insertions (DOCX / pandoc) | Deletions (DOCX / pandoc) | Comment ranges (DOCX / pandoc) | Text similarity |
| --- | --- | --- | --- | --- |
| libreoffice/commented-table | 0 / 0 | 0 / 0 | 1 / 1 | 1.0000 |
| libreoffice/comments-nested | 0 / 0 | 0 / 0 | 2 / 2 | 1.0000 |
| libreoffice/continuous-sections | 0 / 0 | 0 / 0 | 0 / 0 | 1.0000 |
| libreoffice/gutter-left | 0 / 0 | 0 / 0 | 0 / 0 | 1.0000 |
| libreoffice/image-comment-at-char | 0 / 0 | 0 / 0 | 1 / 1 | 1.0000 |
| libreoffice/mailmerge | 0 / 0 | 0 / 0 | 0 / 0 | 1.0000 |
| libreoffice/shapes-line-ellipse | 0 / 0 | 0 / 0 | 0 / 0 | 1.0000 |
| libreoffice/tdf104239_numbering | 0 / 0 | 0 / 0 | 0 / 0 | 0.9876 |
| poi/FloatingPictures | 0 / 0 | 0 / 0 | 1 / 1 | 0.9971 |
| poi/MarkAuthorsTable | 9 / 8 + 1 paragraph | 5 / 4 | 0 / 0 | 0.9987 |
| poi/Picture_Alternative_Text | 0 / 0 | 0 / 0 | 0 / 0 | 1.0000 |

Not run: `libreoffice/redline-1` (damaged), and the two encrypted files (no password). LibreOffice cannot convert them.

## Findings

- **Insertions match.** On MarkAuthorsTable, pandoc's 8 insertion spans plus 1 paragraph-insertion span equal the 9 `w:ins`. Pandoc labels the paragraph mark separately, the same way the dump does (see `docs/formats/ms-doc/revisions-and-comments.md`).
- **Deletions differ by one.** The DOCX has 5 `w:del` and pandoc reports 4 spans. Two of the DOCX deletions are the "i" and "le" pair, which LibreOffice had already merged into one run (L6, issue #21). The fifth is a single-space deletion by BSanders, which pandoc does not report as a span. That is inferred by elimination, not confirmed in the JSON.
- **Comment ranges match, but point comments are lost.** Pandoc makes a comment span only from a `commentRangeStart`. On MarkAuthorsTable the DOCX has 3 comments with only a reference, no range. Pandoc reports none, and their text ("Test comment", "What Diagram") does not appear anywhere in pandoc's output. Comments with ranges come through with their range.
- **Comment text.** With `--track-changes=all`, pandoc puts each comment's text inside its `comment-start` span, so the text is in the JSON, not in the document body. The matrix removes it before the text comparison.
- **Text differences.** `tdf104239_numbering` (0.9876) and `FloatingPictures` (0.9971) differ in the same places as in the Word matrix (L7): page breaks and straight quotes. The DOCX here is LibreOffice's export, so these are LibreOffice findings as much as pandoc ones.

## Known differences in the check

`KNOWN_DELETION_DIFFERENCES` lists MarkAuthorsTable's deletions (5 in the DOCX, 4 in pandoc). Any other difference in insertions, comment ranges, deletions or text fails the check, with the text threshold at 0.98.

## Not covered yet

- Comments without a range (point comments). Pandoc drops them, so the check cannot test them yet.
- ODT input. Pandoc reads ODT too, and the ODT path needs its own matrix.
- Pandoc output writing a DOCX or ODT again, to see whether the revisions survive a pandoc round trip.
- A CI job. The check needs LibreOffice and pandoc, which the dev container has but the GitHub workflow does not.
