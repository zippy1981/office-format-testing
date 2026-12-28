# FIB version names (issue #22)

The dump names the Word version that a FIB declares. The raw value is in the dump next to the name, so a value with no name is still shown. Code: `tools/OfficeDump/WordFibVersion.cs` and `tools/OfficeDump/FibVersions.cs`.

The effective version follows MS-DOC 2.5.14: `FibRgCswNew.nFibNew` when `cswNew` is non-zero, otherwise `FibBase.nFib`. The dump records it as `fib.version`, with the raw value in `fib.nFibNew` or `fib.nFib`.

| Raw value | Name | Source | Notes |
| --- | --- | --- | --- |
| 0x00C1 | `Word97` | 2.5.2 (`FibBase.nFib` SHOULD be 0x00C1); Dop97 (2.7.4) | Real Word 97 output in `corpus/files/ms-office-created/Office 97 On Reactos.doc` has this value. |
| 0x00D9 | `Word2000` | 2.7.1 row for Dop2000; 2.7.5 | |
| 0x0101 | `Word2002` | 2.7.1 row for Dop2002; 2.7.6 | LibreOffice's "MS Word 97" export writes 0x0101 as `nFib` with `cswNew` 0 (F1 in `findings.md`). See the note below. |
| 0x010C | `Word2003` | 2.7.1 row for Dop2003; 2.7.7 | |
| 0x0112 | `Word2007OrLater` | 2.7.1 row for Dop2007, Dop2010 and Dop2013; 2.7.8 to 2.7.10 | The three are told apart by `lcbDop` (674, 690, 694). The dump does not check `lcbDop` yet. |
| any other | `Unknown` | none | The raw value is kept. |

## Notes the dump adds

- When `cswNew` is 0 and `nFib` is 0x00D9 or higher, 2.7.1 has no Dop row for that combination. The name then comes from the value alone, and the dump says so in `notes`. LibreOffice's export is an example.
- `version` is set only from the FIB. A file that is encrypted and has no readable FIB fields gets no name.

## Other fields read with these

- `fWord97Saved` and `fWord2000Saved`: bits 4 and 5 of the second flag byte at offset 0x13 of FibBase. The offset is from LibreOffice's reader (`sw/source/filter/ww8/ww8scan.cxx`, the `aVer8Bits1` read); it is not in the 2.5 summary in `sections/2.5-fib.md`, so it is recorded as read from LibreOffice.
- `nFibBack` at offset 0x0C of FibBase. Same source.
- `csw` and `cslw`: the counts of FibRgW97 and FibRgLw97 (2.5.3, 2.5.4).
- `nFibAt0x5BC`: the 16-bit value at 0x5BC of the WordDocument stream. LibreOffice reads it as an "actual nFib" for Word 2003 (the #i56856# comment). It is not in the 2.5 summary, so the dump records it for comparison only.

## Not done in this change

- Names for `.xls` (BIFF8) and `.ppt` (CurrentUserAtom) versions. The issue leaves this open, so it is a later change.
