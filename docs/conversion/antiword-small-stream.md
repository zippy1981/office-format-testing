# antiword: Word files with a small WordDocument stream

**Status:** a patch for antiword 0.37, not submitted upstream. The patch is `docs/conversion/patches/antiword-0.37-small-word-stream.patch`. The same change, with tests, is on the branch `small-word-stream` of the fork `zippy1981/antiword` (the fork of `grobian/antiword`, based on its `main` at `cef13a6`; commits `8ed68ff` and `fbf523f`, then `014966d`). The tests are `tests/run-tests.sh`.

## The problem

antiword refuses a Word file whose `WordDocument` stream is under 4096 bytes:

    I'm afraid the text stream of this file is too small to handle.

The check is in `wordole.c` (`PPS_info.tWordDocument.ulSize < MIN_SIZE_FOR_BBD_USE`). The refusal is not needed. MS-CFB
stores a stream under 4096 bytes in the Small Block Depot (64-byte blocks), and antiword already reads small streams that way
for the table stream (`ulDepotOffset`, `bReadBuffer`). The readers of the `WordDocument` stream assumed 512-byte blocks.

A LibreOffice "MS Word 97" export of a short document has this problem: its `WordDocument` stream is 3645 bytes (see
`docs/libreoffice/word97-export-prototype.md`). Word pads its own files to 4096 bytes, so Word's output is not affected.

## The fix

- `depot.c`: `vSetWordDocDepot` records the depot and block size of the `WordDocument` stream. The accessors are
  `aulGetWordDocDepot`, `tGetWordDocDepotLen` and `tGetWordDocBlockSize`.
- `wordole.c`: choose the depot from the stream size. Only a file with no Small Block Depot is still refused. Word 6 and 7 files
  with a small stream are still refused, because their readers are not changed.
- `findtext.c`, `finddata.c`: the text and data block lists take the block size as a parameter, and compute offsets with
  `ulDepotOffset`. The Data stream (`Data`) and the Word 6/7 fast-saved readers keep 512-byte blocks.
- `prop8.c`: the four reads of the `WordDocument` stream for section, paragraph and character properties use the recorded depot.
  The 512-byte FKP pages are stream offsets, and they are unchanged.
- `blocklist.c`: the rounding of text blocks uses the recorded block size.

The Big Block Depot path is the same code as before, with the same depot values.

## Testing

Built in the dev container with antiword 0.37 (upstream, and with the Debian 0.37-17 patches applied first). Inputs: every `.doc`
in `corpus/files`, and the files generated for this work (Word 97 output, LibreOffice exports; 134 files in all).

- **No regression.** 102 files that exited 0 before still exit 0 with byte-identical output.
- **Newly read.** 11 files that were refused before now read. Their text, compared with LibreOffice's text with the byte-order mark removed, as a word-sequence similarity:
  - `word97-tiny-stream.doc` (one letter): 1.0
  - `pandoc/changes.doc`: 1.0
  - `tika/test.doc`, `tika/testWORD_tabular_symbol.doc`: 1.0
  - LibreOffice's Word 97 export of the ReactOS sample: 0.97. The difference is antiword's heading numbers ("1 ").
  - `pandoc/images.doc`: 0.93. antiword prints `[pic]` for pictures.
  - `pandoc/symbols.doc`: 0.89. Symbol-font characters are mapped to Greek letters by antiword and to private-use codes by LibreOffice (the same kind of difference that `scripts/matrix-config.toml` records for other files).
  - `pandoc/textbox.doc`: 0.76. antiword prints text-box content that LibreOffice does not return.
- **Formatting (the FKP path).** Three small Word 97 files (bold, italic, a centred paragraph, a 24-point run; a table; a footnote),
  trimmed to `cbMac` 3102 bytes. The DocBook output (`antiword -x db`, which includes the bold and italic emphasis) is identical
  to the untrimmed files, which use the Big Block Depot path.

## Limits

- Word 6 and 7 files with a `WordDocument` stream under 4096 bytes are still refused.
- Readers of the table stream that use 512-byte blocks were not changed (for example in `fonts.c` and `notes.c`). They were not exercised
  on a small table beyond the files listed above.
- The patch is against upstream antiword 0.37 and was built and tested on that version. The grobian fork has the same refusal at the same
  line; the patch was not tested on it.
- `scripts/matrix-config.toml` lists several files antiword 0.37 refuses. Those entries are still correct for the system antiword, which
  is unpatched. If the patched build is adopted, those entries must be removed.

## Applying the patch

    tar -xf antiword_0.37.orig.tar.gz && cd antiword-0.37
    patch -p1 < /path/to/docs/conversion/patches/antiword-0.37-small-word-stream.patch
    make -f Makefile.Linux
