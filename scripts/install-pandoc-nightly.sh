#!/usr/bin/env bash
# Installs the newest successful pandoc nightly (Linux x86_64) as pandoc-nightly. The default location is
# /usr/local/bin/pandoc-nightly; set PANDOC_NIGHTLY_DEST to put it elsewhere.
#
# The nightly is an Actions artifact of the Nightly workflow in jgm/pandoc, and downloading an artifact needs a GitHub
# token. The token comes from GH_TOKEN, or from `gh auth token` when gh is logged in. With no token the script says how
# to set one and exits 0, so that the dev container still builds.
#
# The binary is built by pandoc's CI from upstream source. It is a tool, not a corpus file, and it is only run here for
# `--version`. It needs glibc 2.43 or later, which Ubuntu 26.04 has (the dev container and ubuntu-latest runners).
# An older system gets a warning at the end of the install (see README.md).
set -euo pipefail

DEST="${PANDOC_NIGHTLY_DEST:-/usr/local/bin/pandoc-nightly}"
API="https://api.github.com/repos/jgm/pandoc"

token="${GH_TOKEN:-}"
if [ -z "$token" ] && command -v gh >/dev/null 2>&1; then
  token="$(gh auth token 2>/dev/null || true)"
fi
if [ -z "$token" ]; then
  echo "pandoc-nightly: no GitHub token, so the nightly is not installed."
  echo "pandoc-nightly: run 'gh auth login' or set GH_TOKEN, then run scripts/install-pandoc-nightly.sh again."
  exit 0
fi

tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
auth=(-H "Authorization: Bearer $token" -H "Accept: application/vnd.github+json" -H "X-GitHub-Api-Version: 2022-11-28")

# The Nightly workflow's id, then its newest successful run.
curl -fsSL "${auth[@]}" "$API/actions/workflows?per_page=100" -o "$tmp/workflows.json"
workflow_id="$(python3 -c '
import json, sys
found = [w["id"] for w in json.load(open(sys.argv[1]))["workflows"] if w["name"] == "Nightly"]
if not found:
    sys.exit("no workflow named Nightly in jgm/pandoc")
print(found[0])' "$tmp/workflows.json")"
curl -fsSL "${auth[@]}" "$API/actions/workflows/$workflow_id/runs?status=success&per_page=1" -o "$tmp/runs.json"
read -r run_id head_sha < <(python3 -c '
import json, sys
runs = json.load(open(sys.argv[1]))["workflow_runs"]
if not runs:
    sys.exit("no successful Nightly run found")
print(runs[0]["id"], runs[0]["head_sha"])' "$tmp/runs.json")

# The nightly-linux artifact of that run.
curl -fsSL "${auth[@]}" "$API/actions/runs/$run_id/artifacts" -o "$tmp/artifacts.json"
artifact_url="$(python3 -c '
import json, sys
found = [a["archive_download_url"] for a in json.load(open(sys.argv[1]))["artifacts"] if a["name"] == "nightly-linux"]
if not found:
    sys.exit("run has no nightly-linux artifact")
print(found[0])' "$tmp/artifacts.json")"
curl -fsSL "${auth[@]}" -L "$artifact_url" -o "$tmp/nightly-linux.zip"
python3 -c 'import sys, zipfile; zipfile.ZipFile(sys.argv[1]).extractall(sys.argv[2])' "$tmp/nightly-linux.zip" "$tmp/unpacked"
binary="$(find "$tmp/unpacked" -type f -name pandoc | head -n 1)"
if [ -z "$binary" ]; then
  echo "pandoc-nightly: no pandoc binary in nightly-linux" >&2
  exit 1
fi

SUDO=""
if [ "$(id -u)" -ne 0 ]; then
  SUDO="sudo"
fi
$SUDO install -m 0755 "$binary" "$DEST"
echo "pandoc-nightly: installed $DEST from jgm/pandoc Nightly run $run_id (commit $head_sha)"
if "$DEST" --version >/dev/null 2>&1; then
  "$DEST" --version | head -n 1
else
  echo "pandoc-nightly: warning: $DEST does not run on this system. It needs glibc 2.43 or later."
fi
