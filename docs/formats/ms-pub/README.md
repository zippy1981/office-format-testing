# Microsoft Publisher (.pub) format notes

Microsoft publishes no Publisher format specification. The Open Specifications Office file-format index (learn.microsoft.com/en-us/openspecs/office_file_formats/) lists Word, Excel, PowerPoint, and other MS-* documents, and has no MS-PUB entry. A web search also found no MS-PUB document. One third-party article says Microsoft has said it has no plans to document the format. We could not verify that claim, so this note does not rely on it.

So there is no spec to summarise. The notes below come from third-party sources, and each one needs a second source before a test depends on it.

## Reference sources

- **libmspub** (MPL-2.0), the Document Foundation's reader, used by LibreOffice to import Publisher files. Source: [LibreOffice/libmspub](https://github.com/LibreOffice/libmspub), commit `33709dc22b22f81eb6804c304fe322ca80ad43a5` (2026-11-19), checked on 2026-12-25. The project's wiki page at wiki.documentfoundation.org is behind bot protection and could not be read.
- **Apache POI** publisher notes: the POI HPBF component (`poi-scratchpad`, `org.apache.poi.hpbf`) and its file-format page at poi.apache.org/components/hpbf/file-format.html. Not read in this pass.

## Layout as libmspub reads it

- The file is an OLE compound file (MS-CFB). The `.pub` extension is not a separate container.
- `Contents` stream: the first bytes are `E8 AC`, then a version byte, then `00`. Version byte `0x22` means Publisher 2000 and `0x2C` means Publisher 2002. libmspub returns "unknown" for any other value.
- `Quill/QuillSub/CONTENTS` stream: the main content for versions 2000 and 2002. libmspub reads both streams.
- `Escher/EscherStm` stream: drawing data (Office Art), read by libmspub when present.
- Publisher 97 has its own parser in libmspub (`MSPUBParser97`, with `Contents`).

## What the dump does

- The dump recognises a Publisher file by a `Contents` stream and reports `format: "publisher"`, `publisherVersion` (`Publisher2000`, `Publisher2002`, or `Unknown`), and `publisherVersionRaw` (the byte, for example `0x22`), from the magic bytes above. See `docs/formats/ms-doc/fib-versions.md` for the naming convention.
- The content is not parsed. The report carries a note saying so.
- Samples in POI `test-data/publisher` (21 valid files) all report 2000 or 2002. Three fuzzer inputs are damaged and report an error.

## Two-way testing

LibreOffice can import `.pub` files but cannot export them, and we have no other writer. Round-trip tests are therefore not possible. Phase 4 in the plan is one-way only: compare the dump and LibreOffice's import of each file. See `.claude/plans/` for the plan.

## Open items

- Read libmspub's record and block handling (`src/lib/MSPUBParser*.cpp`) and write down the block structure here, with the libmspub commit.
- Read the POI HPBF page and check it against libmspub on the same samples.
- Decide whether the dump should parse page and shape blocks, or stop at detection. Detection only is the current choice.
