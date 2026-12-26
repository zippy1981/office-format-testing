#!/usr/bin/env python3
# Pandoc test matrix (Phase 3). For each readable Word binary file under corpus/files:
#   1. LibreOffice converts the .doc to DOCX (the input for pandoc) and to plain text (the reference text).
#   2. Pandoc reads the DOCX with --track-changes=all, as JSON, and the script counts the spans it marks
#      as insertions, deletions, paragraph insertions, and comments.
#   3. The same DOCX gives reference counts: w:ins and w:del elements and comments in word/comments.xml.
#   4. Pandoc reads the DOCX as plain text with --track-changes=accept, and the words are compared with
#      LibreOffice's text. Differences are recorded, not judged.
#
# Pandoc and LibreOffice are both baselines to check, not oracles. Run inside the dev container.
# Outputs go to artifacts/pandoc (gitignored). Corpus files are only passed to soffice and pandoc as data.

import csv
import difflib
import json
import re
import shutil
import subprocess
import sys
import zipfile
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
CORPUS = ROOT / "corpus" / "files"
OUT = ROOT / "artifacts" / "pandoc"
TIMEOUT = 300
SPAN_CLASSES = ("insertion", "deletion", "paragraph-insertion", "paragraph-deletion", "comment-start")


def run(cmd):
    return subprocess.run(cmd, capture_output=True, text=True, timeout=TIMEOUT)


def soffice(src: Path, fmt: str, outdir: Path) -> Path | None:
    outdir.mkdir(parents=True, exist_ok=True)
    r = run(["soffice", "--headless", "--norestore", "--convert-to", fmt, "--outdir", str(outdir), str(src)])
    produced = outdir / (src.stem + "." + fmt.split(":")[0])
    return produced if r.returncode == 0 and produced.exists() else None


def ooxml_counts(docx: Path) -> dict:
    with zipfile.ZipFile(docx) as z:
        xml = z.read("word/document.xml").decode("utf-8", "replace")
        comments = z.read("word/comments.xml").decode("utf-8", "replace") if "word/comments.xml" in z.namelist() else ""
    return {
        "docx_ins": len(re.findall(r"<w:ins[ >/]", xml)),
        "docx_del": len(re.findall(r"<w:del[ >/]", xml)),
        "docx_comments": len(re.findall(r"<w:comment[ >]", comments)),
        # Pandoc builds a comment span only from a commentRangeStart, so a comment with only a reference is not counted.
        "docx_comment_ranges": len(re.findall(r"<w:commentRangeStart[ >/]", xml)),
    }


def span_counts(docx: Path) -> Counter:
    r = run(["pandoc", "--track-changes=all", "-t", "json", str(docx)])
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


# Pandoc draws tables with dash rules and writes an image as "[]". LibreOffice's text has neither, so these are
# dropped before the comparison. Raw word counts are still recorded.
# Pandoc writes the text of each comment inside its comment-start span. LibreOffice's text does not have it,
# so the span content is emptied before the plain text is written. The comment markers are still counted above.
def plain_without_comment_text(docx: Path) -> str | None:
    r = run(["pandoc", "--track-changes=all", "-t", "json", str(docx)])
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
    out = subprocess.run(["pandoc", "-f", "json", "-t", "plain"], input=json.dumps(doc), capture_output=True, text=True, timeout=TIMEOUT)
    return out.stdout if out.returncode == 0 else None


def words(text: str) -> list[str]:
    text = text.replace("[]", " ")
    # List markers differ (pandoc "-" and "1."; LibreOffice "•" and "1)"), so markers are dropped too.
    return [w for w in re.findall(r"\S+", text) if not re.fullmatch(r"[-=|+:•]+|\(?\d+[.)]|[.)]+", w)]


# Compares characters, not words, with whitespace removed: a word split by a placeholder still matches.
def text_similarity(pandoc_text: str, reference_text: str) -> float:
    a = "".join(words(pandoc_text))
    b = "".join(words(reference_text))
    return difflib.SequenceMatcher(None, a, b, autojunk=False).ratio()


def main() -> int:
    if OUT.exists():
        shutil.rmtree(OUT)
    OUT.mkdir(parents=True)
    rows = []
    for src in sorted(CORPUS.rglob("*.doc")):
        name = f"{src.parent.name}__{src.stem}"
        work = OUT / name
        work.mkdir()
        row = {"file": str(src.relative_to(ROOT))}
        docx = soffice(src, "docx", work / "lo-docx")
        txt = soffice(src, "txt:Text", work / "lo-txt")
        if docx is None or txt is None:
            row["status"] = "libreoffice-failed"
            rows.append(row)
            print(name, row["status"], flush=True)
            continue

        ref = ooxml_counts(docx)
        row.update(ref)
        try:
            spans = span_counts(docx)
        except RuntimeError as err:
            row["status"] = "pandoc-failed"
            row["error"] = str(err)[:120]
            rows.append(row)
            print(name, row["status"], flush=True)
            continue
        row.update({
            "pandoc_insertion": spans["insertion"],
            "pandoc_paragraph_insertion": spans["paragraph-insertion"],
            "pandoc_deletion": spans["deletion"],
            "pandoc_comments": spans["comment-start"],
        })

        # LibreOffice's text export shows tracked deletions, so pandoc is asked for the same view: all changes shown.
        plain = plain_without_comment_text(docx)
        if plain is None:
            row["status"] = "pandoc-failed"
            rows.append(row)
            print(name, row["status"], flush=True)
            continue
        # LibreOffice writes a UTF-8 byte-order mark at the start of its text export.
        reference = txt.read_text(encoding="utf-8-sig", errors="replace")
        row["text_words_pandoc"] = len(words(plain))
        row["text_words_lo"] = len(words(reference))
        row["text_similarity"] = round(text_similarity(plain, reference), 4)
        row["status"] = "ok"
        (work / "pandoc-spans.json").write_text(json.dumps(spans, indent=2), encoding="utf-8")
        rows.append(row)
        print(name, row["status"], row["text_similarity"], flush=True)

    fields = ["file", "status", "error", "docx_ins", "pandoc_insertion", "pandoc_paragraph_insertion",
              "docx_del", "pandoc_deletion", "docx_comments", "docx_comment_ranges", "pandoc_comments",
              "text_words_lo", "text_words_pandoc", "text_similarity"]
    with (OUT / "matrix.tsv").open("w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=fields, delimiter="\t", extrasaction="ignore")
        w.writeheader()
        for r in rows:
            w.writerow(r)
    print(f"wrote {OUT / 'matrix.tsv'} ({len(rows)} files)")
    return check(rows)


# Known differences, each with its reason. A difference not listed here fails the check.
#   MarkAuthorsTable.doc deletions: the DOCX has 5 w:del. Pandoc reports 4 spans. One is a single-space deletion by
#   BSanders, which pandoc does not report as a span (inferred by elimination). The "i" and "le" deletions were already
#   one run in LibreOffice's DOCX (L6, docs/libreoffice/issues.md, issue #21).
KNOWN_DELETION_DIFFERENCES = {"poi/MarkAuthorsTable.doc": (5, 4)}
TEXT_THRESHOLD = 0.98


def check(rows: list) -> int:
    """Fails when a file's insertions, deletions, comments or text differ from the reference, except as listed above."""
    failures = []
    for r in rows:
        if r.get("status") != "ok":
            continue
        name = r["file"].replace("corpus/files/", "")
        ins_ok = r["docx_ins"] == r["pandoc_insertion"] + r["pandoc_paragraph_insertion"]
        if not ins_ok:
            failures.append(f"{name}: insertions {r['docx_ins']} in DOCX, pandoc {r['pandoc_insertion']} + {r['pandoc_paragraph_insertion']} paragraph")
        known = KNOWN_DELETION_DIFFERENCES.get(name.replace("corpus/files/", ""))
        expected_del = known[0] if known else r["docx_del"]
        if r["docx_del"] == expected_del and r["pandoc_deletion"] != (known[1] if known else r["docx_del"]):
            failures.append(f"{name}: deletions {r['docx_del']} in DOCX, pandoc {r['pandoc_deletion']}")
        if r["docx_comment_ranges"] != r["pandoc_comments"]:
            failures.append(f"{name}: comment ranges {r['docx_comment_ranges']} in DOCX, pandoc {r['pandoc_comments']}")
        if float(r["text_similarity"]) < TEXT_THRESHOLD:
            failures.append(f"{name}: text similarity {r['text_similarity']} is below {TEXT_THRESHOLD}")
    for line in failures:
        print("FAIL", line)
    print(f"checked {sum(1 for r in rows if r.get('status') == 'ok')} files, {len(failures)} unexpected differences")
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
