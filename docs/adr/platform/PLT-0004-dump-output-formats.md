# PLT-0004: Dump output formats and the importer

**Date:** 2026-12-25
**Status:** Accepted
**Supersedes:** —
**Superseded by:** —

## Context

The dump tool printed JSON only. The plan calls for XML and YAML output, and an importer that reads a dump back, so that a dump can be compared across formats. The output must carry the same fields in each format, so that a difference is in the file and not in the reader.

## Decision

1. The data model (`Report`, `FibInfo`, `DumpEntry`) is the single source of truth. JSON, XML, and YAML are views of it.
2. JSON is the reference form. JSON and XML use the same JSON property names, through `System.Text.Json`.
3. XML is written as a generic tree. Each element has a `type` attribute, so the reader needs no schema. Strings with characters that XML 1.0 cannot carry are base64 encoded with `encoding="base64"`.
4. YAML uses YamlDotNet with camel-case names, and reads into the same model types.
5. The importer (`office-dump import <file>`) picks the format from the extension, and prints JSON.
6. The YAML library is YamlDotNet 18.1.2. Version 16.3.0 has a known high-severity advisory (GHSA-r5w3-c3gf-w53h), and the warnings-as-errors build (PLT-0003) fails on it.
7. Tests check that every corpus file dumps to the same JSON through each format (28 combinations).

## Alternatives Considered

### Option A: XML by reflection, with a schema

- Pros: a published schema for consumers.
- Cons: more code, and the schema has to be kept in step with the model.
- Rejected because: the model is small and changes often. The `type` attribute gives a self-describing form for now. A schema can come later with its own ADR.

### Option B: YAML written by hand

- Pros: no dependency.
- Cons: quoting and escaping rules are easy to get wrong, and the reader would need a parser anyway.
- Rejected because: YamlDotNet already handles the parser and the escaping.

## Consequences

- Adding a field to the model adds it to all three formats, with no further code.
- Any change to the element layout in XML, or to the naming in YAML, changes the output and needs a new ADR that supersedes this one.
- The YAML library is a runtime dependency of the tool. Updates go through the analyzer and vulnerability checks in PLT-0003.
