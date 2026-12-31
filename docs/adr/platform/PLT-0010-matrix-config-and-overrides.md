# PLT-0010: Matrix tolerances in a checked-in config, with local and environment overrides

**Date:** 2026-12-28
**Status:** Accepted
**Supersedes:** —
**Superseded by:** —

## Context

`scripts/pandoc_matrix.py` held its known differences as Python dictionaries: text similarity pins, antiword refusals, deletion and comment differences, round-trip losses, and the ODT files that pandoc does not read as tracked changes. Each one has a reason. Changing a pin meant editing code, and a value that differs on one machine (for example a different pandoc version) could not be set without changing the file that CI reads.

The matrix also ran the `.doc` reader check (`pandoc --list-input-formats`) on every run, and it printed its results as plain text, so a failure was hard to find in the output.

## Decision

1. The settings and known differences are in `scripts/matrix-config.toml`, checked in. The matrix reads it with `tomllib`.
2. A gitignored file, `scripts/matrix-config.local.toml` (or the file named by `PANDOC_MATRIX_LOCAL_CONFIG`), is merged over it. An environment variable, `PANDOC_MATRIX_CONFIG_TOML`, holds a TOML fragment that is merged last. A later value replaces an earlier value with the same key.
3. Four scalar settings can also be set directly, and these take precedence over every file: `PANDOC_BIN`, `ANTIWORD_BIN`, `PANDOC_MATRIX_TEXT_THRESHOLD`, `PANDOC_MATRIX_TIMEOUT`.
4. The `.doc` reader check is cached in `artifacts/pandoc-cache.json`, keyed by the binary's path, size and modification time.
5. Console output is shared by the matrix scripts (`scripts/matrix_common.py`). OK is green, FAIL is red, and a skipped item with its reason is yellow. File names are in square brackets. Colour is off for non-terminal output, `NO_COLOR`, and `TERM=dumb`.

## Alternatives Considered

### Option A: Keep the tables in Python and add a command-line flag for overrides

- Pros: no new file format.
- Cons: a local override still needs a code change, and a flag cannot hold a list of pins.
- Rejected because: the tables are data, and a config file is the natural place for them.

### Option B: Put the local overrides in a YAML or JSON file

- Pros: no TOML parser needed.
- Cons: `tomllib` is in the Python standard library from 3.11, and the devcontainer uses 3.12. TOML allows comments, which the reasons need.
- Rejected because: TOML is already the format the repository uses for its settings, and the standard library reads it.

## Consequences

- A value in the checked-in file changes CI's result, so changes to `scripts/matrix-config.toml` are reviewed like code.
- A local or environment override can make the check pass or fail on one machine without a commit. The run prints the sources it read, so an override is visible in the log.
- Lists (for example `[odt] no_tracking`) are replaced, not merged, by an override. A table is merged key by key.
- The matrix and round-trip scripts print one line per file. A file whose conversion did not run is printed as a yellow skip with its reason. The matrix does not count such a file as a difference, which is the behaviour before this decision and is recorded as a known gap in `docs/conversion/pandoc-matrix.md`.
