# MS-DOC findings from the first tool runs

Findings from running `tools/OfficeDump` on files this project made. Each one is a question to test, not a confirmed defect.

## F1: LibreOffice's "MS Word 97" export writes nFib 0x0101

- File: a two-line text document converted with `soffice --headless --convert-to doc:"MS Word 97"` (LibreOffice 24.2.7.2).
- `FibBase.nFib` = `0x0101`. `FibBase.cswNew` = 0, so 2.5.14 says the version is `FibBase.nFib`, which is `0x0101`.
- The spec's Dop table (2.7.1) maps `0x0101` to the Word 2002 Dop structure, and FibRgFcLcb2002 (2.5.8) is the matching variant.
- The spec's note on `FibBase.nFib` (2.5.2) gives `0x00C1` as the expected value. The file does not use it.
- Open question for Phase 2: is this LibreOffice's Word 97 filter writing Word 2002 structure on purpose, and do Word 2003 and pandoc read the file the same way? The conversion matrix should test it. Do not change the tool to hide it.
- Evidence: `artifacts/samples/hello.doc`, tool output `fib.nFib`, `fib.cbRgFcLcb` = 136, `fib.cswNew` = 0.

## F2: text count matches the input

- The same file's `FibRgLw97.ccpText` is 38, which equals the 38 characters in the input (two lines with a newline after each).
- Confirms the FibRgLw97 offsets used by the tool (cbMac at 64, ccpText at 76) for this file. Other offsets are not yet checked against a second file.
