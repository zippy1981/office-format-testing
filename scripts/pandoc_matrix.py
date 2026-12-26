#!/usr/bin/env python3
# Pandoc test matrix (Phase 3). For each readable Word binary file under corpus/files:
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
#
# Pandoc and LibreOffice are both baselines to check, not oracles. check() fails the run on any difference that is
# not listed in the known-difference tables below. Run inside the dev container.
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
TEXT_THRESHOLD = 0.98

# Known differences, each with its reason. Keys are "<source folder>/<file name>". A difference not listed fails.
#   Deletions: MarkAuthorsTable has 5 w:del. Pandoc reports 4 spans. The "i" and "le" deletions were already one run in
#   LibreOffice's DOCX (L6, issue #21). The fifth is a single-space deletion by BSanders, which pandoc does not report
#   (inferred by elimination).
KNOWN_DELETION_DIFFERENCES = {"poi/MarkAuthorsTable.doc": (5, 4)}
#   Point comments: comments with a reference but no range. Pandoc only makes spans from ranges, so these are not read.
KNOWN_POINT_COMMENTS = {"poi/MarkAuthorsTable.doc": 3, "libreoffice/comments-nested.doc": 1}
#   Pandoc's ODT reader reads no tracked changes at all (spans are 0 for any ODT with changed regions).
#   Round trip: pandoc's DOCX writer drops the paragraph-mark insertion and merges the adjacent deletions, so the
#   counts after pandoc's DOCX output are fixed here. Comments written back are the ranges that pandoc read.
KNOWN_ROUNDTRIP = {"poi/MarkAuthorsTable.doc": {"ins": 8, "del": 4}}
#   ODT files that have changed regions, where pandoc reads no tracked changes from the ODT. Any other file with changes
#   in its ODT must show pandoc spans.
KNOWN_ODT_NO_TRACKING = {"poi/MarkAuthorsTable.doc"}
#   ODT text similarity that is known to be below the threshold: L7, LibreOffice's ODT export drops the merge-field text.
KNOWN_ODT_TEXT = {"libreoffice/mailmerge.doc": 0.5}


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


def pandoc_span_counts(path: Path) -> Counter:
    r = run(["pandoc", "--track-changes=all", "-t", "json", str(path)])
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


def plain_without_comment_text(path: Path) -> str | None:
    # Pandoc writes the text of each comment inside its comment-start span. LibreOffice's text does not have it, so the
    # span content is emptied before the plain text is written. The comment markers are counted separately.
    r = run(["pandoc", "--track-changes=all", "-t", "json", str(path)])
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


# List markers and table rules differ between pandoc and LibreOffice, and an image is "[]" in pandoc only.
def words(text: str) -> list[str]:
    text = text.replace("[]", " ")
    return [w for w in re.findall(r"\S+", text) if not re.fullmatch(r"[-=|+:•]+|\(?\d+[.)]|[.)]+", w)]


# Compares characters, not words, with whitespace removed: a word split by a placeholder still matches.
def text_similarity(a_text: str, b_text: str) -> float:
    a = "".join(words(a_text))
    b = "".join(words(b_text))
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
        odt = soffice(src, "odt", work / "lo-odt")
        if docx is None or txt is None or odt is None:
            row["status"] = "libreoffice-failed"
            rows.append(row)
            print(name, row["status"], flush=True)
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
        reference = txt.read_text(encoding="utf-8-sig", errors="replace")
        if plain is None:
            row["status"] = "pandoc-failed"
            rows.append(row)
            print(name, row["status"], flush=True)
            continue
        row["text_words_lo"] = len(words(reference))
        row["text_words_pandoc"] = len(words(plain))
        row["text_similarity"] = round(text_similarity(plain, reference), 4)

        # ODT path.
        row["odt_changed"] = odt_changed_regions(odt)
        odt_spans = pandoc_span_counts(odt) if odt else Counter()
        row["odt_pandoc_spans"] = sum(odt_spans[c] for c in ("insertion", "deletion", "paragraph-insertion"))
        odt_plain = run(["pandoc", "--track-changes=all", "-t", "plain", str(odt)])
        if odt_plain.returncode == 0:
            row["odt_text_similarity"] = round(text_similarity(odt_plain.stdout, reference), 4)

        # Round trip: pandoc writes the DOCX again, with the tracked changes it read.
        rt = work / "pandoc-roundtrip.docx"
        r = run(["pandoc", "--track-changes=all", str(docx), "-o", str(rt)])
        if r.returncode == 0:
            back = docx_counts(rt)
            row.update({"rt_ins": back["ins"], "rt_del": back["del"], "rt_comments": back["comments"]})

        row["status"] = "ok"
        (work / "pandoc-spans.json").write_text(json.dumps(spans, indent=2), encoding="utf-8")
        rows.append(row)
        print(name, row["status"], row["text_similarity"], flush=True)

    fields = ["file", "status", "error",
              "docx_ins", "pandoc_insertion", "pandoc_paragraph_insertion",
              "docx_del", "pandoc_deletion",
              "docx_comments", "docx_comment_refs", "docx_comment_ranges", "pandoc_comments",
              "text_words_lo", "text_words_pandoc", "text_similarity",
              "odt_changed", "odt_pandoc_spans", "odt_text_similarity",
              "rt_ins", "rt_del", "rt_comments"]
    with (OUT / "matrix.tsv").open("w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=fields, delimiter="\t", extrasaction="ignore")
        w.writeheader()
        for r in rows:
            w.writerow(r)
    print(f"wrote {OUT / 'matrix.tsv'} ({len(rows)} files)")
    return check(rows)


def key_of(row: dict) -> str:
    return row["file"].replace("corpus/files/", "")


def check(rows: list) -> int:
    """Fails on any difference from the reference that is not in the known-difference tables above."""
    failures = []
    ok_rows = [r for r in rows if r.get("status") == "ok"]
    for r in ok_rows:
        key = key_of(r)
        ins_expected = r["docx_ins"]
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

        if float(r["text_similarity"]) < TEXT_THRESHOLD:
            failures.append(f"{key}: text similarity {r['text_similarity']} is below {TEXT_THRESHOLD}")

        if r["odt_changed"] > 0 and r["odt_pandoc_spans"] == 0 and key not in KNOWN_ODT_NO_TRACKING:
            failures.append(f"{key}: ODT has {r['odt_changed']} changed regions and pandoc reads none, not listed as known")
        if r["odt_changed"] > 0 and r["odt_pandoc_spans"] > 0 and key in KNOWN_ODT_NO_TRACKING:
            failures.append(f"{key}: pandoc now reads tracked changes from the ODT; remove it from KNOWN_ODT_NO_TRACKING")
        odt_sim = float(r.get("odt_text_similarity", 0.0))
        if key in KNOWN_ODT_TEXT:
            if round(odt_sim, 4) != KNOWN_ODT_TEXT[key]:
                failures.append(f"{key}: ODT text similarity {odt_sim} differs from the known {KNOWN_ODT_TEXT[key]}")
        elif odt_sim < TEXT_THRESHOLD:
            failures.append(f"{key}: ODT text similarity {odt_sim} is below {TEXT_THRESHOLD}")

        if "rt_ins" in r:
            known_rt = KNOWN_ROUNDTRIP.get(key, {})
            expected = {"ins": known_rt.get("ins", ins_expected),
                        "del": known_rt.get("del", r["docx_del"]),
                        "comments": r["docx_comment_ranges"]}
            got = {"ins": r["rt_ins"], "del": r["rt_del"], "comments": r["rt_comments"]}
            if got != expected:
                failures.append(f"{key}: pandoc round trip gives {got}, expected {expected}")
        else:
            failures.append(f"{key}: pandoc could not write the round-trip DOCX")

    for line in failures:
        print("FAIL", line)
    print(f"checked {len(ok_rows)} files, {len(failures)} unexpected differences")
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
