# Pandoc matrix (Phase 3)

**Date:** 2026-12-26
**Tool:** `scripts/pandoc_matrix.py` (`--nightly` runs pandoc's nightly build, installed by `scripts/install-pandoc-nightly.sh`; see `README.md`). **The reference environment is CI** (`.github/workflows/pandoc-matrix.yml`: pandoc 3.7.0.2 and LibreOffice 26.2.7.3 from the Ubuntu packages, and antiword 0.37). The pins are the values from CI. The dev container is Ubuntu 26.04 and has the same versions, so the matrix passes there too (72 files, 0 unexpected differences). Before the switch to Ubuntu 26.04, the container had pandoc 3.1.3 and LibreOffice 24.2.7.2, and gave different values for 12 files.
**Output:** `artifacts/pandoc/` (gitignored): `matrix.tsv`, and per file the LibreOffice DOCX, ODT and text, pandoc's span counts, and the round-trip DOCX.
**Check:** the script exits with 1 on any difference that is not in its known-difference tables in `scripts/matrix-config.toml`. The CI job runs it, so a new difference fails CI.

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

### Antiword path

1. Antiword 0.37 (`antiword -m UTF-8.txt`) reads each `.doc` directly, with no LibreOffice step. Its output is compared with LibreOffice's text, and with pandoc's plain text, as in step 4 of the DOCX path. Antiword's `[pic]` picture markers are removed first, since LibreOffice's text has none.
2. A file antiword refuses is recorded with its error and listed in `[antiword_errors]` with the reason. An exit of 0 with no text is a result, not an error.

Antiword is a third baseline (GPL-2.0). It reads Word 97 and later well, and it does not read Word 6.0/95 files (its own message says the text stream is too small).

### .doc path (pandoc's own reader)

1. Pandoc reads the `.doc` directly (`-f doc`, with `--track-changes=all`) and writes DOCX. The spans it reads and the revision marks and comment ranges in its DOCX are counted. Its plain text is compared with LibreOffice's text. This stage runs only when the pandoc binary has a `doc` reader (`pandoc --list-input-formats`). The pandoc 3.1.3 in the dev container has none, so the stage is recorded as skipped there.

## Corpus: pandoc's own test files

Pandoc's test suite has 12 `.doc` files in `test/doc/`, read by `test/Tests/Readers/Doc.hs`. Eleven are compound files and are in `corpus/files/pandoc/`, with their source and licence in `corpus/MANIFEST.md`. `word1.doc` is a Word for Windows 1.x file and is not added (see the manifest). Pandoc's `.native` files are its own outputs; they are not used as an oracle here.

The corpus now has 76 `.doc` files: LibreOffice's (9), POI's (5), pandoc's (11), Apache Tika's (43), AbiWord's (7) and antiword's (1). The matrix runs on all 76. LibreOffice converts 72 of them; the other four are three encrypted files and one damaged file (`libreoffice/redline-1.doc`). The 72 pass, with the known differences recorded below.

The Tika, AbiWord and antiword files were chosen for their range of Word features and for their test documents' sources. The manifest has the sources, licenses and the excluded candidates.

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

## Findings from the pandoc corpus files

- **pandoc's ODT reader drops table header rows.** `tables.doc` has three header rows, stored as `table:table-header-rows` in LibreOffice's ODT. Pandoc 3.1.3 reads none of their text (the DOCX reader keeps them). Checked by reading `content.xml` and by `pandoc -f odt -t native`, which finds no "Left", "Name" or "H1".
- **pandoc's ODT reader drops tracked deletion text.** On `changes.doc`, with `--track-changes=all`, the deleted text "deleted text" is absent from pandoc's ODT output. The DOCX reader keeps it as a deletion span. This is the content loss, on top of the lack of marks noted above.
- **LibreOffice's text export omits footnote and endnote bodies** (`notes.doc`). The low similarity is the reference, not pandoc.
- **Representation differences** (`all.doc`, `symbols.doc`): strikethrough is `~~` in pandoc, sub- and superscript are Unicode, footnote markers are `[n]`, bullets are `-`. Symbol-font text becomes Greek letters in pandoc and stays as font codes (`abgd`) in LibreOffice's text.
- **Outline numbering** (`word95-lists.doc`, a Word 6.0/95 file): LibreOffice prints a sub-list as 4.1 to 4.5, pandoc as 1 to 3 under item 2. Which is correct is not decided.
- The dump does not read the Word 6.0/95 file: `wIdent` 0xA5DC, not the Word 97 0xA5EC. The file is still useful as a case for the dump.

The text checks use pinned values (`[text_similarity]`) for these files: a value that moves fails the check. The pinned values are for pandoc 3.1.3's DOCX and ODT paths. They are not yet set for the `.doc` stage.

## Findings from the pandoc nightly

First run of the `.doc` stage, with `3.15-nightly-2026-12-27` in an Ubuntu 26.04 container (LibreOffice 26.2.7.3, as on CI). The run checked 72 files and reported 44 unexpected differences. They are not pinned yet:

- **`.doc` text against LibreOffice's text, below 0.98 (22 files).** Several values equal the DOCX-route values on CI, for example `images` 0.8613, `symbols` 0.9291, `tables` 0.9266 and `textbox` 0.7674. So the `.doc` reader and the DOCX route read the same text.
- **ODT values that differ from their pins (8 files).** The ODT path also runs through pandoc, so the newer pandoc changes them, for example `mailmerge` (1.0 against a pin of 0.5) and `tables` (1.0 against 0.9074).
- **Revisions and comments that the `.doc` reader reads differently from the DOCX reference:**
  - `poi/MarkAuthorsTable`: 8 insertions against 9, 5 deletions against 4, and 3 comment ranges against 0.
  - `tika/testControlCharacters`: 0 deletions against 3.
  - `tika/testWORD_2006ml`: 3 insertions against 4.
  - `tika/testWORD_numbered_list`: 1 comment range against 0.
  - `libreoffice/comments-nested`: 3 comment ranges against 2.
- **ReactOS Word files, added in PR #30 (`corpus/files/ms-office-created/`).** The nightly's `.doc` reader gives the same plain text for `Office 97 On Reactos.doc` and for LibreOffice's export of it: the same 146 characters as the dump. Antiword refuses the export; see L1 in `docs/libreoffice/issues.md`.

The causes are not analysed. Pinning these to a nightly build would tie the matrix to one commit that will change, so the pins are waiting for a decision.

## Known differences in the check

- `[deletions]`: MarkAuthorsTable (5 in the DOCX, 4 in pandoc); testControlCharacters (6, 3) and testWORD_2006ml (15, 12). The last two are not analysed yet.
- `[point_comments]`: MarkAuthorsTable (3), comments-nested (1) and testWORD_numbered_list (1). The last is not analysed yet.
- `[odt] no_tracking`: MarkAuthorsTable and changes, and testControlCharacters, testWORD_2006ml and testWORD_features. A file with ODT changes that pandoc reads as none must be listed here; the check fails if pandoc later reads its changes, so the list is kept current.
- `[roundtrip]`: MarkAuthorsTable's round trip gives 8 insertions and 4 deletions. testControlCharacters and testWORD_2006ml also lose revisions in the round trip; not analysed yet.
- `[antiword_errors]`: the three encrypted files (antiword does not decrypt), `libreoffice/redline-1.doc` (LibreOffice also fails), two files whose stream name is in another case (`worddocument`, `WORDDOCUMENT`), the Word 6.0 file `testWORD6`, and six files antiword reports as having a text stream that is too small (the Word 97 files changes, images, symbols, textbox, test and testWORD_tabular_symbol). The dump reads the Word 97 ones; the antiword cause is not investigated.
- `[text_similarity]`: a pinned value per file and path (`docx`, `odt`, `doc`, `antiword`). The pins written in the last run are at the observed value, with the cause not analysed unless the reason says so. Examples with a known cause: `abiword/long_footnote` (LibreOffice's text omits the footnote body) and `libreoffice/mailmerge` (L7). `tika/testWORD_phonetic` is 0.0 on every path: the DOCX and ODT text from pandoc share no characters with LibreOffice's Japanese text, and this is not analysed.

Everything else must match: insertions, deletions, comment ranges, point comments, text similarity (pinned, or at 0.98 or more), and the round trip as above.

### Configuration

The tolerances and errors above are in `scripts/matrix-config.toml`, which is checked in. Settings are merged in this order, and a later value replaces an earlier one with the same key:

1. `scripts/matrix-config.toml` (checked in).
2. `scripts/matrix-config.local.toml` (gitignored), or the file named by `PANDOC_MATRIX_LOCAL_CONFIG`.
3. `PANDOC_MATRIX_CONFIG_TOML`, a TOML fragment in the environment.

Some settings can be set directly, and these win over every file: `PANDOC_BIN`, `ANTIWORD_BIN`, `PANDOC_MATRIX_TEXT_THRESHOLD` and `PANDOC_MATRIX_TIMEOUT`. The run prints which files it read.

Whether pandoc has a `.doc` reader is asked once per pandoc binary and kept in `artifacts/pandoc-cache.json`. The cache is keyed by the binary's path, size and modification time. Delete the file to ask again.

Console output: `ok` is green, `FAIL` is red, a skipped file and its reason are yellow, and file names are in square brackets. Colour is off when output is not a terminal, or when `NO_COLOR` is set.

## Not yet covered

- **The `.doc` stage has run against pandoc's reader only once, by hand.** The pandoc distribution packages (3.7.0.2 on CI and in the dev container) have no `doc` reader. The first nightly with it is `3.15-nightly-2026-12-27` (jgm/pandoc run 52077860604, commit `07c12f1`). A full matrix run with it, in an Ubuntu 26.04 container, reports 44 unexpected differences across the 72 files, and none of the `.doc` numbers is pinned yet. The run's findings are in "Findings from the pandoc nightly". Run the matrix with `--nightly` (see `README.md`); `.github/workflows/pandoc-matrix-nightly.yml` runs it every day.
- The stage was exercised with a test shim (`artifacts/pandoc-shim/pandoc`, not committed). The shim converts each `.doc` through LibreOffice and runs the real pandoc on the DOCX. It shows that the stage's commands, fields and checks work. Its numbers are LibreOffice's, not pandoc's, so they are not evidence about pandoc's reader. The shim run gives four unexpected `.doc` text differences: the same four as the DOCX path (`all`, `notes`, `symbols`, `word95-lists`).

- The antiword pins at the observed values were not analysed one by one. A change in any of them fails the check, so a change is seen; the cause of the observed value is not known for most of them.
- Point comments in the round trip are lost, and there is no fix yet. The check records the loss; it does not test a correct output.
- Pandoc's ODT writer is not tested. Only pandoc reading ODT is.
- The CI job (`.github/workflows/pandoc-matrix.yml`) passed on PR #24. It runs the matrix without `PANDOC_BIN`, so the `.doc` stage is skipped there until the job uses a pandoc with a `doc` reader.
- The round-trip check compares counts, not each revision's author and date.
