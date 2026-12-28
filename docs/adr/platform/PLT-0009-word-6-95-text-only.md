# PLT-0009: Read Word 6.0 and Word 95 files for their FIB and text only

**Date:** 2026-12-26
**Status:** Accepted
**Supersedes:** —
**Superseded by:** —

## Context

Word 6.0 and Word 95 files are OLE compound files (MS-CFB). OpenMcdf opens them, and their `WordDocument` stream holds all the content. The dump rejected them, because the FIB check expects the Word 97 signature (`wIdent` 0xA5EC). The corpus has two such files: `tika/testWORD6.doc` and `pandoc/word95-lists.doc`. Microsoft's MS-DOC covers Word 97 and later only, so there is no Microsoft specification for these versions in the repository.

Pandoc's reader handles Word 6.0 and 95 (its commit cff7ff2692). The layout of the FIB and the text run is taken from that reader (GPL-2.0-or-later), and the text was checked against LibreOffice's text export on the corpus files.

## Decision

1. The dump recognises a Word 6.0/95 file by its `wIdent` (0xA5DC) and reads it with `Word6Reader`, not the Word 97 FIB reader.
2. The reader reads the FIB fields it needs (`nFib`, the encryption and complex-file flags, the eight ccp counts), and the main text: the 8-bit run from `fcMin` of length `ccpText`, decoded as Windows-1252.
3. Encrypted files and complex files (with a piece table) are reported as errors, and their text is not read.
4. Revision marks, comments, the field and style structures, list numbering, tables and the other text parts are not read for this format. The report says so in its notes.
5. The source of the layout is Pandoc's reader. The C# code is written here from the layout; the Haskell code is not copied.

## Alternatives Considered

### Option A: Read the full Word 6/95 structure (styles, lists, comments, revisions)

- Pros: the same coverage as Word 97.
- Cons: the structures differ from Word 97 and there is no specification to check them against. Word 6 list numbering in particular is a separate model.
- Rejected for now: a partial reader that is checked against LibreOffice is more useful than an unchecked full one. The text is what the matrix compares.

### Option B: Convert Word 6/95 to Word 97 first

- Pros: reuse the Word 97 reader.
- Cons: needs a converter we do not trust as the reference, and the conversion would hide what the dump reads.
- Rejected because: the dump's job is to read the file, not a converted copy of it.

## Consequences

- `testWORD6.doc` reads to the same 44 characters as LibreOffice's text. `word95-lists.doc` reads to its 147-character body, which matches LibreOffice's text apart from the list numbers LibreOffice prints and the dump does not compute.
- Word 6/95 files now report `format: "word"` with a `fib` that has `wIdent` 0xA5DC and no table-stream fields. Consumers that expect Word 97 fields (`fWhichTblStm`, `revisions`) get empty values for these files.
- The annotated body mode (PLT-0007) gives a single text segment for these files, because there are no revisions or comments.
