# Architecture Decision Records

ADRs capture significant decisions. They explain why, not just what.

## Categories

| Category | Prefix | Directory | Use for |
| --- | --- | --- | --- |
| Operational | `OP` | `operational/` | tooling, CI/CD, dev container, release mechanics |
| Platform | `PLT` | `platform/` | architecture, format handling, test design, data model |
| Format | `FMT` | `formats/` | findings about a specific Office file format or spec |

## Rules

1. Number sequentially within category: `OP-0001-kebab-title.md`.
2. Lifecycle: `Proposed` -> `Accepted` -> `Superseded`.
3. On `main`, ADR status must be `Accepted` or `Superseded`. CI fails a pull request into `main` that has a
   `Proposed` ADR, so accept it before merging.
4. Accepted ADR bodies are immutable. To reverse, create a new ADR and mark the old
   one `Superseded`, with a `Superseded by` line that links the new one. If only part of it changed, it stays
   `Accepted` and gets an `**Amended by:** [NEW-ID](...)` line. Nothing else in it may change.
5. Every ADR has `**Date:** YYYY-MM-DD`.
6. Update this index in the same change as ADR additions/status changes.
7. The [adr-governance](https://github.com/kothar-hq/adr-governance) action enforces these rules in CI.

## Index

| Category | ID | Title | Status | Date |
| --- | --- | --- | --- | --- |
| Operational | [OP-0001](operational/OP-0001-record-architecture-decisions.md) | Record architecture decisions | Accepted | 2026-12-25 |
| Operational | [OP-0002](operational/OP-0002-the-shared-adr-governance-action-checks-adrs.md) | The shared adr-governance action checks the ADRs | Accepted | 2027-01-01 |
| Platform | [PLT-0001](platform/PLT-0001-conformance-testing-approach.md) | Conformance testing approach | Accepted | 2026-12-25 |
| Platform | [PLT-0002](platform/PLT-0002-dotnet-10-and-dotnet-tool-packaging.md) | .NET 10 and .NET tool packaging for OfficeDump | Accepted | 2026-12-25 |
| Platform | [PLT-0003](platform/PLT-0003-warnings-as-errors-and-analyzers.md) | Warnings as errors and code analyzers for tools/ | Accepted | 2026-12-25 |
| Platform | [PLT-0004](platform/PLT-0004-dump-output-formats.md) | Dump output formats and the importer | Accepted | 2026-12-25 |
| Platform | [PLT-0005](platform/PLT-0005-stdio-mcp-server-without-sdk.md) | STDIO MCP server without an SDK | Accepted | 2026-12-25 |
| Platform | [PLT-0006](platform/PLT-0006-json-schema-from-the-model.md) | JSON Schema generated from the dump model | Superseded | 2026-12-25 |
| Platform | [PLT-0007](platform/PLT-0007-annotated-body-mode.md) | Annotated body mode for revisions and comments | Accepted | 2026-12-25 |
| Platform | [PLT-0009](platform/PLT-0009-word-6-95-text-only.md) | Read Word 6.0 and Word 95 files for their FIB and text only | Accepted | 2026-12-26 |
| Platform | [PLT-0010](platform/PLT-0010-matrix-config-and-overrides.md) | Matrix tolerances in a checked-in config, with local and environment overrides | Accepted | 2026-12-28 |
| Platform | [PLT-0011](platform/PLT-0011-headers-only-omits-content-keys.md) | Headers-only dumps omit the body-level keys | Accepted | 2026-12-28 |
| Operational | [OP-9999](operational/OP-9999-throwaway-proof.md) | Throwaway proof | Proposed | 2027-01-01 |
