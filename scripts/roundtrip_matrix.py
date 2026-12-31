#!/usr/bin/env python3
# Round-trip matrix for Word binary files (Phase 2, plan section "Phase 2").
#
# For each .doc under corpus/files, the script converts the file through LibreOffice
# and back to .doc along two paths:
#   A: doc -> docx -> doc
#   B: doc -> odt  -> doc
# It dumps the original and each final .doc with OfficeDump and compares them. It
# also counts the revision marks inside each intermediate file (w:ins/w:del in DOCX,
# text:changed-region in ODT), so the intermediate formats are checked too, even though
# OfficeDump only reads .doc.
#
# LibreOffice is the baseline converter. Its output is checked, not trusted.
# Run inside the dev container. Outputs go to artifacts/roundtrip (gitignored).
# Downloaded corpus files are untrusted: they are only passed to soffice and OfficeDump
# as data, never run.

import csv
import json
import os
import re
import shutil
import subprocess
import sys
import zipfile
from pathlib import Path

from matrix_common import ok_line, skip_line

ROOT = Path(__file__).resolve().parent.parent
CORPUS = ROOT / "corpus" / "files"
OUT = ROOT / "artifacts" / "roundtrip"
DUMP = ROOT / "tools" / "OfficeDump" / "bin" / "Release" / "net10.0" / "OfficeDump.dll"
TIMEOUT = 300


def run(cmd, **kw):
    return subprocess.run(cmd, capture_output=True, text=True, timeout=TIMEOUT, **kw)


def soffice(src: Path, fmt: str, outdir: Path) -> Path | None:
    outdir.mkdir(parents=True, exist_ok=True)
    r = run(["soffice", "--headless", "--norestore", "--convert-to", fmt, "--outdir", str(outdir), str(src)])
    produced = outdir / (src.stem + "." + fmt.split(":")[0])
    if r.returncode != 0 or not produced.exists():
        return None
    return produced


def dump(path: Path) -> dict | None:
    # The tool exits 1 when the file cannot be read, but it still prints the report with an error field.
    r = run(["dotnet", str(DUMP), str(path)])
    if not r.stdout.strip():
        return None
    try:
        return json.loads(r.stdout)
    except json.JSONDecodeError:
        return None


def count_docx_marks(path: Path) -> tuple[int, int]:
    with zipfile.ZipFile(path) as z:
        xml = z.read("word/document.xml").decode("utf-8", "replace")
    return len(re.findall(r"<w:ins[ >/]", xml)), len(re.findall(r"<w:del[ >/]", xml))


def count_odt_marks(path: Path) -> int:
    with zipfile.ZipFile(path) as z:
        xml = z.read("content.xml").decode("utf-8", "replace")
    return len(re.findall(r"<text:changed-region[ >]", xml))


def marks(report: dict) -> tuple[int, int]:
    revs = report.get("revisions") or []
    return (sum(1 for r in revs if r.get("kind") == "insertion"),
            sum(1 for r in revs if r.get("kind") == "deletion"))


def comment_key(report: dict) -> list:
    return sorted((c.get("author") or "", c.get("text") or "") for c in report.get("comments") or [])


# Binary Excel and PowerPoint files: each goes through one OOXML and one ODF format and back.
# Comments are the only content compared here: cell comments for .xls, slide comments for .ppt.
BINARY_PATHS = {
    ".xls": (("A", "xlsx", "xls:MS Excel 97"), ("B", "ods", "xls:MS Excel 97")),
    ".ppt": (("A", "pptx", "ppt:MS PowerPoint 97"), ("B", "odp", "ppt:MS PowerPoint 97")),
}


def comment_list(report: dict) -> list:
    items = report.get("cellComments") or report.get("slideComments") or []
    return sorted((c.get("author") or "", c.get("text") or "") for c in items)


def run_binary(rows_out: list) -> None:
    for src in sorted(p for p in CORPUS.rglob("*") if p.suffix.lower() in BINARY_PATHS):
        name = f"{src.parent.name}__{src.stem}"
        key = src.relative_to(CORPUS).as_posix()
        work = OUT / name
        work.mkdir(parents=True, exist_ok=True)
        row = {"file": str(src.relative_to(ROOT)), "orig_status": ""}
        orig_copy = work / ("orig" + src.suffix.lower())
        shutil.copy(src, orig_copy)
        orig = dump(orig_copy)
        if orig is None or orig.get("error"):
            row["orig_status"] = "unreadable"
            row["orig_error"] = (orig or {}).get("error", "no output")
            rows_out.append(row)
            skip_line(key, "OfficeDump could not read it: " + (orig or {}).get("error", "no output"))
            continue
        row["orig_status"] = "ok"
        o_comments = comment_list(orig)
        row["orig_comments"] = len(o_comments)
        for label, mid_fmt, final_fmt in BINARY_PATHS[src.suffix.lower()]:
            mid = soffice(orig_copy, mid_fmt, work / f"{label}-{mid_fmt}")
            if mid is None:
                row[f"{label}_status"] = "soffice-failed"
                continue
            final = soffice(mid, final_fmt, work / f"{label}-final")
            if final is None:
                row[f"{label}_status"] = "back-to-binary-failed"
                continue
            report = dump(final)
            if report is None or report.get("error"):
                row[f"{label}_status"] = "dump-failed"
                continue
            (work / f"{label}-final.json").write_text(json.dumps(report, indent=2, ensure_ascii=False), encoding="utf-8")
            f_comments = comment_list(report)
            row.update({
                f"{label}_status": "ok",
                f"{label}_comments": len(f_comments),
                f"{label}_comments_equal": f_comments == o_comments,
                f"{label}_authors_equal": sorted(a for a, _ in f_comments) == sorted(a for a, _ in o_comments),
            })
        rows_out.append(row)
        report_status(key, row)


def report_status(key: str, row: dict) -> None:
    """OK when both round trips ran, otherwise a yellow skip naming the step that did not run."""
    a, b = row.get("A_status"), row.get("B_status")
    if a == "ok" and b == "ok":
        ok_line(key, "A (xlsx/pptx) and B (ods/odp) round trips ran")
    else:
        skip_line(key, f"round trip not run: A {a}, B {b}")


def main() -> int:
    if not DUMP.exists():
        print(f"missing {DUMP}; build tools/OfficeDump first", file=sys.stderr)
        return 1
    if OUT.exists():
        shutil.rmtree(OUT)
    OUT.mkdir(parents=True)

    rows = []
    for src in sorted(CORPUS.rglob("*.doc")):
        name = f"{src.parent.name}__{src.stem}"
        key = src.relative_to(CORPUS).as_posix()
        work = OUT / name
        work.mkdir()
        row = {"file": str(src.relative_to(ROOT)), "orig_status": "", "path": ""}

        orig_copy = work / "orig.doc"
        shutil.copy(src, orig_copy)
        orig = dump(orig_copy)
        if orig is None or orig.get("error"):
            row["orig_status"] = "unreadable"
            row["orig_error"] = (orig or {}).get("error", "no output")
            rows.append(row)
            skip_line(key, "OfficeDump could not read it: " + (orig or {}).get("error", "no output"))
            continue
        if (orig.get("fib") or {}).get("fEncrypted"):
            row["orig_status"] = "encrypted"
            rows.append(row)
            skip_line(key, "encrypted; the round trip is not run")
            continue
        row["orig_status"] = "ok"
        (work / "orig.json").write_text(json.dumps(orig, indent=2, ensure_ascii=False), encoding="utf-8")
        o_ins, o_del = marks(orig)
        o_comments = comment_key(orig)
        row.update(orig_ins=o_ins, orig_del=o_del, orig_comments=len(o_comments))

        for label, mid_fmt, mid_ext in (("A", "docx", "docx"), ("B", "odt", "odt")):
            mid_dir = work / f"{label}-{mid_fmt}"
            mid = soffice(orig_copy, mid_fmt, mid_dir)
            if mid is None:
                row[f"{label}_status"] = "soffice-failed"
                continue
            if mid_ext == "docx":
                mid_ins, mid_del = count_docx_marks(mid)
                row[f"{label}_mid_ins"], row[f"{label}_mid_del"] = mid_ins, mid_del
            else:
                row[f"{label}_mid_changed"] = count_odt_marks(mid)

            final_dir = work / f"{label}-final"
            final = soffice(mid, "doc:MS Word 97", final_dir)
            if final is None:
                row[f"{label}_status"] = "back-to-doc-failed"
                continue
            report = dump(final)
            if report is None:
                row[f"{label}_status"] = "dump-failed"
                continue
            (work / f"{label}-final.json").write_text(json.dumps(report, indent=2, ensure_ascii=False), encoding="utf-8")
            f_ins, f_del = marks(report)
            row.update({
                f"{label}_status": "ok",
                f"{label}_ins": f_ins,
                f"{label}_del": f_del,
                f"{label}_comments": len(comment_key(report)),
                f"{label}_body_equal": report.get("body") == orig.get("body"),
                f"{label}_comments_equal": comment_key(report) == o_comments,
            })
        rows.append(row)
        report_status(key, row)

    fields = ["file", "orig_status", "orig_error", "orig_ins", "orig_del", "orig_comments",
              "A_status", "A_mid_ins", "A_mid_del", "A_ins", "A_del", "A_comments", "A_body_equal", "A_comments_equal",
              "B_status", "B_mid_changed", "B_ins", "B_del", "B_comments", "B_body_equal", "B_comments_equal"]
    with (OUT / "matrix.tsv").open("w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=fields, delimiter="\t", extrasaction="ignore")
        w.writeheader()
        for r in rows:
            w.writerow(r)
    print(f"wrote {OUT / 'matrix.tsv'} ({len(rows)} files)")

    binary_rows: list = []
    run_binary(binary_rows)
    bfields = ["file", "orig_status", "orig_error", "orig_comments",
               "A_status", "A_comments", "A_comments_equal", "A_authors_equal",
               "B_status", "B_comments", "B_comments_equal", "B_authors_equal"]
    with (OUT / "matrix-binary.tsv").open("w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=bfields, delimiter="\t", extrasaction="ignore")
        w.writeheader()
        for r in binary_rows:
            w.writerow(r)
    print(f"wrote {OUT / 'matrix-binary.tsv'} ({len(binary_rows)} files)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
