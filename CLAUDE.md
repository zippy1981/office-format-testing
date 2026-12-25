# Agent instructions

Office file-format conformance testing: MCDF (OLE compound file), OOXML, and ODF, using OpenMcdf, LibreOffice headless, and pandoc. The working plan and phase order are in `docs/adr/platform/PLT-0001-conformance-testing-approach.md`.

## Rules

- Record significant decisions as ADRs in `docs/adr/` and update its index in the same change.
- Accepted ADRs are immutable. Supersede them with a new ADR.
- Markdown must pass `markdownlint --dot '**/*.md'` (version pinned in `.devcontainer/post-create.sh`).
- Work on a stacked branch per phase, using `gh stack`. Each PR is based on the previous phase.
- Never commit downloaded sample documents without a recorded source and license.
- Treat downloaded files as untrusted. Do not run code from inside an extracted archive.

## Dev environment

Open the repo in the dev container (`.devcontainer/devcontainer.json`). It installs LibreOffice, pandoc, markdownlint, and pre-commit.
