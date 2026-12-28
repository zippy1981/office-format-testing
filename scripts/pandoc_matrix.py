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
# known-difference tables below, each with its reason. PANDOC_BIN selects the pandoc binary (default: pandoc).
# Outputs go to artifacts/pandoc (gitignored). Corpus files are only passed to soffice and pandoc as data.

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

ROOT = Path(__file__).resolve().parent.parent
CORPUS = ROOT / "corpus" / "files"
OUT = ROOT / "artifacts" / "pandoc"
TIMEOUT = 300
PANDOC = os.environ.get("PANDOC_BIN", "pandoc")
ANTIWORD = os.environ.get("ANTIWORD_BIN", "antiword")
SPAN_CLASSES = ("insertion", "deletion", "paragraph-insertion", "paragraph-deletion", "comment-start")
TEXT_THRESHOLD = 0.98

# Known differences, each with its reason. Keys are "<source folder>/<file name>". A difference not listed fails.
#   Deletions: MarkAuthorsTable has 5 w:del. Pandoc reports 4 spans. The "i" and "le" deletions were already one run in
#   LibreOffice's DOCX (L6, issue #21). The fifth is a single-space deletion by BSanders, which pandoc does not report
#   (inferred by elimination).
#   Deletions in LibreOffice's DOCX that pandoc does not read (not analysed yet): (DOCX count, pandoc count).
KNOWN_DELETION_DIFFERENCES = {
    "poi/MarkAuthorsTable.doc": (5, 4),
    "tika/testControlCharacters.doc": (6, 3),
    "tika/testWORD_2006ml.doc": (15, 12),
}
#   Point comments: comments with a reference but no range. Pandoc only makes spans from ranges, so these are not read.
KNOWN_POINT_COMMENTS = {
    "poi/MarkAuthorsTable.doc": 3,
    "libreoffice/comments-nested.doc": 1,
    "tika/testWORD_numbered_list.doc": 1,  # not analysed yet
}
#   Round trip: pandoc's DOCX writer drops the paragraph-mark insertion and merges the adjacent deletions.
KNOWN_ROUNDTRIP = {
    "poi/MarkAuthorsTable.doc": {"ins": 8, "del": 4},
    "tika/testControlCharacters.doc": {"del": 3},  # the DOCX writer drops deletions (not analysed yet)
    "tika/testWORD_2006ml.doc": {"ins": 3, "del": 12},  # the DOCX writer drops an insertion and deletions (not analysed yet)
}
#   ODT files with changed regions that pandoc's ODT reader does not read as tracked changes. Its ODT reader reads no
#   insertion or deletion marks, and drops the text of a tracked deletion (changes.doc).
KNOWN_ODT_NO_TRACKING = {
    "poi/MarkAuthorsTable.doc", "pandoc/changes.doc",
    "tika/testControlCharacters.doc", "tika/testWORD_2006ml.doc", "tika/testWORD_features.doc",
}
#   Text similarity that is below TEXT_THRESHOLD, pinned to four decimals per path ("docx", "odt", "doc"). A value that
#   moves fails the check, so a change in one of these files is seen. The reasons are written where the difference is
#   known; the others are listed as not yet explained.
# Reason shared by the pins recorded from CI (pandoc 3.7.0.2, LibreOffice 26.2.7.3).
CI = ("The pin is the value from CI (pandoc 3.7.0.2, LibreOffice 26.2.7.3). The dev container's versions "
      "(pandoc 3.1.3, LibreOffice 24.2.7.2) give a different value; the cause is not analysed.")
#   Files antiword 0.37 refuses, with the reason. The dump reads the Word 97 files among them (FIB wIdent 0xA5EC), so a
#   refusal is antiword's limit and not a bad file. The reason is written where it is known.
ENCRYPTED = "encrypted: antiword does not decrypt, and LibreOffice reads no text either"
TOO_SMALL = ("antiword reports the text stream as too small. The dump reads the file (FIB wIdent 0xA5EC); the cause in "
             "antiword is not investigated")
KNOWN_ANTIWORD_ERRORS: dict[str, str] = {
    "poi/PasswordProtected.doc": ENCRYPTED,
    "poi/password_password_cryptoapi.doc": ENCRYPTED,
    "tika/testWORD_protected_passtika.doc": ENCRYPTED,
    "libreoffice/redline-1.doc": "LibreOffice also fails on this file (libreoffice-failed), and antiword says it is not a "
                                 "Word document.",
    "ms-office-created/Office 97 On Reactos Saved as Word 6.0.doc": "RTF saved under a .doc name (a Word 6.0 save, per the file name). "
                                 "Antiword refuses it as not a Word document, which is correct.",
    "tika/simple_lower_case.doc": "The stream is named 'worddocument' in lower case. Antiword looks up the exact name "
                                  "'WordDocument' and refuses the file. OpenMcdf finds the stream.",
    "tika/simple_upper_case.doc": "The stream is named 'WORDDOCUMENT' in upper case. Antiword looks up the exact name "
                                  "'WordDocument' and refuses the file. OpenMcdf finds the stream.",
    "tika/testWORD6.doc": "Word 6.0 file (FIB wIdent 0xA5DC). Antiword reads the Word 97 layout and reports the text stream "
                          "as too small. The dump reads it with Word6Reader (ADR PLT-0009).",
    "pandoc/changes.doc": TOO_SMALL,
    "pandoc/images.doc": TOO_SMALL,
    "pandoc/symbols.doc": TOO_SMALL,
    "pandoc/textbox.doc": TOO_SMALL,
    "tika/test.doc": TOO_SMALL,
    "tika/testWORD_tabular_symbol.doc": TOO_SMALL,
}
KNOWN_TEXT_SIMILARITY = {
    "libreoffice/mailmerge.doc": {
        "odt": 0.5,
        "reason": (
            "L7: LibreOffice's ODT export loses the merge-field text."
        ),
    },
    "tika/testWORD_phonetic.doc": {
        "docx": 0.0, "odt": 0.0, "antiword": 0.0,
        "reason": (
            "The phonetic guide is an EQ field. LibreOffice's text has the characters 東京, and the DOCX and ODT "
            "plain text from pandoc share none with it. Not analysed yet."
        ),
    },
    "pandoc/all.doc": {
        "docx": 0.9353, "odt": 0.9107, "antiword": 0.9399,
        "reason": (
            "Markup and glyphs are written differently: strikethrough as ~~, sub- and superscript as Unicode, "
            "footnote markers as [n], bullets as -. LibreOffice's text has plain text. The antiword value is "
            "pinned without analysis."
        ),
    },
    "pandoc/notes.doc": {
        "docx": 0.6257, "odt": 0.6062, "antiword": 0.615,
        "reason": (
            "LibreOffice's text export omits footnote and endnote bodies and shows only the reference marks. The "
            "antiword value is pinned without analysis."
        ),
    },
    "pandoc/symbols.doc": {
        "docx": 0.9291,
        "reason": "Symbol-font characters: pandoc's DOCX path maps them to Greek letters and symbols. LibreOffice's text "
                  "shows the font codes (abgd). " + CI,
    },
    "pandoc/images.doc": {
        "docx": 0.8613,
        "reason": "Images: " + CI,
    },
    "pandoc/textbox.doc": {
        "docx": 0.7674,
        "reason": "Text boxes: " + CI,
    },
    "pandoc/tables.doc": {
        "odt": 0.9074, "docx": 0.9266, "antiword": 0.9219,
        "reason": "pandoc's ODT reader drops the content of table:table-header-rows (the header rows). The DOCX reader "
                  "keeps them. The DOCX value: " + CI + " The antiword value is pinned without analysis.",
    },
    "pandoc/word95-lists.doc": {
        "docx": 0.8755, "odt": 0.8755, "antiword": 0.8755,
        "reason": (
            "Outline numbers differ: LibreOffice prints the sub-list as 4.1 to 4.5, pandoc numbers it 1 to 3 and "
            "1 to 2. Which is correct is not decided. The antiword value is pinned without analysis."
        ),
    },
    "pandoc/changes.doc": {
        "odt": 0.9308,
        "reason": (
            "pandoc's ODT reader drops the tracked deletion text (see KNOWN_ODT_NO_TRACKING)."
        ),
    },
    "abiword/fields.doc": {
        "odt": 0.9239, "antiword": 0.8812,
        "reason": (
            "Pinned at the observed value. The difference is not analysed yet."
        ),
    },
    "abiword/long_footnote.doc": {
        "docx": 0.0088, "odt": 0.0088, "antiword": 0.0088,
        "reason": (
            "LibreOffice's text export omits the body of the long footnote: 12 characters against antiword's "
            "3238. Pandoc's text matches antiword's exactly."
        ),
    },
    "tika/testControlCharacters.doc": {
        "odt": 0.3004, "antiword": 0.6428,
        "reason": (
            "Pinned at the observed value. The difference is not analysed yet."
        ),
    },
    "tika/testWORD.doc": {
        "docx": 0.9549, "odt": 0.9663,
        "reason": (
            "Pinned at the observed value. The difference is not analysed yet."
        ),
    },
    "tika/testWORD_2006ml.doc": {
        "docx": 0.8707, "odt": 0.8719, "antiword": 0.8842,
        "reason": (
            "Pinned at the observed value. The difference is not analysed yet."
        ),
    },
    "tika/testWORD_features.doc": {
        "odt": 0.9781,
        "reason": (
            "Pinned at the observed value. The difference is not analysed yet."
        ),
    },
    "tika/testWORD_listRestart.doc": {
        "docx": 0.8061, "odt": 0.8061, "antiword": 0.8571,
        "reason": (
            "Pinned at the observed value. The difference is not analysed yet."
        ),
    },
    "tika/testWORD_numbered_list.doc": {
        "docx": 0.8582, "odt": 0.915, "antiword": 0.8602,
        "reason": (
            "Pinned at the observed value. The difference is not analysed yet."
        ),
    },
    "tika/testWORD_override_list_numbering.doc": {
        "docx": 0.8093, "odt": 0.8058, "antiword": 0.8272,
        "reason": (
            "Pinned at the observed value. The difference is not analysed yet."
        ),
    },
    "tika/testWORD_various.doc": {
        "docx": 0.9425, "odt": 0.9497, "antiword": 0.9116,
        "reason": (
            "Pinned at the observed value. The difference is not analysed yet."
        ),
    },
    "libreoffice/commented-table.doc": {
        "antiword": 0.9444,
        "reason": (
            "Pinned at the observed value. The difference is not analysed yet."
        ),
    },
    "pandoc/fields.doc": {
        "antiword": 0.7205,
        "reason": (
            "Pinned at the observed value. The difference is not analysed yet."
        ),
    },
    "pandoc/lists.doc": {
        "antiword": 0.9638,
        "reason": (
            "Pinned at the observed value. The difference is not analysed yet."
        ),
    },
}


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
    r = run([PANDOC, "--list-input-formats"])
    return r.returncode == 0 and "doc" in r.stdout.split()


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


def main() -> int:
    if OUT.exists():
        shutil.rmtree(OUT)
    OUT.mkdir(parents=True)
    doc_reader = pandoc_has_doc_reader()
    print(f"pandoc: {PANDOC}; .doc reader: {'yes' if doc_reader else 'no (the .doc stage is skipped)'}", flush=True)
    rows = []
    for src in sorted(CORPUS.rglob("*.doc")):
        name = f"{src.parent.name}__{src.stem}"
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
        print(name, row["status"], row["text_similarity"], row.get("doc_status", ""), flush=True)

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
    """Fails on any difference from the reference that is not in the known-difference tables above."""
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
            failures.append(f"{key}: pandoc now reads tracked changes from the ODT; remove it from KNOWN_ODT_NO_TRACKING")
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
        print("FAIL", line)
    doc_note = f"; .doc stage checked on {doc_checked} files" if doc_checked else "; .doc stage not run"
    print(f"checked {len(ok_rows)} files, {len(failures)} unexpected differences{doc_note}")
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
