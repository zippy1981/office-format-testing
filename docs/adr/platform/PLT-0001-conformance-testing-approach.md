# PLT-0001: Conformance testing approach

**Date:** 2026-12-25
**Status:** Accepted
**Supersedes:** —
**Superseded by:** —

## Context

The project must check whether documents converted between MCDF (OLE compound file), OOXML, and ODF keep their content and structure. LibreOffice is the baseline converter, but its output cannot be trusted without checking. Pandoc covers a subset of the same conversions and offers a second opinion.

## Decision

1. OpenMcdf is the introspection library. A dump tool reads Office 2003 streams and storages and writes XML, JSON, and YAML. An importer reads those dumps back.
2. Visual diffs compare two dumps at the metadata level.
3. LibreOffice headless is the baseline converter. Every conversion is verified: the output is dumped and compared with the dump of the original, not accepted on its face.
4. Pandoc tests cover the subset of formats it converts between, and compare with LibreOffice where both apply.
5. Format facts come from the Microsoft Open Specifications (starting with MS-DOC). Where a spec is ambiguous, the gap is recorded as an ADR or issue, and tests target it.
6. The decisions in this plan may be revised at the stage where the evidence appears, by a new ADR that supersedes this one.

## Alternatives Considered

### Option A: Trust LibreOffice output

- Pros: no verification work.
- Cons: LibreOffice bugs go unnoticed, so the tests prove nothing.
- Rejected because: verifying correctness is the purpose of the project.

### Option B: Compare only rendered output (PDF or images)

- Pros: matches what a person sees.
- Cons: hides structural changes that render the same.
- Rejected because: metadata-level comparison catches more.

## Consequences

- The dump format becomes a contract that the importer and diff tools depend on.
- Test corpus licensing must be checked before any sample is committed.
- Some results will depend on LibreOffice's version, so the version is recorded with each run.
