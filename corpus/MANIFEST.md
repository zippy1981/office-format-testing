# Corpus manifest

Each file below is a test document for the Word binary format (.doc). For each file this records where it came from, its license, what it is meant to show, which upstream test uses it, and what we observed when we ran the dump tool and a LibreOffice round trip.

## Rules

- Each file's license is the license of its source repository (listed in the Sources table), unless the repository has evidence, such as a README or license file in the same folder, that says otherwise. Record that evidence when it exists.
- Commit a file only when its source and license are recorded here. Downloaded files are untrusted: do not run code from inside them.
- Store each file at `corpus/files/<source>/<name>`, unchanged from the source.
- Record a SHA-256 for each file. Re-check the hash when a file is copied.
- "Observed" lists what we measured. It does not prove the feature is correct. LibreOffice is the baseline converter, not the oracle; each claim below states which tool produced it.

## Sources

| Source | Repository | Commit | License |
| --- | --- | --- | --- |
| LibreOffice | [LibreOffice/core](https://github.com/LibreOffice/core) | `d3fedb24534ac54b7888427ffced29b9bd330eb1` | MPL-2.0 or LGPL (`COPYING.MPL`, `COPYING.LGPL` in that tree) |
| Apache POI | [apache/poi](https://github.com/apache/poi) | `94a5c057ba4044174f991a3650099acf92b3c92d` | Apache-2.0 (`legal/LICENSE` at the pinned commit; no separate terms found for `test-data/`, which has no README or LICENSE) |

## Files

| File | Source path | SHA-256 (first 16) | Showcases | Used by | License | Observed |
| --- | --- | --- | --- | --- | --- | --- |
| `libreoffice/comments-nested.doc` | `sw/qa/extras/ww8export/data/` | `172311dc0f42673c` | Nested comment replies (comment tree in ATRDPost10). | `ww8export.cxx`, `ooxmlexport2.cxx`, `rtfexport.cxx` | MPL-2.0 or LGPL (repo default; no per-file license found) | Dump: `ccpAtn` 30. LibreOffice to DOCX: 2 comment ranges, 3 comment references, 3 `w:comment` elements. |
| `libreoffice/commented-table.doc` | `sw/qa/extras/ww8export/data/` | `33d235c3dcf3f6ac` | A comment anchored inside a table cell. | `ww8export.cxx` | MPL-2.0 or LGPL (repo default; no per-file license found) | Dump: `ccpAtn` 8. LibreOffice to DOCX: 1 comment. |
| `libreoffice/image-comment-at-char.doc` | `sw/qa/extras/ww8export/data/` | `a2ffbc4e799b7c50` | A comment anchored at a character next to an image. | `ww8export3.cxx`, `ooxmlexport13.cxx` | MPL-2.0 or LGPL (repo default; no per-file license found) | Dump: `ccpAtn` 5. LibreOffice to DOCX: 1 comment. |
| `libreoffice/mailmerge.doc` | `sw/qa/extras/ww8export/data/` | `402853b3507bb0b7` | Mail-merge fields (by file name; the fields are not inspected yet). | `ooxmlexport11.cxx`, `ww8export2.cxx` | MPL-2.0 or LGPL (repo default; no per-file license found) | Dump: `ccpHdd` 25, no comments. |
| `libreoffice/shapes-line-ellipse.doc` | `sw/qa/extras/ww8export/data/` | `5185c20776e162e8` | Drawn shapes (line and ellipse) and text boxes. | `ww8export2.cxx` | MPL-2.0 or LGPL (repo default; no per-file license found) | Dump: `ccpTxbx` 11, `ccpHdd` 13, no comments. |
| `libreoffice/tdf104239_numbering.doc` | `sw/qa/extras/ww8export/data/` | `62713fa50eeb1d50` | Outline and chapter numbering. | `ww8export3.cxx` | MPL-2.0 or LGPL (repo default; no per-file license found) | Dump: `ccpText` 4230, `nFibNew` 0x0101. |
| `libreoffice/continuous-sections.doc` | `sw/qa/extras/ww8export/data/` | `4a40cd7f2880a6d9` | Continuous section breaks. | `ww8export.cxx` | MPL-2.0 or LGPL (repo default; no per-file license found) | Dump: `ccpText` 27, no comments. |
| `libreoffice/gutter-left.doc` | `sw/qa/extras/ww8export/data/` | `f8d17c38b9b43c0e` | Page gutter on the left. | `ooxmlexport16.cxx`, `rtfexport4.cxx`, `ww8export3.cxx` | MPL-2.0 or LGPL (repo default; no per-file license found) | Dump: `ccpText` 27, no comments. |
| `libreoffice/redline-1.doc` | `sw/qa/core/data/ww8/fail/` | `f57ccfbddd6399a3` | A damaged file: the compound-file byte-order mark is `FF20`, not `FFFE`. Used as a negative case. | None found by name search. | MPL-2.0 or LGPL (repo default; no per-file license found) | Dump: `not a readable compound file: Unsupported byte order`. The tool reports this as an error and does not crash. LibreOffice does not convert it. |
| `poi/MarkAuthorsTable.doc` | `test-data/document/` | `42491fab86a86a7f` | Tracked changes: insertions and deletions, with an author table. | `TestRevisionMarkAuthorTable.java` (expects 4 authors: `Unknown`, `BSanders`, a single space, `Ryan Lauck`) | Apache-2.0 (repo default; no per-file license found) | Dump: `ccpAtn` 60 and `ccpText` 16027. LibreOffice to DOCX: 9 insertions, 5 deletions, 3 comment references. LibreOffice to ODT: 8 insertions, 4 deletions, 12 changed regions, 3 annotations. The dump reads the author table: `revisionAuthors` is the four POI names, in table order. |
| `poi/FloatingPictures.doc` | `test-data/document/` | `41cc0cd8f2d73902` | Floating (anchored) pictures. | `TestPictures.java` (`testFloatingPictures`) | Apache-2.0 (repo default; no per-file license found) | Dump: `ccpAtn` 21, `ccpHdd` 296. LibreOffice to DOCX: 1 comment. |
| `poi/Picture_Alternative_Text.doc` | `test-data/document/` | `33274ab285274ebd` | Alternative text on pictures. | `TestPictures.java` | Apache-2.0 (repo default; no per-file license found) | Dump: `ccpText` 2, no comments. |
| `poi/PasswordProtected.doc` | `test-data/document/` | `863d2216a6f5bb4c` | Encrypted document; the method (XOR, RC4, or CryptoAPI) is not yet identified. The password is not recorded here. | `poi-integration-exceptions.csv` (expects `EncryptedDocumentException`) | Apache-2.0 (repo default; no per-file license found) | Dump: `fEncrypted` is true. Only the first 68 bytes are read, as MS-DOC 2.2.6 requires. |
| `poi/password_password_cryptoapi.doc` | `test-data/document/` | `f2d0dc59ad7ec235` | Encrypted document, RC4 CryptoAPI. Password is `password`. | `poi-integration-exceptions.csv` | Apache-2.0 (repo default; no per-file license found) | Dump: `fEncrypted` is true. Only the first 68 bytes are read. |
| `poi/comments.xls` | `test-data/spreadsheet/` | `85353e137ed884d4` | A workbook with cell comments. | No Java test opens this name. | Apache-2.0 (repo default; no per-file license found) | Dump: not a Word file (expected error). LibreOffice to XLSX: 1 comments part. |
| `poi/SimpleWithComments.xls` | `test-data/spreadsheet/` | `e3f2cc5b39c78c27` | Cell values 1 to 3 with comments on them. | `TestExcelExtractor.testWithComments` (expects the cell text `1 one`, `2 two`, `3 three` without comments) | Apache-2.0 (repo default; no per-file license found) | Dump: not a Word file (expected error). LibreOffice to XLSX: 1 comments part. |
| `poi/WithComments.ppt` | `test-data/slideshow/` | `7c0bf311e1ca5f8b` | A slide show with a comment. | `TestExtractor.testWithComments` (expects `This is a test comment` once comments are on) | Apache-2.0 (repo default; no per-file license found) | Dump: not a Word file (expected error). LibreOffice to PPTX: comment parts present, and the comment text survives. |

## What is not covered yet

- No file here has a tracked formatting change (property revision), or a deleted paragraph mark. Those need more samples from `sw/qa/extras/ooxmlexport/data/` (DOCX only) or an older `.doc` source.
- The revision sprms are read by the dump tool (`revisions` in the report). On `poi/MarkAuthorsTable.doc` it finds 9 insertions (one is a paragraph mark, with `paragraphMark` true) and 5 deletions, against LibreOffice's 9 `w:ins` and 5 `w:del`.
- The `.xls` and `.ppt` files are only checked as containers and by LibreOffice output. The dump does not parse their streams yet (no MS-XLS or MS-PPT reader; the spec summaries are in `docs/formats/ms-xls/` and `docs/formats/ms-ppt/`).
- LibreOffice sample sets for `sc/qa` and `sd/qa` are not in the corpus yet.

## Candidates not yet committed

Publisher (`.pub`) files from `poi/test-data/publisher/` at POI commit `94a5c057ba4044174f991a3650099acf92b3c92d`: 24 files, about 2.2 MB in total (for example `Sample.pub`, `Sample2000.pub`, `SampleBrochure.pub`, `LinkAt10.pub`). They are not committed. The license is `legal/LICENSE` (Apache-2.0) at the pinned commit, which applies to these files by the repository default (`test-data/` has no separate license). They are still not committed: the source and license are now recorded, but no one has asked to commit them yet.
