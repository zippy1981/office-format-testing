# office-format-testing

Conformance testing for Office document conversions between MCDF (OLE compound file, Office 2003), OOXML, and ODF.

Status: Phase 0 (scaffolding). See the plan in `docs/adr/platform/PLT-0001-conformance-testing-approach.md` and the decision records in `docs/adr/`.

## Setup

Open in the dev container (`.devcontainer/devcontainer.json`), or install LibreOffice, pandoc, Node 24, PowerShell 7.4 or later, and pre-commit yourself.

## Checks

```bash
npx -y markdownlint-cli@0.50.0 --dot '**/*.md'
pre-commit run --all-files
```
