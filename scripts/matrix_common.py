"""Shared settings and console output for the matrix scripts.

Settings come from three layers, each one replacing the keys it sets in the layer before:

1. scripts/matrix-config.toml, checked in. The known tolerances and errors live here.
2. scripts/matrix-config.local.toml, gitignored, or the file named by PANDOC_MATRIX_LOCAL_CONFIG.
3. PANDOC_MATRIX_CONFIG_TOML, a TOML fragment in the environment.

Scalar settings can also be set directly: PANDOC_MATRIX_TEXT_THRESHOLD, PANDOC_MATRIX_TIMEOUT, PANDOC_BIN and
ANTIWORD_BIN. These take precedence over every layer above.

Console output: OK is green, FAIL is red, a skipped item and its reason are yellow, and file names are in square
brackets. Colour is off when stdout is not a terminal, when NO_COLOR is set, or when TERM is "dumb".
"""

import os
import sys
import tomllib
from pathlib import Path

SCRIPTS = Path(__file__).resolve().parent
ROOT = SCRIPTS.parent
CONFIG_FILE = SCRIPTS / "matrix-config.toml"
LOCAL_FILE = Path(os.environ.get("PANDOC_MATRIX_LOCAL_CONFIG", SCRIPTS / "matrix-config.local.toml"))
ENV_FRAGMENT = "PANDOC_MATRIX_CONFIG_TOML"

GREEN, RED, YELLOW, RESET = "\033[32m", "\033[31m", "\033[33m", "\033[0m"


def _merge(base: dict, extra: dict) -> dict:
    for key, value in extra.items():
        if isinstance(value, dict) and isinstance(base.get(key), dict):
            _merge(base[key], value)
        else:
            base[key] = value
    return base


def load_config() -> tuple[dict, list[str]]:
    """Returns the merged settings and the names of the sources that were read."""
    with CONFIG_FILE.open("rb") as f:
        cfg = tomllib.load(f)
    sources = [str(CONFIG_FILE.relative_to(ROOT))]
    if LOCAL_FILE.exists():
        with LOCAL_FILE.open("rb") as f:
            _merge(cfg, tomllib.load(f))
        sources.append(str(LOCAL_FILE))
    fragment = os.environ.get(ENV_FRAGMENT)
    if fragment:
        _merge(cfg, tomllib.loads(fragment))
        sources.append(ENV_FRAGMENT)
    return cfg, sources


def scalar(cfg: dict, name: str, env: str, cast=str):
    """A scalar setting: the environment variable wins, then the merged config."""
    raw = os.environ.get(env)
    if raw is None:
        raw = cfg["settings"][name]
    return cast(raw)


def colour_enabled(stream=sys.stdout) -> bool:
    return stream.isatty() and "NO_COLOR" not in os.environ and os.environ.get("TERM") != "dumb"


def paint(text: str, colour: str) -> str:
    return f"{colour}{text}{RESET}" if colour_enabled() else text


def ok_line(key: str, detail: str = "") -> None:
    print(f"[{key}] {paint('ok', GREEN)}" + (f" {detail}" if detail else ""), flush=True)


def fail_line(key: str, message: str) -> None:
    print(f"{paint('FAIL', RED)} [{key}] {message}", flush=True)


def skip_line(key: str, reason: str) -> None:
    print(f"[{key}] {paint('skipped', YELLOW)}: {paint(reason, YELLOW)}", flush=True)
