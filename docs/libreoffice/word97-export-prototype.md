# Word 97 FIB export: prototype patch for LibreOffice (L1)

Status: a working prototype, tested against the Word 97 sample in the corpus and against Word 97 and Word 2003 under Wine. It is not an upstream patch. It is switched on by an environment variable, and the export it changes is not the default. See "What is not done" below.

The patch is `docs/libreoffice/patches/word97-prototype.patch`. It is a diff against LibreOffice commit `d3fedb24534a` ("tdf#108621 - Include grid controls in tab navigation by default") and touches two files under `sw/source/filter/ww8/`.

## The problem (L1)

The "MS Word 97" export in LibreOffice writes a file whose header says Word 2002, with the Word 2000+ table layout. Word 97 output has a different header. The two are compared in `docs/libreoffice/issues.md` and `docs/formats/ms-doc/findings.md` (F1).

| Field | Word 97 sample (`corpus/files/ms-office-created/Office 97 On Reactos.doc`) | Unpatched LibreOffice export | Prototype export |
| --- | --- | --- | --- |
| `nFib` (FibBase, 2.5.2) | 0x00C1 | 0x0101 | 0x00C1 |
| `cbRgFcLcb` (2.5.4) | 93 | 136 | 93 |
| `cswNew` (2.5.14) | 0 | 0 | 0 |
| `fWord97Saved` / `fWord2000Saved` | true / false | true / true | true / false |
| `fComplex` | true | false | false |
| `fcMin` (start of text) | 0x400 | 0x800 | 0x400 |
| `WordDocument` stream size | 4096 | 3645 | 4096 |
| `version` (dump, 2.5.14) | Word97 | Word2002 | Word97 |
| antiword | reads the text | "text stream of this file is too small to handle" | reads the text (see "Results") |
| Word 97 (Wine) opens, text | yes, 6 paragraphs, 146 characters | yes, same text | yes, same text |
| Word 2003 (Wine) opens, text | yes, 6 paragraphs, 146 characters | yes, same counts | yes, same text as Word 97 |

Two of these rows matter most: the header version (Word 2002 instead of Word 97) and the antiword refusal. The antiword refusal is not caused by the version. It is caused by the size of the `WordDocument` stream (see change 5).

`fComplex` is still not set by the prototype. The sample has it set. Word opens the prototype file without it, so the flag is not needed for this sample, but it is a difference from Word's output.

## What the patch changes

The patch has five changes. They are all active only when the prototype switch is on (change 0). Each change is needed for the header to match Word 97 and for the file to be readable by antiword. Each one is described with the spec section and the code it touches.

### 0. The switch

`sw/source/filter/ww8/wrtww8.cxx`, `PrototypeWord97()`. It returns true when the environment variable `LO_WW8_WORD97` is `1`. `WW8Export::ExportDocument_Impl()` passes the result to the FIB constructor. It is a prototype switch only: upstream needs a filter option or a separate filter (see "What is not done").

With the variable unset, the FIB is built as before. The headers of the default export are identical before and after the patch (checked with `office-dump --headers-only`, see "Verification").

### 1. The header: nFib, cbRgFcLcb, flags, and the text start

`sw/source/filter/ww8/ww8scan.cxx`, `WW8Fib::WW8Fib(sal_uInt8 nVer, bool bDot, bool bWord97)`.

When `bWord97` is set, the constructor makes these changes to the values it already sets for version 8:

- `m_nFib = 0x00C1`. This is the Word 97 version number (2.5.2 notes that 0x00C1 is Word 97).
- `m_cfclcb = 93`. A Word 97 FIB has 93 FC/LCB pairs (FibRgFcLcb97), not 136 (2.5.4).
- `m_fWord2000Saved = false`. Only `fWord97Saved` is set, as in Word 97 output.
- `m_fcMin = 0x400`. Word 97 puts the text after a 1024-byte FIB. The sample files have `fcMin` 0x400.

The other header values (`csw` 14, `clw` 22, `nFibBack` 0xBF, `wIdent` 0xA5EC) already match Word 97 in the unpatched code.

`m_cQuickSaves` is computed after this block from `m_nFib`. With 0x00C1 it is 0, which is what Word 97 writes (the sample has `cQuickSaves` 1, which the dump does not use).

### 2. The table: zero the pairs after the 93rd

`sw/source/filter/ww8/ww8scan.cxx`, `WW8Fib::Write()`.

The writer writes all 136 FC/LCB pairs, because it always uses the Word 2000+ table. A Word 97 reader reads 93 pairs (cbRgFcLcb = 93), and then reads `cswNew` at the offset just after the 93rd pair (2.5.14). That offset is `154 + 93 * 8 = 898`. In the unpatched output, that offset holds the first pair past the 93rd, so `cswNew` reads as a non-zero value and the dump reports the version from the wrong field.

The patch records the start of the pair array (`pPairsStart`) and, when `nFib` is 0x00C1, zeroes everything from pair 93 to the end of the FIB buffer. `cswNew` then reads as 0.

The pairs after 93 are not written as data for Word 97. Zeroing them does not change any pointer the Word 97 reader follows, because the reader stops at 93.

### 3. The FIB buffer: keep it at 0x800 while writing only fcMin bytes

`sw/source/filter/ww8/ww8scan.cxx`, `WW8Fib::Write()`.

The buffer used to hold the FIB is sized from `fcMin` minus the 0x44-byte header. With `fcMin` 0x400, that would be too small for the table writes, which run to byte 1242 of the FIB (136 pairs). The patch allocates `max(fcMin, 0x800) - 0x44` bytes, and writes only `fcMin - 0x44` bytes to the stream. The memory the table writes use is then always in bounds.

### 4. The Dop: 500 bytes in Word 97 mode

`sw/source/filter/ww8/ww8scan.cxx`, `WW8Dop::Write()`.

The writer always wrote the Word 2000+ Dop (610 bytes). The unpatched code chose 84 bytes only when the FIB version was not 8, which never happens. The patch writes 610 bytes when `nFib` is 0x00D9 or more, and 500 bytes when `nFib` is 0x00C1.

The Word 97 Dop is 500 bytes. This comes from the files, not from the spec summary: the reference sample has `lcbDop` 500 (FC/LCB pair 31), and so do the four Word 97 test documents. The repo's section summary for 2.7 (`docs/formats/ms-doc/sections/2.7-document-properties.md`) names Dop97 but does not give its size. An earlier version of this patch wrote 84 bytes, which is the Dop95 size. It gave a `lcbDop` that Word 97 output does not have. The comparison of `lcbDop` with the sample found the error.

The writer writes `nLen` bytes, so the Dop record and `lcbDop` in the FIB agree. The first 500 bytes use the same field code as before, so this assumes the Word 97 Dop is a prefix of the Word 2000 layout. That has not been checked field by field against a Word 97 Dop.

### 5. The WordDocument stream: pad to 4096 bytes

`sw/source/filter/ww8/wrtww8.cxx`, `WW8Export::ExportDocument_Impl()`, just before the writer objects are released.

Word 97 pads the `WordDocument` stream to 4096 bytes. The reference sample is exactly 4096 bytes, and so is the Word 97 output from the test image.

antiword refuses a `WordDocument` stream smaller than 4096 bytes. The check is in `wordole.c` (line 751 of grobian/antiword at the commit used for this work):

```c
if (PPS_info.tWordDocument.ulSize < MIN_SIZE_FOR_BBD_USE) {
    werr(0, "I'm afraid the text stream of this file is too small to handle.");
```

and `MIN_SIZE_FOR_BBD_USE` is `0x1000` (4096) in `wordconst.h`. The unpatched export is 3645 bytes, so antiword refuses it with exactly this message. The version field is not what antiword checks.

The padding is zeros after the last byte of the export, so it does not change any text or pointer. The OLE layer stores the stream in regular sectors once it is 4096 bytes or more.

## How the changes relate to the spec

| Change | Spec or source | Checked by |
| --- | --- | --- |
| 1, nFib 0x00C1 | MS-DOC 2.5.2 | the dump (`version` Word97) |
| 1, cbRgFcLcb 93 | MS-DOC 2.5.4 | the dump (`cbRgFcLcb` 93) |
| 1, fcMin 0x400 | sample files; `fcMin` is the first byte of the text | `artifacts/fib-offsets.py` |
| 2, cswNew 0 | MS-DOC 2.5.14 | the dump (no note, `cswNew` 0) |
| 4, Dop 500 bytes | MS-DOC 2.7.1 (Dop97) | `lcbDop` 500 in the reference and the Word 97 test documents (FC/LCB pair 31) |
| 5, 4096-byte stream | antiword `wordole.c` 751, `wordconst.h` | antiword on the output |

## Verification

All of these were run in the dev container, with the LibreOffice build in `artifacts/lo-build` (`LibreOfficeDev 27.8.0.0.alpha0`, base `d3fedb24534a`, prototype on top).

1. **Build.** `make -j8` completes with exit 0 and no compiler errors. The incremental build after the last change also completes.
2. **Header.** `office-dump --headers-only` on the prototype export: `nFib` 0x00C1, `cbRgFcLcb` 93, `cswNew` 0, `version` Word97, no notes. The `csw`, `cslw`, `nFibBack` and saved flags match the reference (except `fComplex`, see above).
3. **antiword.** The prototype output reads. Its text is the same as the reference file's, except for two differences in layout (see "Known differences").
4. **Word 97 and Word 2003 under Wine.** A VBScript run in the `office97` and `office2003` containers opens each file read-only and records the paragraphs, the characters and the text. For the reference, the unpatched export and the prototype export, the text is identical in both images (paragraphs 6, characters 146). The text MD5 is the same for all three files in Word 97.
5. **Round trip of the Word 97 test documents.** `gen-word-tests.vbs` produced four documents (plain, table, styled, tracked). Each was exported through the prototype. antiword's text of each output is the same as its input's text, for all four. The reference sample is not the same: its output has the number 1 and a space in front of two headings (see "Known differences").
6. **Default export unchanged.** With `LO_WW8_WORD97` unset, the header of the export of the reference file is identical to the header from the build before the patch.

Commands (from the repo root, in the dev container, after the build):

```sh
# export the reference file with the prototype on and off
LO_WW8_WORD97=1 soffice --headless --convert-to "doc:MS Word 97" --outdir proto in.doc
soffice --headless --convert-to "doc:MS Word 97" --outdir normal in.doc

# FIB header
dotnet run --project tools/OfficeDump -- --headers-only proto/in.doc

# antiword
antiword proto/in.doc

# Word 97 and Word 2003 under Wine (any file under the mounted work folder)
podman run --rm -v ./out:/out:Z -v ./work:/work:Z office97  check-open.vbs 'Z:\work\in.doc'
podman run --rm -v ./out:/out:Z -v ./work:/work:Z office2003 check-open.vbs 'Z:\work\in.doc'
```

The helper scripts used for these checks (`run-proto.sh`, `roundtrip-proto.sh`, `check-open.vbs`, `fib-offsets.py`, `clx.py`) are in `artifacts/` and are not committed. Their outputs are in `artifacts/l1-test/` and `artifacts/word-check/`.

## Known differences

- **Heading numbers.** antiword's output for the prototype has the number 1 and a space in front of "Heading 2" and "Heading 3", and the reference does not. Word and LibreOffice read the headings without it. The number comes from the heading styles' outline numbering as the export writes it. The patch does not change the styles. I have not confirmed whether the unpatched export writes the same numbering, because antiword cannot read the unpatched file.
- **Blank lines.** antiword shows one extra blank line in two places in the prototype output. The text is the same. The cause is not analysed.
- **fComplex.** The reference sets it (the file has a complex piece table). The prototype does not. Word 97 and Word 2003 open the prototype output anyway.
- **Formatting.** The text comparisons check text only. Character and paragraph formatting, and the Word 2000 sprms the body still uses, are not checked against Word 97. A Word 97 reader may ignore or reject some of those.

## What is not done

- **Upstream form.** The switch is an environment variable, which is only for the prototype. Upstream would need an export option or a separate filter ("MS Word 97" currently writes the Word 2002 layout). That is a design decision for LibreOffice.
- **Other fields.** The patch does not write the Word 97 layout for every structure. Only the FIB, the table count, the Dop length and the stream size are changed. Fields that exist only in Word 2000+ (for example, the factoid table in the FC/LCB pairs) are still written, or zeroed, in the same way as before.
- **Larger documents.** The tests use a small document (the reference sample) and the four generated test documents. Tables, fields, footnotes, comments and revisions are only covered by the generated `tracked` and `table` documents, and only through antiword's text.
- **Word 97 itself on the output.** Word 97 opened the output and read the same text, but it was not checked for warnings, repairs or formatting differences.

## Next steps

1. Decide the upstream form (filter option or separate filter), and whether the `fComplex` difference matters.
2. Find the cause of the heading numbering, and check the unpatched export for it.
3. Run the round trip on the full set of corpus `.doc` files, not only the five here.
4. Attach the patch and the Word 97 sample to a LibreOffice bug (see `docs/libreoffice/issues.md`), after confirming the attachments.
