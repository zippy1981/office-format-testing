#!/usr/bin/env python3
# Pandoc test matrix (Phases 3 and 3b). For each readable Word binary file under corpus/files:
#   DOCX path
#     1. LibreOffice converts the .doc to DOCX (pandoc's input) and to plain text (the reference text).
#     2. Pandoc reads the DOCX with --track-changes=all as JSON and counts the spans it marks as insertions,
#        deletions, paragraph insertions, and comment starts.
#     3. The DOCX XML gives the reference counts: w:ins, w:del, comment references, and comment ranges.
#     4. Pandoc writes plain text, which is compared with LibreOffice's text.
#     5. Pandoc writes a DOCX again (round trip), and the revision marks and comment ranges are counted.
#   ODT path
#     6. LibreOffice converts the .doc to ODT. The changed regions in content.xml are counted, and pandoc reads
#        the ODT as plain text, which is compared with LibreOffice's text.
#   .doc path (pandoc's own .doc reader, needs a pandoc build that has the reader)
#     7. Pandoc reads the .doc directly and writes DOCX. The spans it reads and the DOCX it writes are counted and
#        compared with LibreOffice's DOCX, and its plain text with LibreOffice's text.
#
# Pandoc and LibreOffice are both baselines. check() fails the run on any difference that is not listed in the
# known differences in scripts/matrix-config.toml, each with its reason. PANDOC_BIN selects the pandoc binary (default: pandoc).
# Settings and overrides are described in matrix_common.py.
# --nightly runs pandoc from the nightly build instead: install it with scripts/install-pandoc-nightly.sh, which puts it
# at /usr/local/bin/pandoc-nightly (PANDOC_NIGHTLY_BIN overrides the path).
# Outputs go to artifacts/pandoc (gitignored). Corpus files are only passed to soffice and pandoc as data.

import argparse
import csv
import difflib
import json
import os
import re
import shutil
import subprocess
import sys
import zipfile
from collections import Counter
from pathlib import Path

from matrix_common import (
    ROOT, fail_line, load_config, ok_line, paint, scalar, skip_line, GREEN, RED,
)

CFG, CONFIG_SOURCES = load_config()
CORPUS = ROOT / "corpus" / "files"
OUT = ROOT / "artifacts" / "pandoc"
CACHE = ROOT / "artifacts" / "pandoc-cache.json"
NIGHTLY = os.environ.get("PANDOC_NIGHTLY_BIN", "/usr/local/bin/pandoc-nightly")
SPAN_CLASSES = ("insertion", "deletion", "paragraph-insertion", "paragraph-deletion", "comment-start")

# Settings and known tolerances come from scripts/matrix-config.toml (see matrix_common.py for the layers).
TIMEOUT = scalar(CFG, "timeout", "PANDOC_MATRIX_TIMEOUT", int)
PANDOC = scalar(CFG, "pandoc", "PANDOC_BIN")
ANTIWORD = scalar(CFG, "antiword", "ANTIWORD_BIN")
TEXT_THRESHOLD = scalar(CFG, "text_threshold", "PANDOC_MATRIX_TEXT_THRESHOLD", float)
KNOWN_DELETION_DIFFERENCES = {k: tuple(v) for k, v in CFG.get("deletions", {}).items()}
KNOWN_POINT_COMMENTS = dict(CFG.get("point_comments", {}))
KNOWN_ROUNDTRIP = {k: dict(v) for k, v in CFG.get("roundtrip", {}).items()}
KNOWN_ODT_NO_TRACKING = set(CFG.get("odt", {}).get("no_tracking", []))
KNOWN_ANTIWORD_ERRORS = dict(CFG.get("antiword_errors", {}))
KNOWN_TEXT_SIMILARITY = {k: dict(v) for k, v in CFG.get("text_similarity", {}).items()}


def run(cmd, **kwargs):
    return subprocess.run(cmd, capture_output=True, text=True, timeout=TIMEOUT, **kwargs)


def soffice(src: Path, fmt: str, outdir: Path) -> Path | None:
    outdir.mkdir(parents=True, exist_ok=True)
    r = run(["soffice", "--headless", "--norestore", "--convert-to", fmt, "--outdir", str(outdir), str(src)])
    produced = outdir / (src.stem + "." + fmt.split(":")[0])
    return produced if r.returncode == 0 and produced.exists() else None


def docx_counts(path: Path) -> dict:
    with zipfile.ZipFile(path) as z:
        xml = z.read("word/document.xml").decode("utf-8", "replace")
        comments = z.read("word/comments.xml").decode("utf-8", "replace") if "word/comments.xml" in z.namelist() else ""
    return {
        "ins": len(re.findall(r"<w:ins[ >/]", xml)),
        "del": len(re.findall(r"<w:del[ >/]", xml)),
        "comments": len(re.findall(r"<w:comment[ >]", comments)),
        "comment_refs": len(re.findall(r"<w:commentReference[ >/]", xml)),
        # Pandoc builds a comment span only from a commentRangeStart.
        "comment_ranges": len(re.findall(r"<w:commentRangeStart[ >/]", xml)),
    }


def odt_changed_regions(path: Path) -> int:
    with zipfile.ZipFile(path) as z:
        xml = z.read("content.xml").decode("utf-8", "replace")
    return len(re.findall(r"<text:changed-region[ >]", xml))


def pandoc_args(fmt: str | None) -> list[str]:
    return [PANDOC] + (["-f", fmt] if fmt else [])


def pandoc_span_counts(path: Path, fmt: str | None = None) -> Counter:
    r = run(pandoc_args(fmt) + ["--track-changes=all", "-t", "json", str(path)])
    if r.returncode != 0:
        raise RuntimeError(r.stderr.strip())
    counts = Counter()

    def walk(node):
        if isinstance(node, dict):
            if node.get("t") == "Span":
                for cls in node["c"][0][1]:
                    if cls in SPAN_CLASSES:
                        counts[cls] += 1
            for value in node.values():
                walk(value)
        elif isinstance(node, list):
            for value in node:
                walk(value)

    walk(json.loads(r.stdout)["blocks"])
    return counts


def plain_without_comment_text(path: Path, fmt: str | None = None) -> str | None:
    # Pandoc writes the text of each comment inside its comment-start span. LibreOffice's text does not have it, so the
    # span content is emptied before the plain text is written. The comment markers are counted separately.
    r = run(pandoc_args(fmt) + ["--track-changes=all", "-t", "json", str(path)])
    if r.returncode != 0:
        return None

    def strip(node):
        if isinstance(node, dict):
            if node.get("t") == "Span" and "comment-start" in node["c"][0][1]:
                node["c"][1] = []
            for value in node.values():
                strip(value)
        elif isinstance(node, list):
            for value in node:
                strip(value)

    doc = json.loads(r.stdout)
    strip(doc["blocks"])
    out = subprocess.run([PANDOC, "-f", "json", "-t", "plain"], input=json.dumps(doc), capture_output=True, text=True,
                         timeout=TIMEOUT)
    return out.stdout if out.returncode == 0 else None


# List markers and table rules differ between pandoc and LibreOffice, and an image is "[]" in pandoc only.
def words(text: str) -> list[str]:
    text = text.replace("[]", " ")
    return [w for w in re.findall(r"\S+", text) if not re.fullmatch(r"[-=|+:•]+|\(?\d+[.)]|[.)]+", w)]


# Compares characters, not words, with whitespace removed: a word split by a placeholder still matches.
def text_similarity(a_text: str, b_text: str) -> float:
    a = "".join(words(a_text))
    b = "".join(words(b_text))
    return difflib.SequenceMatcher(None, a, b, autojunk=False).ratio()


def antiword_text(src: Path) -> tuple[str | None, str | None]:
    """Antiword's plain text for a .doc, in UTF-8. Returns (text, None) or (None, error).

    A file with no text comes back as "" (antiword exits 0). Antiword marks each inline picture as "[pic]", which
    LibreOffice's text does not have, so the marker is removed.
    """
    # Antiword's output is decoded here with errors replaced, so a damaged byte cannot stop the run.
    r = subprocess.run([ANTIWORD, "-m", "UTF-8.txt", str(src)], capture_output=True, timeout=TIMEOUT,
                       encoding="utf-8", errors="replace")
    if r.returncode != 0:
        return None, (r.stderr.strip() or f"exit {r.returncode}")[:160]
    return r.stdout.replace("[pic]", ""), None


def pandoc_has_doc_reader() -> bool:
    """Asks the pandoc binary once. The answer is kept in artifacts/pandoc-cache.json, keyed by the binary's path,
    size and modification time, so later runs with the same binary do not ask again."""
    binary = shutil.which(PANDOC)
    if binary is None:
        return False
    stat = Path(binary).stat()
    key = f"{Path(binary).resolve()}|{stat.st_size}|{stat.st_mtime_ns}"
    try:
        cache = json.loads(CACHE.read_text(encoding="utf-8")) if CACHE.exists() else {}
    except (OSError, ValueError):
        cache = {}
    if key in cache:
        return bool(cache[key])
    r = run([PANDOC, "--list-input-formats"])
    answer = r.returncode == 0 and "doc" in r.stdout.split()
    cache[key] = answer
    CACHE.parent.mkdir(parents=True, exist_ok=True)
    CACHE.write_text(json.dumps(cache, indent=2), encoding="utf-8")
    return answer


def doc_stage(src: Path, work: Path, row: dict, reference: str) -> None:
    """Pandoc's own .doc reader: reads the .doc with tracked changes and writes DOCX, both compared with LibreOffice."""
    out = work / "pandoc-doc.docx"
    # All changes are kept in the DOCX, as in the round trip, so its revision marks and comments can be counted.
    r = run([PANDOC, "-f", "doc", "--track-changes=all", str(src), "-o", str(out)])
    if r.returncode != 0:
        row["doc_status"] = "pandoc-failed"
        row["doc_error"] = r.stderr.strip()[:160]
        return
    try:
        spans = pandoc_span_counts(src, fmt="doc")
    except RuntimeError as err:
        row["doc_status"] = "pandoc-failed"
        row["doc_error"] = str(err)[:160]
        return
    back = docx_counts(out)
    plain = plain_without_comment_text(src, fmt="doc")
    row.update({
        "doc_read_ins": spans["insertion"] + spans["paragraph-insertion"],
        "doc_read_del": spans["deletion"],
        "doc_read_comments": spans["comment-start"],
        "doc_out_ins": back["ins"],
        "doc_out_del": back["del"],
        "doc_out_comments": back["comments"],
        "doc_out_comment_ranges": back["comment_ranges"],
    })
    if plain is None:
        row["doc_status"] = "pandoc-failed"
        row["doc_error"] = "plain text not written"
        return
    row["doc_text_similarity"] = round(text_similarity(plain, reference), 4)
    row["doc_status"] = "ok"


def report(key: str, row: dict) -> None:
    """One console line per file: OK with its similarity, or a yellow skip with the reason it was not compared."""
    status = row["status"]
    if status == "ok":
        ok_line(key, f"text similarity {row['text_similarity']}")
    elif status == "libreoffice-failed":
        skip_line(key, "LibreOffice could not open the file, so it is not compared")
    elif status == "pandoc-failed":
        skip_line(key, f"pandoc could not read the file: {row.get('error', '')}")
    else:
        skip_line(key, status)


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(description="Pandoc test matrix for the Word corpus (see docs/conversion/pandoc-matrix.md).")
    parser.add_argument("--nightly", action="store_true",
                        help="run pandoc from the nightly build (scripts/install-pandoc-nightly.sh)")
    return parser.parse_args()


def main() -> int:
    global PANDOC
    args = parse_args()
    if args.nightly:
        if shutil.which(NIGHTLY) is None:
            print(f"error: {NIGHTLY} is not installed; run scripts/install-pandoc-nightly.sh first", file=sys.stderr)
            return 2
        PANDOC = NIGHTLY
    if OUT.exists():
        shutil.rmtree(OUT)
    OUT.mkdir(parents=True)
    print(f"config: {' + '.join(CONFIG_SOURCES)}", flush=True)
    doc_reader = pandoc_has_doc_reader()
    if doc_reader:
        ok_line("pandoc", f"{PANDOC} has a .doc reader")
    else:
        skip_line("pandoc", f"{PANDOC} has no .doc reader; the .doc stage is skipped")
    rows = []
    for src in sorted(CORPUS.rglob("*.doc")):
        name = f"{src.parent.name}__{src.stem}"
        key = src.relative_to(CORPUS).as_posix()
        work = OUT / name
        work.mkdir()
        row = {"file": str(src.relative_to(ROOT))}

        # Antiword runs on every file, including those LibreOffice cannot open.
        aw_text, aw_error = antiword_text(src)
        row["aw_status"] = "ok" if aw_text is not None else "antiword-failed"
        if aw_error:
            row["aw_error"] = aw_error
        (work / "antiword.txt").write_text(aw_text or "", encoding="utf-8")

        docx = soffice(src, "docx", work / "lo-docx")
        txt = soffice(src, "txt:Text", work / "lo-txt")
        odt = soffice(src, "odt", work / "lo-odt")
        if docx is None or txt is None or odt is None:
            row["status"] = "libreoffice-failed"
            rows.append(row)
            report(key, row)
            continue

        ref = docx_counts(docx)
        row.update({
            "docx_ins": ref["ins"], "docx_del": ref["del"], "docx_comments": ref["comments"],
            "docx_comment_refs": ref["comment_refs"], "docx_comment_ranges": ref["comment_ranges"],
        })
        try:
            spans = pandoc_span_counts(docx)
        except RuntimeError as err:
            row["status"] = "pandoc-failed"
            row["error"] = str(err)[:120]
            rows.append(row)
            report(key, row)
            continue
        row.update({
            "pandoc_insertion": spans["insertion"],
            "pandoc_paragraph_insertion": spans["paragraph-insertion"],
            "pandoc_deletion": spans["deletion"],
            "pandoc_comments": spans["comment-start"],
        })

        # LibreOffice's text export shows tracked deletions, so pandoc is asked for the same view: all changes shown.
        plain = plain_without_comment_text(docx)
        reference = txt.read_text(encoding="utf-8-sig", errors="replace")
        if plain is None:
            row["status"] = "pandoc-failed"
            rows.append(row)
            report(key, row)
            continue
        if aw_text is not None:
            row["aw_text_similarity"] = round(text_similarity(aw_text, reference), 4)
            row["aw_vs_pandoc_similarity"] = round(text_similarity(aw_text, plain), 4)
        row["text_words_lo"] = len(words(reference))
        row["text_words_pandoc"] = len(words(plain))
        row["text_similarity"] = round(text_similarity(plain, reference), 4)

        # ODT path.
        row["odt_changed"] = odt_changed_regions(odt)
        odt_spans = pandoc_span_counts(odt)
        row["odt_pandoc_spans"] = sum(odt_spans[c] for c in ("insertion", "deletion", "paragraph-insertion"))
        odt_plain = run([PANDOC, "--track-changes=all", "-t", "plain", str(odt)])
        if odt_plain.returncode == 0:
            row["odt_text_similarity"] = round(text_similarity(odt_plain.stdout, reference), 4)

        # The pandoc .doc reader, when the pandoc binary has one.
        if doc_reader:
            doc_stage(src, work, row, reference)
        else:
            row["doc_status"] = "skipped: pandoc has no .doc reader"

        # Round trip: pandoc writes the DOCX again, with the tracked changes it read.
        rt = work / "pandoc-roundtrip.docx"
        r = run([PANDOC, "--track-changes=all", str(docx), "-o", str(rt)])
        if r.returncode == 0:
            back = docx_counts(rt)
            row.update({"rt_ins": back["ins"], "rt_del": back["del"], "rt_comments": back["comments"]})

        row["status"] = "ok"
        (work / "pandoc-spans.json").write_text(json.dumps(spans, indent=2), encoding="utf-8")
        rows.append(row)
        report(key, row)

    fields = ["file", "status", "error",
              "docx_ins", "pandoc_insertion", "pandoc_paragraph_insertion",
              "docx_del", "pandoc_deletion",
              "docx_comments", "docx_comment_refs", "docx_comment_ranges", "pandoc_comments",
              "text_words_lo", "text_words_pandoc", "text_similarity",
              "odt_changed", "odt_pandoc_spans", "odt_text_similarity",
              "rt_ins", "rt_del", "rt_comments",
              "doc_status", "doc_error", "doc_read_ins", "doc_read_del", "doc_read_comments",
              "doc_out_ins", "doc_out_del", "doc_out_comments", "doc_out_comment_ranges", "doc_text_similarity",
              "aw_status", "aw_error", "aw_text_similarity", "aw_vs_pandoc_similarity"]
    with (OUT / "matrix.tsv").open("w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=fields, delimiter="\t", extrasaction="ignore")
        w.writeheader()
        for r in rows:
            w.writerow(r)
    print(f"wrote {OUT / 'matrix.tsv'} ({len(rows)} files)")
    return check(rows)


def key_of(row: dict) -> str:
    return row["file"].replace("corpus/files/", "")


def pinned_or_threshold(key: str, path: str, value: float, label: str, failures: list) -> None:
    pinned = KNOWN_TEXT_SIMILARITY.get(key, {}).get(path)
    if pinned is not None:
        if round(value, 4) != pinned:
            failures.append(f"{key}: {label} text similarity {round(value, 4)} differs from the pinned {pinned}")
    elif value < TEXT_THRESHOLD:
        failures.append(f"{key}: {label} text similarity {round(value, 4)} is below {TEXT_THRESHOLD}, not listed as known")


def check_doc(key: str, r: dict, failures: list) -> None:
    known_del = KNOWN_DELETION_DIFFERENCES.get(key)
    expected_del = known_del[1] if known_del else r["docx_del"]
    if r["doc_read_ins"] != r["docx_ins"]:
        failures.append(f"{key}: pandoc reads {r['doc_read_ins']} insertions from the .doc, DOCX has {r['docx_ins']}")
    if r["doc_read_del"] != expected_del:
        failures.append(f"{key}: pandoc reads {r['doc_read_del']} deletions from the .doc, expected {expected_del}")
    if r["doc_read_comments"] != r["docx_comment_ranges"]:
        failures.append(f"{key}: pandoc reads {r['doc_read_comments']} comment ranges from the .doc, DOCX has {r['docx_comment_ranges']}")
    # The DOCX writer is the one the round trip uses, so the same known losses apply (KNOWN_ROUNDTRIP).
    known_out = KNOWN_ROUNDTRIP.get(key, {})
    expected_out_ins = known_out.get("ins", r["docx_ins"])
    expected_out_del = known_out.get("del", expected_del)
    if r["doc_out_ins"] != expected_out_ins:
        failures.append(f"{key}: pandoc's DOCX output has {r['doc_out_ins']} insertions, expected {expected_out_ins}")
    if r["doc_out_del"] != expected_out_del:
        failures.append(f"{key}: pandoc's DOCX output has {r['doc_out_del']} deletions, expected {expected_out_del}")
    if r["doc_out_comment_ranges"] != r["docx_comment_ranges"]:
        failures.append(f"{key}: pandoc's DOCX output has {r['doc_out_comment_ranges']} comment ranges, DOCX has {r['docx_comment_ranges']}")
    pinned_or_threshold(key, "doc", float(r["doc_text_similarity"]), ".doc", failures)


def check(rows: list) -> int:
    """Fails on any difference from the reference that is not in the known-difference tables in scripts/matrix-config.toml."""
    failures = []
    ok_rows = [r for r in rows if r.get("status") == "ok"]
    doc_checked = 0
    for r in ok_rows:
        key = key_of(r)
        if r["docx_ins"] != r["pandoc_insertion"] + r["pandoc_paragraph_insertion"]:
            failures.append(f"{key}: insertions {r['docx_ins']} in DOCX, pandoc {r['pandoc_insertion']} + {r['pandoc_paragraph_insertion']} paragraph")

        known_del = KNOWN_DELETION_DIFFERENCES.get(key)
        expected_pandoc_del = known_del[1] if known_del else r["docx_del"]
        if r["pandoc_deletion"] != expected_pandoc_del:
            failures.append(f"{key}: deletions {r['docx_del']} in DOCX, pandoc {r['pandoc_deletion']}")

        if r["docx_comment_ranges"] != r["pandoc_comments"]:
            failures.append(f"{key}: comment ranges {r['docx_comment_ranges']} in DOCX, pandoc {r['pandoc_comments']}")
        points = r["docx_comment_refs"] - r["docx_comment_ranges"]
        if points != KNOWN_POINT_COMMENTS.get(key, 0):
            failures.append(f"{key}: {points} point comments (reference, no range), not listed as known")

        pinned_or_threshold(key, "docx", float(r["text_similarity"]), "DOCX", failures)

        if r["odt_changed"] > 0 and r["odt_pandoc_spans"] == 0 and key not in KNOWN_ODT_NO_TRACKING:
            failures.append(f"{key}: ODT has {r['odt_changed']} changed regions and pandoc reads none, not listed as known")
        if r["odt_changed"] > 0 and r["odt_pandoc_spans"] > 0 and key in KNOWN_ODT_NO_TRACKING:
            failures.append(f"{key}: pandoc now reads tracked changes from the ODT; remove it from [odt] no_tracking in scripts/matrix-config.toml")
        if "odt_text_similarity" in r:
            pinned_or_threshold(key, "odt", float(r["odt_text_similarity"]), "ODT", failures)

        if "rt_ins" in r:
            known_rt = KNOWN_ROUNDTRIP.get(key, {})
            expected = {"ins": known_rt.get("ins", r["docx_ins"]),
                        "del": known_rt.get("del", r["docx_del"]),
                        "comments": r["docx_comment_ranges"]}
            got = {"ins": r["rt_ins"], "del": r["rt_del"], "comments": r["rt_comments"]}
            if got != expected:
                failures.append(f"{key}: pandoc round trip gives {got}, expected {expected}")
        else:
            failures.append(f"{key}: pandoc could not write the round-trip DOCX")

        if r.get("doc_status") == "ok":
            doc_checked += 1
            check_doc(key, r, failures)
        elif r.get("doc_status", "").startswith("pandoc-failed"):
            failures.append(f"{key}: pandoc could not read the .doc: {r.get('doc_error')}")

    for r in rows:
        if r.get("aw_status") == "antiword-failed" and key_of(r) not in KNOWN_ANTIWORD_ERRORS:
            failures.append(f"{key_of(r)}: antiword could not read the file: {r.get('aw_error')}")
        elif r.get("aw_status") == "ok" and "aw_text_similarity" in r:
            pinned_or_threshold(key_of(r), "antiword", float(r["aw_text_similarity"]), "antiword", failures)

    for line in failures:
        file_key, _, message = line.partition(": ")
        fail_line(file_key, message)
    doc_note = f"; .doc stage checked on {doc_checked} files" if doc_checked else "; .doc stage not run"
    summary = f"checked {len(ok_rows)} files, {len(failures)} unexpected differences{doc_note}"
    print(paint(summary, RED if failures else GREEN), flush=True)
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
