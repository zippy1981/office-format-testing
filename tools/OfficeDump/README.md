# OfficeDump

Dumps the structure of a Word 97-2003 (`.doc`) binary file as JSON. Part of the office-format-testing project.

## Install

```bash
dotnet tool install --global OfficeDump
office-dump path/to/file.doc
```

From a local build:

```bash
dotnet pack tools/OfficeDump -c Release -o artifacts/nupkg
dotnet tool install --global --add-source artifacts/nupkg OfficeDump
```

## What it reads

- OLE storages and streams (via OpenMcdf).
- The FIB base fields, the text CP counts, `cbRgFcLcb`, `cswNew`, and the effective `nFib` (MS-DOC 2.5, 2.5.14).

The output is JSON. Later versions add YAML and XML output, and an importer.
