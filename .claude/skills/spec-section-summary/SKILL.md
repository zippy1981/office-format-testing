---
name: spec-section-summary
description: Turn one section of a Microsoft Open Specifications PDF into a summary file in docs/formats/, with page references and checked field sizes. Use for each section of MS-DOC, MS-XLS, MS-PPT, MS-CFB, or MS-OFFCRYPTO.
---

# Summarize a spec section

The ms-spec-reader agent does the full job. Use this skill for a single section.

## Steps

1. Make sure the text is extracted: `pdftotext -layout <pdf> <txt>` in the scratchpad. Keep the PDF and text out of the repo.
2. Find the section: `grep -n "^<number> <Title>" <txt> | tail -1`. Use `tail -1`, because the table of contents also matches.
3. Read the section, then grep its field names with their sizes. Quote them exactly.
4. Write `docs/formats/<spec>/sections/<number>-<slug>.md` with:
   - the section number, title, and spec page range,
   - what the structure is for,
   - each field with its size and meaning,
   - a "for the dump tool" note on what must be parsed or reported.
5. Add the file to the spec's `README.md` under "Section summaries".
6. Run markdownlint.

## Checks before finishing

- Every size and offset matches the spec text you grepped. Open the text to confirm, do not trust memory.
- No field is described that the spec does not define.
- Anything skipped is listed as "not transcribed yet".

## Lessons

- Sizes appear as `(N bytes)` or `(N bits)`. Bit fields are listed in the bit diagram, least significant bit first, in the order the spec names them.
- Two sections can have the same heading text. Check the page number before reading.
- The first real verification of a summary is running the dump tool on a sample file and comparing the result with the spec.
