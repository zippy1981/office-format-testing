#!/usr/bin/env python3
# Reproductions of open pandoc issues about tracked changes, comments and hyperlinks in DOCX conversion, and the same
# documents run through LibreOffice. The documents are written here, from XML, so each one is exactly what the issue
# describes and is not a file downloaded from anywhere. They are written to artifacts/pandoc-repros (gitignored).
#
# Each case has an expected result (what a correct conversion gives) and two observations: pandoc's and LibreOffice's.
# A case is "reproduced" when pandoc's observation differs from the expected result. LibreOffice is a baseline: its
# observation is recorded beside pandoc's, not judged against it.
#
# Run in the dev container. Needs pandoc, LibreOffice and the system Python with the UNO bridge (python3-uno). The UNO
# part runs as a subprocess under /usr/bin/python3.

import csv
import json
import re
import shutil
import subprocess
import sys
import time
import zipfile
from pathlib import Path
from xml.sax.saxutils import escape

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "artifacts" / "pandoc-repros"
W = 'xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main" ' \
    'xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"'
REL_NS = "http://schemas.openxmlformats.org/officeDocument/2006/relationships"
DATE = "2024-01-01T00:00:00Z"


def run(cmd, **kw):
    return subprocess.run(cmd, capture_output=True, text=True, timeout=300, **kw)


# ---- DOCX writer -----------------------------------------------------------------------------------------------------

def r(text):
    return f'<w:r><w:t xml:space="preserve">{escape(text)}</w:t></w:r>'


def ins(i, inner):
    return f'<w:ins w:id="{i}" w:author="Reviewer" w:date="{DATE}">{inner}</w:ins>'


def dele(i, text):
    return (f'<w:del w:id="{i}" w:author="Reviewer" w:date="{DATE}"><w:r><w:delText xml:space="preserve">'
            f'{escape(text)}</w:delText></w:r></w:del>')


def cstart(i):
    return f'<w:commentRangeStart w:id="{i}"/>'


def cend(i):
    return f'<w:commentRangeEnd w:id="{i}"/><w:r><w:commentReference w:id="{i}"/></w:r>'


def para(inner, ppr=""):
    return f"<w:p>{ppr}{inner}</w:p>"


def comments_xml(comments, link_rid=None):
    items = []
    for i, (text, paragraph_inner) in enumerate(comments):
        body = paragraph_inner if paragraph_inner is not None else r(text)
        items.append(f'<w:comment w:id="{i}" w:author="Commenter" w:date="{DATE}" w:initials="C">'
                     f'<w:p>{body}</w:p></w:comment>')
    return f'<?xml version="1.0" encoding="UTF-8" standalone="yes"?><w:comments {W}>{"".join(items)}</w:comments>'


def write_docx(path: Path, body_paras: str, comments=None, comment_rels=None, doc_rels=None):
    doc_rel_items = ['<Relationship Id="rIdStyles" Type="%s/styles" Target="styles.xml"/>' % REL_NS]
    doc_rel_items = []
    if comments is not None:
        doc_rel_items.append(f'<Relationship Id="rIdC" Type="{REL_NS}/comments" Target="comments.xml"/>')
    for rid, target in (doc_rels or {}).items():
        doc_rel_items.append(f'<Relationship Id="{rid}" Type="{REL_NS}/hyperlink" Target="{escape(target)}" '
                             f'TargetMode="External"/>')
    parts = {
        "[Content_Types].xml": (
            '<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
            '<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">'
            '<Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>'
            '<Default Extension="xml" ContentType="application/xml"/>'
            '<Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.'
            'wordprocessingml.document.main+xml"/>'
            + ('<Override PartName="/word/comments.xml" ContentType="application/vnd.openxmlformats-officedocument.'
               'wordprocessingml.comments+xml"/>' if comments is not None else '')
            + '</Types>'),
        "_rels/.rels": (
            '<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
            '<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">'
            f'<Relationship Id="rId1" Type="{REL_NS}/officeDocument" Target="word/document.xml"/></Relationships>'),
        "word/document.xml": (
            f'<?xml version="1.0" encoding="UTF-8" standalone="yes"?><w:document {W}><w:body>{body_paras}'
            '</w:body></w:document>'),
        "word/_rels/document.xml.rels": (
            '<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
            '<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">'
            + "".join(doc_rel_items) + '</Relationships>'),
    }
    if comments is not None:
        parts["word/comments.xml"] = comments_xml(comments)
    if comment_rels:
        parts["word/_rels/comments.xml.rels"] = (
            '<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
            '<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">'
            + "".join(f'<Relationship Id="{rid}" Type="{REL_NS}/hyperlink" Target="{escape(t)}" TargetMode="External"/>'
                      for rid, t in comment_rels.items())
            + '</Relationships>')
    path.parent.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(path, "w", zipfile.ZIP_DEFLATED) as z:
        for name, data in parts.items():
            z.writestr(name, data)


# ---- cases -----------------------------------------------------------------------------------------------------------
# Each case: the issue, what a correct conversion gives, and how the pandoc observation is taken.

def build_cases(dirpath: Path) -> dict:
    cases = {}

    # #4787: comments with a reference and no range are dropped by pandoc.
    p = dirpath / "4787-point-comments.docx"
    write_docx(p, para(r("This is a sentence.") + '<w:r><w:commentReference w:id="0"/></w:r>'
                       + r(" More text.") + '<w:r><w:commentReference w:id="1"/></w:r>'),
               comments=[("First point comment", None), ("Second point comment", None)])
    cases["4787"] = {"file": p, "expected": "2 comment spans, with both comment texts",
                     "pandoc_check": "comments", "lo_check": "comments"}

    # #5887: a comment whose end is deleted.
    p = dirpath / "5887a-deleted-comment-end.docx"
    write_docx(p, para(cstart(0) + r("Hello ") + dele(1, "world") + cend(0)),
               comments=[("Comment on deleted end", None)])
    cases["5887a"] = {"file": p, "expected": "one comment-start and one comment-end",
                      "note": "constructed file; the report used a Word-made file that is not available",
                      "pandoc_check": "comment_pairs", "lo_check": "comments"}

    # #5887: a comment wrapped around a tracked insertion.
    p = dirpath / "5887b-comment-around-insertion.docx"
    write_docx(p, para(cstart(0) + ins(1, r("inserted")) + cend(0) + r(" tail")),
               comments=[("Comment on insertion", None)])
    cases["5887b"] = {"file": p, "expected": "one comment-start and one comment-end",
                      "note": "constructed file; the report used a Word-made file that is not available",
                      "pandoc_check": "comment_pairs", "lo_check": "comments"}

    # #12244: accepting a deleted paragraph mark must join the text with no space.
    p = dirpath / "12244-deleted-paragraph-mark.docx"
    mark = (f'<w:pPr><w:rPr><w:del w:id="2" w:author="Reviewer" w:date="{DATE}"/></w:rPr></w:pPr>')
    write_docx(p, para(r("This is"), mark) + para(r("a test.")))
    cases["12244"] = {"file": p, "expected": "This isa test.",
                      "pandoc_check": "accept_join", "lo_check": "accept_join"}

    # #4609: a link inside a tracked insertion is lost by the DOCX writer. Built by pandoc, from Markdown.
    md = dirpath / "4609-link-in-insertion.md"
    md.write_text('Plain [kept](https://example.org) and [[lost](https://pandoc.org)]{.insertion author="Reviewer" '
                  'date="2024-01-01T00:00:00Z"} text.\n', encoding="utf-8")
    p = dirpath / "4609-link-in-insertion.docx"
    run(["pandoc", str(md), "-o", str(p)])
    cases["4609"] = {"file": p, "expected": "both links kept, and the pandoc.org link inside the w:ins",
                     "pandoc_check": "link_in_insertion", "lo_check": "link_in_insertion"}

    # #6743: a hyperlink inside a comment points at the wrong target.
    p = dirpath / "6743-link-in-comment.docx"
    link_para = ('<w:hyperlink r:id="rIdL"><w:r><w:t>pandoc</w:t></w:r></w:hyperlink>'
                 '<w:r><w:t xml:space="preserve"> is useful.</w:t></w:r>')
    write_docx(p, para(cstart(0) + r("Content") + cend(0)),
               comments=[("", link_para)], comment_rels={"rIdL": "https://pandoc.org"})
    cases["6743"] = {"file": p, "expected": "comment link target https://pandoc.org",
                     "pandoc_check": "comment_link", "lo_check": "comment_link"}

    # #4790: the DOCX writer adds spaces around a Markdown (HTML) comment.
    md = dirpath / "4790-comment-spacing.md"
    md.write_text("Word <!-- a comment --> word.\n", encoding="utf-8")
    p = dirpath / "4790-comment-spacing.docx"
    run(["pandoc", str(md), "-o", str(p)])
    cases["4790"] = {"file": p, "expected": "'Word word.'", "pandoc_check": "plain_text", "lo_check": "plain_text"}
    return cases


# ---- pandoc observations ---------------------------------------------------------------------------------------------

def pandoc_json(path: Path, track: str):
    r_ = run(["pandoc", f"--track-changes={track}", "-t", "json", str(path)])
    return json.loads(r_.stdout) if r_.returncode == 0 else None


def spans(node, cls, out):
    if isinstance(node, dict):
        if node.get("t") == "Span" and cls in node["c"][0][1]:
            out.append(node)
        for v in node.values():
            spans(v, cls, out)
    elif isinstance(node, list):
        for v in node:
            spans(v, cls, out)
    return out


def plain_text(node) -> str:
    return "".join(x.get("c", "") if x.get("t") == "Str" else (" " if x.get("t") == "Space" else "")
                   for x in iter_inlines(node))


def iter_inlines(node):
    if isinstance(node, dict):
        if node.get("t") in ("Str", "Space"):
            yield node
        for v in node.values():
            yield from iter_inlines(v)
    elif isinstance(node, list):
        for v in node:
            yield from iter_inlines(v)


def pandoc_observe(case: str, path: Path) -> str:
    if case in ("4787", "5887a", "5887b", "6743"):
        doc = pandoc_json(path, "all")
        if doc is None:
            return "pandoc failed"
        starts = spans(doc["blocks"], "comment-start", [])
        ends = spans(doc["blocks"], "comment-end", [])
        if case == "4787":
            texts = [json.dumps(s) for s in starts]
            found = sum(1 for t in ["First point comment", "Second point comment"] if any(t in x for x in texts))
            return f"{len(starts)} comment spans, {found} of 2 comment texts"
        if case in ("5887a", "5887b"):
            return f"{len(starts)} comment-start, {len(ends)} comment-end"
        if case == "6743":
            text = json.dumps(starts)
            targets = re.findall(r'"(https?://[^"]+)"', text) + re.findall(r'"(\*\*[^"]+\*\*)"', text)
            return f"comment link targets {sorted(set(targets)) or 'none'}"
    if case == "12244":
        doc = pandoc_json(path, "accept")
        return repr(plain_text(doc["blocks"]).strip()) if doc else "pandoc failed"
    if case == "4609":
        doc = pandoc_json(path, "all")
        links_in_ins = []
        for s in spans(doc["blocks"], "insertion", []):
            links_in_ins.extend(re.findall(r'"(https?://[^"]+)"', json.dumps(s)))
        all_links = re.findall(r'"(https?://[^"]+)"', json.dumps(doc["blocks"]))
        return f"links {sorted(set(all_links))}; links inside insertion {links_in_ins}"
    if case == "4790":
        # The writer's own output: the w:t runs of the DOCX, joined as they are.
        with zipfile.ZipFile(path) as z:
            xml = z.read("word/document.xml").decode("utf-8")
        return repr("".join(re.findall(r"<w:t[^>]*>([^<]*)</w:t>", xml)))
    return "not observed"


# ---- LibreOffice observations (UNO) ----------------------------------------------------------------------------------

UNO_SCRIPT = r'''
import json, subprocess, sys, time, os
import uno
from com.sun.star.beans import PropertyValue

def pv(name, value):
    p = PropertyValue(); p.Name = name; p.Value = value; return p

def connect(port):
    local = uno.getComponentContext()
    resolver = local.ServiceManager.createInstanceWithContext("com.sun.star.bridge.UnoUrlResolver", local)
    for _ in range(60):
        try:
            ctx = resolver.resolve(f"uno:socket,host=localhost,port={port};urp;StarOffice.ComponentContext")
            return ctx
        except Exception:
            time.sleep(1)
    raise SystemExit("could not connect to soffice")

jobs = json.loads(sys.argv[1])
port = 2911
profile = "file:///tmp/office-repro-profile"
proc = subprocess.Popen(["soffice", "--headless", "--invisible", "--norestore", f"-env:UserInstallation={profile}",
                         f"--accept=socket,host=localhost,port={port};urp;"])
ctx = connect(port)
smgr = ctx.ServiceManager
desktop = smgr.createInstanceWithContext("com.sun.star.frame.Desktop", ctx)
dispatcher = smgr.createInstanceWithContext("com.sun.star.frame.DispatchHelper", ctx)
results = {}
try:
    for job in jobs:
        src = uno.systemPathToFileUrl(job["file"])
        doc = desktop.loadComponentFromURL(src, "_blank", 0, (pv("Hidden", True),))
        out = {"changes": None, "accepted_text": None, "comments": None}
        if job.get("accept"):
            frame = doc.getCurrentController().getFrame()
            dispatcher.executeDispatch(frame, ".uno:AcceptAllTrackedChanges", "", 0, ())
            txt = job["file"] + ".accepted.txt"
            doc.storeToURL(uno.systemPathToFileUrl(txt), (pv("FilterName", "Text (encoded)"), pv("FilterOptions", "UTF8,LF")))
            out["accepted_text"] = open(txt, encoding="utf-8-sig").read().strip()
        # Comments and links as LibreOffice exports them: an ODT next to the input.
        odt = job["file"] + ".lo.odt"
        doc.storeToURL(uno.systemPathToFileUrl(odt), (pv("FilterName", "writer8"),))
        doc.close(True)
        import zipfile, re
        with zipfile.ZipFile(odt) as z:
            xml = z.read("content.xml").decode("utf-8", "replace")
        out["comments"] = len(re.findall(r"<office:annotation[ >]", xml))
        out["comment_text"] = re.findall(r"<office:annotation[^>]*>.*?</office:annotation>", xml, re.S)
        out["links"] = sorted(set(re.findall(r'xlink:href="(https?://[^"]+)"', xml)))
        out["changed_regions"] = len(re.findall(r"<text:changed-region[ >]", xml))
        out["changed_region_types"] = sorted(set(re.findall(r"<text:(insertion|deletion)[ >]", xml)))
        results[job["id"]] = out
finally:
    try:
        desktop.terminate()
    except Exception:
        pass
    time.sleep(2)
    proc.terminate()
print(json.dumps(results))
'''


def lo_observe(jobs: list) -> dict:
    script = OUT / "lo_uno.py"
    script.write_text(UNO_SCRIPT, encoding="utf-8")
    r_ = run(["/usr/bin/python3", str(script), json.dumps(jobs)])
    if r_.returncode != 0:
        print(r_.stderr[-800:], file=sys.stderr)
        return {}
    last = r_.stdout.strip().splitlines()[-1]
    return json.loads(last)


def soffice_text(path: Path) -> str:
    outdir = path.parent / "lo-text"
    outdir.mkdir(exist_ok=True)
    run(["soffice", "--headless", "--norestore", "--convert-to", "txt:Text", "--outdir", str(outdir), str(path)])
    produced = outdir / (path.stem + ".txt")
    return produced.read_text(encoding="utf-8-sig", errors="replace").strip() if produced.exists() else ""


def lo_summary(case: str, obs: dict, path: Path) -> str:
    if not obs:
        return "LibreOffice failed"
    if case in ("4787", "5887a", "5887b"):
        return f"{obs['comments']} comments in ODT, changed regions {obs['changed_regions']} {obs['changed_region_types']}"
    if case == "6743":
        return f"{obs['comments']} comments; links {obs['links']}"
    if case == "12244":
        return repr(obs["accepted_text"])
    if case == "4609":
        return f"links {obs['links']}; changed regions {obs['changed_regions']} {obs['changed_region_types']}"
    if case == "4790":
        return repr(soffice_text(path))
    return "not observed"


def verdict_pandoc(case: str, observed: str, expected: str) -> str:
    # "reproduced" when pandoc's output differs from the expected result; "not reproduced" when it matches.
    checks = {
        "4787": lambda o: o.startswith("2 comment spans, 2 of 2"),
        "5887a": lambda o: o == "1 comment-start, 1 comment-end",
        "5887b": lambda o: o == "1 comment-start, 1 comment-end",
        "12244": lambda o: o == repr(expected),
        "4790": lambda o: o == expected,
        "6743": lambda o: "https://pandoc.org" in o,
        "4609": lambda o: "links inside insertion ['https://pandoc.org']" in o,
    }
    return "not reproduced" if checks[case](observed) else "reproduced"


def main() -> int:
    if OUT.exists():
        shutil.rmtree(OUT)
    OUT.mkdir(parents=True)
    cases = build_cases(OUT)

    rows = []
    jobs = [{"id": k, "file": str(v["file"].resolve())} for k, v in cases.items()]
    jobs_accept = [{"id": "12244", "file": str(cases["12244"]["file"].resolve()), "accept": True},
                   {"id": "4790_accept", "file": str(cases["4790"]["file"].resolve()), "accept": True}]
    jobs_plain = [j for j in jobs if j["id"] != "12244"]
    uno_results = lo_observe([j for j in jobs_plain] + [jobs_accept[0]])
    for key, case in cases.items():
        pandoc_obs = pandoc_observe(key, case["file"])
        lo_obs = uno_results.get(key, {})
        if key == "12244":
            lo_obs = uno_results.get("12244", {})
        rows.append({
            "case": key,
            "expected": case["expected"],
            "note": case.get("note", ""),
            "pandoc": pandoc_obs,
            "pandoc_verdict": verdict_pandoc(key, pandoc_obs, case["expected"]),
            "libreoffice": lo_summary(key, lo_obs, case["file"]),
        })
        print(key, verdict_pandoc(key, pandoc_obs, case["expected"]), flush=True)

    with (OUT / "results.tsv").open("w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=["case", "expected", "note", "pandoc", "pandoc_verdict", "libreoffice"], delimiter="\t")
        w.writeheader()
        for row in rows:
            w.writerow(row)
    print(f"wrote {OUT / 'results.tsv'}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
