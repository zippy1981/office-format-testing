# PLT-0002: .NET 10 and .NET tool packaging for OfficeDump

**Date:** 2026-12-25
**Status:** Accepted
**Supersedes:** —
**Superseded by:** —

## Context

`tools/OfficeDump` reads Word binary files with OpenMcdf, a .NET library. The dev container first targeted .NET 8, which was a default choice rather than a comparison. The tool needs a runtime that the CI and the dev container can both install, and a way for people outside the repo to run it.

## Decision

1. The tool and its tests target .NET 10 (`net10.0`). The dev container installs the .NET 10 SDK.
2. The tool is packaged as a .NET tool (`PackAsTool`, command `office-dump`, package id `OfficeDump`). It installs with `dotnet tool install`, from NuGet or from a local `.nupkg`.
3. CI (`.github/workflows/office-dump.yml`) builds and tests the tool on each PR that touches `tools/`, packs the `.nupkg`, installs it with `dotnet tool install`, and uploads the `.nupkg` as an artifact.
4. Release (`.github/workflows/office-dump-release.yml`) runs on a `tool-v*` tag. It checks that the tag matches `<Version>`, tests, packs, attaches the `.nupkg` to a GitHub release, and pushes to NuGet only when the `NUGET_API_KEY` secret is set.

## Alternatives Considered

### Option A: Stay on .NET 8

- Pros: already built, and it is an LTS release.
- Cons: the next target is .NET 10, so the project would move again soon, and the newer SDK is already in the dev container.
- Rejected because: moving now avoids a second migration.

### Option B: Ship a self-contained binary (no .NET tool)

- Pros: runs without a .NET SDK.
- Cons: a separate binary per platform, and no `dotnet tool install` path. Release packaging becomes larger.
- Rejected because: the users of this tool work with .NET already, and one package covers all platforms.

### Option C: Publish only as a GitHub release asset

- Pros: no NuGet account needed.
- Cons: no `dotnet tool install` from a package source.
- Rejected because: the goal is `dotnet tool install`. The release workflow still attaches the `.nupkg` to the GitHub release, so this option remains available.

## Consequences

- The NuGet push depends on a `NUGET_API_KEY` secret. Until it is set, releases stay on GitHub.
- Any change to the runtime or package metadata means a new ADR that supersedes this one.
- The release tag format (`tool-v<version>`) is part of the contract with the release workflow.
