# MS-DOC findings from the first tool runs

Findings from running `tools/OfficeDump` on files this project made. Each one is a question to test, not a confirmed defect.

## F1: LibreOffice's "MS Word 97" export writes nFib 0x0101

- File: a two-line text document converted with `soffice --headless --convert-to doc:"MS Word 97"` (LibreOffice 24.2.7.2).
- `FibBase.nFib` = `0x0101`. `FibBase.cswNew` = 0, so 2.5.14 says the version is `FibBase.nFib`, which is `0x0101`.
- The spec's Dop table (2.7.1) maps `0x0101` to the Word 2002 Dop structure, and FibRgFcLcb2002 (2.5.8) is the matching variant.
- The spec's note on `FibBase.nFib` (2.5.2) gives `0x00C1` as the expected value. The file does not use it.
- Open question for Phase 2: is this LibreOffice's Word 97 filter writing Word 2002 structure on purpose, and do Word 2003 and pandoc read the file the same way? The conversion matrix should test it. Do not change the tool to hide it.
- Evidence: `artifacts/samples/hello.doc`, tool output `fib.nFib`, `fib.cbRgFcLcb` = 136, `fib.cswNew` = 0.

### F1 follow-up: real Microsoft Word 97 output (Dec 2026)

- Real file: `corpus/files/ms-office-created/Office 97 On Reactos.doc`, made by Microsoft Word 8.0 (Word 97) on ReactOS. Its metadata names "Microsoft Word 8.0". Header: `nFib` 0x00C1, `cbRgFcLcb` 93, `fComplex` set, `fWhichTblStm` 0, `csw` 14.
- LibreOffice's "MS Word 97" export of the same text (`soffice --convert-to "doc:MS Word 97"`, 26.2.7.3): `nFib` 0x0101, `cbRgFcLcb` 136, `fComplex` clear, `fWhichTblStm` 1, `csw` 14. Its metadata has no creating application.
- Corpus survey (all 76 `.doc` files, header fields only): every file that names a Microsoft creator (Word 8.0, 9.0, 10.0, or Microsoft Office Word) has `nFib` 0x00C1, and their `cbRgFcLcb` values vary (93, 108, 136, 164, 173, 183 most often; a few larger values I did not decode, so the survey's `cbRgFcLcb` is not used as evidence). 17 files have `nFib` 0x0101 with `cbRgFcLcb` 136 and no creator: 10 from pandoc's tests, 6 from Tika's, and `poi/MarkAuthorsTable.doc`. Their producer is not known from the file, so they are not attributed to LibreOffice.
- Readers, on the real file and the export: the dump gives the same 146 characters for both. antiword reads the real file (30 words) and refuses the export ("the text stream of this file is too small to handle"). So antiword is sensitive to this header, and the export is the one that fails.
- Not tested: whether Word 2003 opens the export. Microsoft Office is not available here, so that needs the user's machine.

### Source trace (LibreOffice core, master at d3fedb24, Dec 2026)

Where it is set: `sw/source/filter/ww8/ww8scan.cxx`, constructor `WW8Fib::WW8Fib(sal_uInt8 nVer, bool bDot)`, branch `nVer == 8`. The writer always calls it with 8 (`sw/source/filter/ww8/wrtww8.cxx`, `m_pFib.reset(new WW8Fib(8, m_bDot))`). The same branch sets `csw` = 0x0E, `cfclcb` = 0x88 (136, which matches the sample), `m_fWord97Saved` and `m_fWord2000Saved` = true, and `m_nFibBack` = 0xBF.

When the value changed (commit history from the LibreOffice git repo, which goes back to the 2000 OOo import):

- 2000-09-18, initial import: `nFib = nFibBack = 0xc1` for version 8. This is the Word 97 value from the spec's 2.5.2 note.
- 2002-11-26, `395d569fe87b` (Caolán McNamara, #105285#, a compatibility-options fix): changed to `nFib = 0xc2`, `nFibBack = 0xbf`. The commit message is about compatibility options; it does not explain the nFib change.
- 2008-11-19, `f4e5153daa78` (Jens-Heiner Rechtien, "integrate CWS hb11"): changed to `nFib = 0x0101`. The integration commit has no message about it. The line was in a child workspace from the hbrinkm series that carries issue #i56856#. That link is probable, not proven, because the child-workspace history is not in the clone.
- 2016-10-03, `2e143e77d05c` (Miklos Vajna, "sw: prefix members of WW8Fib"): rename to `m_nFib`.

The #i56856# comment in `ww8scan.hxx` explains the design: "The actual nFib, moved here because some readers assumed they couldn't read any format with nFib > some constant", stored at offset 0x5BC (`m_nFib_actual`). The reader reads it (`ww8scan.cxx`, "Actual nFib introduced in Word 2003"). The writer never writes it, so LibreOffice's .doc files carry 0x0101 with no 0x5BC value.

Version mentions in the WW8 code: `ww8scan.cxx` lists nFib ranges (101 WinWord 6.0, 105 WinWord 95, 106 to 193 WinWord 97, 268 Word 2003). `wrtw8nds.cxx` says "WinWord 2000 doesn't write this", and `ww8atr.cxx` says "Word 2000 and above apparently require both old and new versions".

Export filters (`filter/source/config/fragments/filters/`):

- MS Word 97 (UI "Word 97–2003", `.doc`) and MS Word 97 Vorlage (`.dot`): export and import, `UserData` CWW8, so the WW8 writer above.
- MS Word 2003 XML (flat XML): export and import, `XmlFilterAdaptor`, not the WW8 writer.
- MS Word 2007 XML (`.docx`), 2007 XML Template (`.dotx`), 2007 XML VBA (`.docm`): export and import, OOXML.
- MS Word 95, MS WinWord 6.0, MS WinWord 5, MS Word 95 Vorlage: import only.

So LibreOffice exports one binary Word format, which declares itself as a Word 2000/2002-era file (nFib 0x0101 with the Word 2000 saved flags) while its label says Word 97. It has no separate Word 2000, 2002 or 2003 binary export.

## F2: text count matches the input

- The same file's `FibRgLw97.ccpText` is 38, which equals the 38 characters in the input (two lines with a newline after each).
- Confirms the FibRgLw97 offsets used by the tool (cbMac at 64, ccpText at 76) for this file. Other offsets are not yet checked against a second file.
