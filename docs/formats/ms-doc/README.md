# MS-DOC research notes

Source: [MS-DOC: Word (.doc) Binary File Format](https://learn.microsoft.com/en-us/openspecs/office_file_formats/ms-doc/ccd7b486-7881-484c-a137-51170af7cc22)

- Protocol revision read: 12.5 (published 2026-02-17). PDF of 580 pages, read from the official download. Page numbers below are the spec's printed page numbers.
- Scope: Word 97, 2000, 2002, and Office Word 2003 binary files.
- Status: first-pass structure map. Per-section summaries are not written yet (see "Next steps").

## Document map

| Spec section | Printed page | What it covers |
| --- | --- | --- |
| 1 Introduction | 15 | Glossary, references, overview, versioning |
| 2.1 File Structure | 30 | Storages and streams in the file |
| 2.2 Fundamental Concepts | 32 | CP, PLC, STTB, property storage (Sprm), encryption |
| 2.3 Document Parts | 40 | Main, footnote, header, comment, endnote text |
| 2.4 Document Content | 42 | Text, paragraphs, tables, formatting resolution |
| 2.5 The File Information Block | 56 | FIB and its versioned FibRgFcLcb variants |
| 2.6 Single Property Modifiers | 105 | Character, paragraph, table, section, picture properties |
| 2.7 Document Properties | 149 | Dop structures and their versions |
| 2.8 PLCs | 183 | Position lookup tables, one entry per structure |
| 2.9 Basic Types | 203 | Acd, Afd, ASUMY, and other small structures |
| 3 Structure Examples | 499 | Worked examples (use for test fixtures) |
| 4 Security Considerations | 546 | Security notes |
| 5 Appendix A: Product Behavior | 547 | Per-product differences (use for version matrix) |

## File structure (2.1)

- A Word Binary File is an OLE compound file, specified by MS-CFB. The dump tool reads it through OpenMcdf.
- WordDocument stream: must exist, must have the FIB at offset 0.
- 1Table or 0Table stream: exactly one is used. The one chosen is given by `FibBase.fWhichTblStm`. The other must be ignored.
- Data stream: optional, no fixed layout.
- ObjectPool storage: optional, holds embedded OLE objects. Storage names come from `sprmCPicLocation` values.
- Other optional parts: Summary Information, Document Summary Information, Encryption stream, macros, XML signatures, IRM data, Protected Content.

## FIB (2.5) facts the dump tool must handle

- `FibBase.wIdent` must be `0xA5EC`. Anything else is not a Word Binary File.
- `FibBase.nFib` is the format version. It is only the final answer if `FIB.cswNew` is 0. Otherwise the version comes from `FibRgCswNew.nFibNew` (2.5.14). The spec says `FibBase.nFib` SHOULD be `0x00C1` when it is used. The version rule must be implemented, not assumed.
- Reading a FIB uses the sizes stored in the file (`csw`, `cslw`, `cbRgFcLcb`). Unknown trailing bytes are skipped, not rejected (2.5.15). The dump tool must do the same so it can read newer files.
- `FibBase.lKey` means different things depending on `fEncrypted` and `fObfuscated`: an XOR password verifier, or the size of the EncryptionHeader at the start of the Table stream.

## Encryption (2.2.6, 2.3)

- Three schemes: XOR obfuscation (2.2.6.1), RC4 (2.2.6.2), and RC4 CryptoAPI (2.2.6.3).
- The EncryptionHeader structure is defined in MS-OFFCRYPTO, which is a separate spec and is not yet fetched.
- Encrypted corpus files need a known password, or they are skipped and recorded as such.

## Structures the dump tool must parse (first list)

- OLE streams and storages (via OpenMcdf).
- FIB, FibBase, FibRgW97, FibRgLw97, FibRgFcLcb and its version variants.
- PLCs and STTBs, which index text and properties.
- Property storage (Sprm/Prl), for character, paragraph, table, and section formatting.
- Dop and its version variants, for document settings.
- Encryption header, to know which files cannot be read.

## Next steps

1. Write a per-section summary for sections 2.1 to 2.9, with spec links, in this directory. Keep the summaries as docs, not copies of the spec text.
2. Fetch MS-CFB, MS-OFFCRYPTO, and the MS-XLS and MS-PPT specs, and confirm each one before relying on it.
3. Use section 3 (structure examples) as the first test fixtures.
4. Use Appendix A (product behavior) to build the version matrix for Word 97 through Word 2003.
5. Record each spec ambiguity found as an FMT ADR or an open issue.

## Source handling

The spec PDF and its extracted text are kept outside the repository (in the session scratchpad). Only the notes above are committed.
