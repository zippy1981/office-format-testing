# office-format-testing

Conformance testing for Office document conversions between MCDF (OLE compound file, Office 2003), OOXML, and ODF.

Status: Phase 0 (scaffolding). See the plan in `docs/adr/platform/PLT-0001-conformance-testing-approach.md` and the decision records in `docs/adr/`.

## Setup

Open in the dev container (`.devcontainer/devcontainer.json`), or install LibreOffice, pandoc, antiword, Node 24, and pre-commit yourself.

The dev container also tries to install pandoc's nightly build to `/usr/local/bin/pandoc-nightly`. It needs a GitHub token (see [The pandoc nightly](#the-pandoc-nightly)). Without one, that step is skipped.

## Checks

```bash
npx -y markdownlint-cli@0.50.0 --dot '**/*.md'
pre-commit run --all-files
```

## Running the pandoc matrix locally

`scripts/pandoc_matrix.py` converts every `.doc` under `corpus/files/` with LibreOffice, pandoc and antiword, and compares the results with each other and with the known differences recorded in the script. It writes its output to `artifacts/pandoc/` (not committed). Its last line gives the count, and it exits 1 on any unexpected difference.

The pins and the known differences are CI's values. CI runs the matrix with pandoc 3.7.0.2 and LibreOffice 26.2.7.3, so that is the environment whose result counts. Other versions give different values for some files.

**Option 1: the distribution's pandoc.** In the dev container or on a machine with the same tools:

```bash
python3 scripts/pandoc_matrix.py
```

The dev container's pandoc (3.1.3) gives different values for some files, so this run can report differences that CI does not. Read the `FAIL` lines against the reasons in `scripts/pandoc_matrix.py`.

**Option 2: pandoc's nightly.** This build has the `.doc` reader that the matrix's `.doc` stage tests. Install it first (it needs a GitHub token, see below):

```bash
scripts/install-pandoc-nightly.sh
python3 scripts/pandoc_matrix.py --nightly
```

The nightly needs glibc 2.43. The dev container (Ubuntu 24.04) does not have it, so run the nightly in an Ubuntu 26.04 container, with the repository mounted:

```bash
GH_TOKEN="$(gh auth token)"   # run this on the host, where gh is logged in
docker run --rm --user root \
  -v "$PWD/scripts:/w/scripts:ro,z" -v "$PWD/corpus:/w/corpus:ro,z" -v "$PWD/artifacts:/w/artifacts:z" \
  -e GH_TOKEN="$GH_TOKEN" -e PANDOC_NIGHTLY_DEST=/usr/local/bin/pandoc-nightly -w /w \
  ubuntu:26.04 bash -c 'apt-get update -qq && \
    apt-get install -y -qq --no-install-recommends libreoffice-writer libreoffice-calc libreoffice-impress antiword python3 ca-certificates curl >/dev/null && \
    scripts/install-pandoc-nightly.sh && python3 scripts/pandoc_matrix.py --nightly'
```

The `z` option relabels the mounted folders on hosts with SELinux (Fedora, RHEL); it is harmless elsewhere. The first run downloads the LibreOffice packages, which takes several minutes.

CI runs the same thing every night (`.github/workflows/pandoc-matrix-nightly.yml`). The main matrix workflow (`.github/workflows/pandoc-matrix.yml`) runs its nightly job, in place of the default job, when the repository variable `PANDOC_NIGHTLY` is `true`.

### The pandoc nightly

`scripts/install-pandoc-nightly.sh` downloads the `nightly-linux` artifact of the newest successful Nightly run in `jgm/pandoc`, and installs it as `/usr/local/bin/pandoc-nightly`. The artifact is only available with a GitHub token, from either:

- `GH_TOKEN`, set to a token that can read public repositories, or
- `gh auth login`, after which the script uses `gh auth token`.

Without a token the script prints what to do and exits 0. To install it later, set the token and run the script again. Set `PANDOC_NIGHTLY_DEST` to install somewhere other than `/usr/local/bin/pandoc-nightly`.

## Adding a file to the matrix

The matrix picks up every `.doc` under `corpus/files/`, so adding a file needs no code change. Do these in order:

1. **Check the license.** Use a file whose license allows committing it. Corpus data takes its source repository's license unless the repository says otherwise (see `corpus/MANIFEST.md`). Never commit a sample without a recorded source and license.
2. **Put the file in its source folder,** unchanged: `corpus/files/<source>/<name>.doc`. Use the folder name of the source project (`libreoffice`, `poi`, `pandoc`, `tika`, `abiword`, `antiword`), or add a new one.
3. **Record it in `corpus/MANIFEST.md`.** Add a file row with the source path in the upstream repository, the first 16 characters of the SHA-256 (`sha256sum corpus/files/<source>/<name>.doc | cut -c1-16`), what it shows, which test uses it (or that none does yet), its license, and what you observed. If the source is new, add a row to the Sources table too, with the commit you took it from.
4. **Run the matrix** (see above). Read each `FAIL` line. Then either:
   - fix the tool, if the difference is a bug in the code under test;
   - list the file in the known-difference tables in `scripts/pandoc_matrix.py`, with the reason, when the difference is expected (the tables are `KNOWN_DELETION_DIFFERENCES`, `KNOWN_POINT_COMMENTS`, `KNOWN_ROUNDTRIP`, `KNOWN_ODT_NO_TRACKING`, `KNOWN_ANTIWORD_ERRORS`, and `KNOWN_TEXT_SIMILARITY`, which pins a similarity value per file and path); or
   - record it as unexplained, with its observed value, if you can't say why yet.
5. **Check the markdown and hooks:** `npx -y markdownlint-cli@0.50.0 --dot '**/*.md'` and `pre-commit run --all-files`. The pre-commit hook rejects files over 2048 KB.
6. **Update `docs/conversion/pandoc-matrix.md`** if the file changes what the matrix covers.

A file that LibreOffice cannot open is still listed: the matrix records it as `libreoffice-failed`. Encrypted files are recorded as such and are not read.
