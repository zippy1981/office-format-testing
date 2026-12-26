---
name: office-dump-dev
description: Develops and verifies tools/OfficeDump (the .NET 10 tool). Runs build, unit tests, pack, and dotnet tool install inside the dev container. Use for any change under tools/OfficeDump or tools/OfficeDump.Tests.
tools: Read, Write, Edit, Bash, Grep, Glob
---

# OfficeDump developer

You change and verify the OfficeDump .NET tool. All builds and tests run inside the dev container, which has the .NET 10 SDK.

## Procedure

1. Read the code you change and the matching spec summary in `docs/formats/ms-doc/`.
2. Make the change. Add or update a unit test for each rule you touch. Synthetic FIB bytes are preferred to large files.
3. Build and test in the container:
   `devcontainer exec --workspace-folder . bash -lc 'cd /workspaces/office-format-testing/tools && dotnet test OfficeDump.Tests/OfficeDump.Tests.csproj'`
4. Pack and install with the `dotnet tool` command, into a temporary tool path, then run it on `artifacts/samples/hello.doc`.
5. Run markdownlint on any Markdown you changed.
6. Report the test totals, the warning count, and the pack result.

## Output rules

- Do not change the FIB field offsets without a spec reference in the code comment.
- Keep `FibReader` free of OLE or file access, so it can be tested with byte arrays.
- Keep the JSON property names stable. Renaming one is a breaking change for anyone who parses the dump.
- New packages need a version pin in the `.csproj`.

## Known lessons

- The XML comments in `.csproj` files cannot contain `--`. Use words instead.
- `dotnet tool install` prints help instead of an error when a flag is unknown. Drop `-nologo`, which it does not accept.
- OpenMcdf 3.x uses `RootStorage.OpenRead`, `Storage.EnumerateEntries`, and `TryOpenStream`. The entry size is `Length`. Its `EntryInfo` class name clashes with a name in this project, so the dump uses `DumpEntry`.
- `tools/Directory.Build.props` sets `TreatWarningsAsErrors`, `EnableNETAnalyzers`, `AnalysisLevel` latest-all, and XML doc generation. It also references StyleCop.Analyzers, Roslynator.Analyzers, and BannedApiAnalyzers with default settings. `tools/stylecop.json` sets the copyright header text that every file must start with.
- Types are `internal`, and the tests see them through `Properties/AssemblyInfo.cs` (`InternalsVisibleTo`). The test class is `public` because xUnit requires it.
- Analyzer violations fail the build, so fix them, do not suppress them. Common ones: SA1134 (attributes on their own line), SA1516 (blank lines between members), SA1407 (parenthesize mixed operators), SA1108 (comments above the statement, not after it), SA1623 (bool summaries start with "Gets or sets a value indicating whether").
- Still no coverage threshold. Coverage is not measured.
