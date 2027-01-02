# MS-CFB research notes

Source: [MS-CFB: Compound File Binary File Format](https://learn.microsoft.com/en-us/openspecs/windows_protocols/ms-cfb/)

- Protocol revision read: v20261026 (released 2026-10-26). PDF of 46 pages, read from the official download. Page numbers are the spec's printed page numbers.
- Scope: the container that every `.doc`, `.xls`, and `.ppt` file uses. The dump tool reads it through OpenMcdf. These notes are for checking that library and for any future reader of our own.
- Status: the header, sector types, and directory entry are summarised. The DIFAT, mini FAT, and range-lock details are listed but not checked against code.

## Document map

| Spec section | Printed page | What it covers |
| --- | --- | --- |
| 2.1 Sector numbers and types | 15 | REGSECT, FATSECT, DIFSECT, ENDOFCHAIN, FREESECT |
| 2.2 Compound File Header | 17 | Signature, version, sector shift, FAT and directory locations |
| 2.4 Mini FAT sectors | 21 | Allocation of streams smaller than the cutoff |
| 2.5 DIFAT sectors | 22 | Locations of further FAT sectors |
| 2.6 Directory sectors | 23 | Directory entry layout (2.6.1, page 23) |
| 2.6.2 Root directory entry | 27 | The root storage and the mini stream |
| 2.9 Size limits | 29 | Version 3 and version 4 limits |

## Header (2.2, page 17)

- Signature (8 bytes): `D0 CF 11 E0 A1 B1 1A E1`.
- Header CLSID (16 bytes): all zeroes.
- Minor version (2 bytes): `0x003E` for major versions 3 and 4.
- Major version (2 bytes): `0x0003` (512-byte sectors) or `0x0004` (4096-byte sectors).
- Byte order (2 bytes): `0xFFFE`, little-endian.
- Sector shift (2 bytes): `0x0009` for version 3, `0x000C` for version 4.
- Mini sector shift (2 bytes): `0x0006`, so the mini sector is 64 bytes.
- Mini stream cutoff (4 bytes): `0x00001000` (4096 bytes). Streams smaller than this are kept in the mini stream.
  A reader must read such a stream from the mini stream, with 64-byte blocks, not from the big blocks. antiword 0.37 refused a small `WordDocument` stream for this reason; see `docs/conversion/antiword-small-stream.md`.

## Directory entry (2.6.1, page 23)

- Name (64 bytes, UTF-16) and name length (2 bytes, includes the terminating null).
- Object type (1 byte): `0x00` unknown, `0x01` storage, `0x02` stream, `0x05` root.
- Colour flag (1 byte): `0x00` red, `0x01` black.
- Left sibling, right sibling, and child IDs (4 bytes each).
- CLSID (16 bytes), state bits (4 bytes), creation and modified times (8 bytes each).
- Starting sector location (4 bytes) and stream size (8 bytes).

Names in `.doc` files can start with control characters such as U+0005 (`SummaryInformation`) and U+0003. The dump keeps these as they are.

## Relevance to this project

- Storage and stream names in the dump come from these entries.
- The Word stream names depend on the FIB: `WordDocument`, then `0Table` or `1Table` (see MS-DOC 2.1).
- Encrypted files still have a valid CFB container. Only the streams inside it change (see MS-OFFCRYPTO).

## Open items

- Check the mini FAT and DIFAT rules (2.4, 2.5) against a file with a stream under 4096 bytes. `hello.doc` and the corpus files have such streams. Partly done: a `WordDocument` stream of 3102 bytes is read through the mini FAT by the patched antiword (`docs/conversion/antiword-small-stream.md`). The DIFAT rules are not checked.
- Decide whether the dump reports the sector chains (FAT and mini FAT) as well as the entries. It does not today.
