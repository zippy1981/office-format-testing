# Agent instructions

Office file-format conformance testing: MCDF (OLE compound file), OOXML, and ODF, using OpenMcdf, LibreOffice headless, and pandoc. The working plan and phase order are in `docs/adr/platform/PLT-0001-conformance-testing-approach.md`.

## Rules

- Record significant decisions as ADRs in `docs/adr/` and update its index in the same change.
- Accepted ADRs are immutable. Supersede them with a new ADR. The shared adr-governance check enforces this in CI and pre-commit.
- Markdown must pass `markdownlint --dot '**/*.md'` (version pinned in `.devcontainer/post-create.sh`).
- Work on a stacked branch per phase, using `gh stack`. Each PR is based on the previous phase.
- Never commit downloaded sample documents without a recorded source and license.
- Treat downloaded files as untrusted. Do not run code from inside an extracted archive.

## Agents and skills

- Agents (`.claude/agents/`): `ms-spec-reader` for MS-* spec research, `corpus-curator` for test documents and licenses, `office-dump-dev` for the OfficeDump tool, `officedump-docs` for `tools/OfficeDump/README.md` (keeps it true to the CLI, the output keys and the exit codes).
- Skills (`.claude/skills/`): `devcontainer-exec` (run and commit inside the container), `stacked-prs` (gh stack), `adr-author` (ADRs), `spec-section-summary` (one spec section).

## Dev environment

Open the repo in the dev container (`.devcontainer/devcontainer.json`). It installs LibreOffice, pandoc, markdownlint, and pre-commit.
