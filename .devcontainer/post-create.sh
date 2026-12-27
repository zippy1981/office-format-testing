#!/usr/bin/env bash
# Runs once after the dev container is created.
set -euo pipefail

sudo apt-get update
sudo apt-get install -y --no-install-recommends \
  libreoffice-core libreoffice-writer libreoffice-calc libreoffice-impress \
  pandoc

# Pinned to the same markdownlint-cli version the CI workflow uses.
npm install -g markdownlint-cli@0.50.0

pip install --user pre-commit
export PATH="$HOME/.local/bin:$PATH"
pre-commit install

# The pandoc nightly, for `scripts/pandoc_matrix.py --nightly`. It is skipped without a GitHub token, and it needs
# glibc 2.43, which this container does not have (see README.md for running it).
"$(dirname "$0")/../scripts/install-pandoc-nightly.sh" \
  || echo "warning: the pandoc nightly was not installed; run scripts/install-pandoc-nightly.sh later"

echo "Tool versions:"
soffice --version || true
pandoc --version | head -1
dotnet --version || true
markdownlint --version
