---
name: adr-author
description: Write an Architecture Decision Record in docs/adr/ with the correct category, number, template, and index row. Use when a decision is made about format handling, tooling, CI, or test design.
---

# Author an ADR

Rules are in `docs/adr/README.md`. Templates are in `docs/adr/templates/`.

## Steps

1. Pick the category: `operational/` (OP), `platform/` (PLT), or `formats/` (FMT).
2. Find the next number in that category: `ls docs/adr/<category>/`. Numbers are sequential and never reused.
3. Copy the template for the category, then fill in the header: date, status, supersedes, superseded by.
4. Write Context, Decision, Alternatives Considered (at least two options with pros, cons, and the reason rejected), and Consequences.
5. Add a row to the index table in `docs/adr/README.md` in the same change.
6. Run markdownlint and `pre-commit run adr-governance --all-files`. Commit with the devcontainer-exec skill.

## Rules

- A new ADR is `Proposed` until it is merged to `main`. On `main`, status must be `Accepted` or `Superseded`.
- An accepted ADR is immutable. To reverse a decision, write a new ADR, set the old one's status to `Superseded`, and link the new one in its `Superseded by` line. If only part of it changed, leave it `Accepted` and add an `**Amended by:** [ID](...)` line. CI rejects any other edit.
- Every ADR has a `**Date:** YYYY-MM-DD` line.
- Do not record a decision that has no alternative. If there is none, it is a note, not an ADR.

## Lessons

- PLT-0001 records the conformance approach. PLT-0002 records the .NET 10 and tool-packaging choice. Link to these rather than repeating them.
- Record spec ambiguities as FMT ADRs or issues, with the spec section and page.
