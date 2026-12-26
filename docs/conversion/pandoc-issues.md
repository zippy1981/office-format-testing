# Pandoc open issues: reproductions

**Date:** 2026-12-26
**Tool:** `scripts/pandoc_issue_repros.py`, run in the dev container (pandoc 3.1.3, LibreOffice 24.2.7.2, and `/usr/bin/python3` with `python3-uno` for LibreOffice's UNO bridge).
**Output:** `artifacts/pandoc-repros/` (gitignored): one DOCX per case, and `results.tsv`.

## Method

The DOCX files are written from XML by the script, so each one is the document the issue describes. None is downloaded. Two cases are made by pandoc's own DOCX writer from Markdown (#4609 and #4790), because the issue is about that writer.

For each case, pandoc reads the file (`--track-changes=all` for comments and revisions, `accept` where the issue is about accepted text) and LibreOffice opens the same file. LibreOffice's comments, links and changed regions are read from an ODT it writes. For #12244, LibreOffice accepts all changes through UNO (`.uno:AcceptAllTrackedChanges`) before export, which is the action Word takes.

A case is **reproduced** when pandoc's output differs from the expected result. LibreOffice is a baseline and is recorded beside pandoc, not judged against it.

## Results

| Issue | Case | Expected | pandoc | LibreOffice | Verdict |
| --- | --- | --- | --- | --- | --- |
| [#4787](https://github.com/jgm/pandoc/issues/4787) | Comments with no text range (point comments) | 2 comment spans with both texts | 0 spans, 0 of 2 texts | 2 comments kept | Reproduced |
| [#5887](https://github.com/jgm/pandoc/issues/5887) | Comment whose end is a tracked deletion | one comment-start and one comment-end | 1 and 1 | 1 comment, 1 deletion | Not reproduced on the constructed file |
| [#5887](https://github.com/jgm/pandoc/issues/5887) | Comment around a tracked insertion | one comment-start and one comment-end | 1 and 1 | 1 comment, 1 insertion | Not reproduced on the constructed file |
| [#12244](https://github.com/jgm/pandoc/issues/12244) | Accepting a deleted paragraph mark | `This isa test.` | `This is a test.` (space inserted) | `This isa test.` | Reproduced |
| [#4609](https://github.com/jgm/pandoc/issues/4609) | Link inside a tracked insertion (written by pandoc) | the pandoc.org link inside the `w:ins` | link lost from the insertion | the pandoc.org link lost; the insertion is not shown as a change | Reproduced |
| [#6743](https://github.com/jgm/pandoc/issues/6743) | Hyperlink inside a comment | comment link to `https://pandoc.org` | no link | link to `https://pandoc.org` kept | Reproduced |
| [#4790](https://github.com/jgm/pandoc/issues/4790) | Space around a Markdown comment (written by pandoc) | `Word word.` | `Word  word.` (two space runs in the DOCX) | `Word  word.` | Reproduced |

## Notes per case

- **#4787 (point comments).** Pandoc only reads comments that have a range, as the Phase 3 matrix already showed. LibreOffice keeps the point comments in its own output.
- **#5887.** The two cases in the issue were made in Word, and I do not have those files. The constructed files here convert correctly with pandoc 3.1.3, so the issue is not reproduced on them. It may be fixed since pandoc 2.6 (the version in the issue), or it may depend on how Word writes the comment. I have not tested with a Word file.
- **#12244.** The inserted space is the one the issue describes. LibreOffice joins the text correctly, so this one is a pandoc defect, and it matters most for Japanese text (the issue's own case).
- **#4609.** The link is written inside `w:ins`, and neither pandoc nor LibreOffice reads it back as a link in an insertion. LibreOffice does not show the insertion as a change at all (0 changed regions), so this is a writer and reader problem in both tools. Only the reader side is tested here.
- **#6743.** Pandoc drops the hyperlink inside the comment. LibreOffice keeps it. Reproduced on a file with the link in the comment body.
- **#4790.** The writer adds a space run around the comment position, so the DOCX text has two spaces. LibreOffice shows the same double space. The check reads the writer's DOCX text directly, because pandoc's reader collapses the spaces and would hide it.

## Not covered

- The #5887 cases are not reproduced on the files I could build. The Word-made files from the issue are needed to settle it.
- Nothing has been filed upstream. The results are for our own tracking; any upstream issue would be a separate, outward-facing step.
- The script needs `python3-uno` in the dev container (installed with `sudo apt-get install python3-uno` here). It is not in the CI workflow, because the CI job runs only the matrix. Add it to CI if these reproductions should run there too.
