# PLT-0003: Warnings as errors and code analyzers for tools/

**Date:** 2026-12-25
**Status:** Accepted
**Supersedes:** —
**Superseded by:** —

## Context

`tools/` is a .NET 10 solution that will grow: a dump tool, an importer, and an MCP server. Until now the build had 0 warnings, but nothing stopped a warning from landing. Style and API rules were left to the author. The owner asked for warnings to fail the build on CI and for the standard analyzers to run.

## Decision

1. `tools/Directory.Build.props` applies to every project under `tools/`. It sets:
   - `TreatWarningsAsErrors` = true, so a warning fails the build locally and on CI.
   - `EnableNETAnalyzers` = true.
   - `AnalysisLevel` = `latest-all`, which enables every CA rule. This is stricter than the analyzer default. It was chosen on purpose.
   - `EnforceCodeStyleInBuild` = true and `GenerateDocumentationFile` = true, so StyleCop can check XML docs.
2. Three analyzer packages are referenced with their default settings: `Microsoft.CodeAnalysis.BannedApiAnalyzers`, `StyleCop.Analyzers`, and `Roslynator.Analyzers`.
3. `tools/stylecop.json` sets the copyright header text, which every source file must start with.
4. Violations are fixed in code. They are not suppressed with `#pragma` or `[SuppressMessage]`, unless a later ADR records a specific exception.
5. Types are `internal`. Tests see them through `InternalsVisibleTo`. The test class is `public` because xUnit requires it.

## Alternatives Considered

### Option A: Keep the defaults and only set `TreatWarningsAsErrors`

- Pros: less churn, and the default rule set is quieter.
- Cons: misses the CA rules that catch disposal and null-handling bugs, which matter for a parser that reads untrusted files.
- Rejected because: the tool reads files that may be hostile, so the stricter set is worth the churn.

### Option B: Enforce only in CI, not in the local build

- Pros: local builds stay fast and quiet.
- Cons: a warning can pass locally and then fail on CI, which costs a round trip.
- Rejected because: `Directory.Build.props` applies the same rules everywhere, so local and CI results match.

## Consequences

- Any new warning fails the build. Contributors must fix it or record an exception in a new ADR.
- Analyzer packages are pinned in `Directory.Build.props`. Updating one is a change to this ADR's scope and needs a PR of its own.
- Because the CA rules are strict, the code uses `internal` types and explicit null checks throughout.
