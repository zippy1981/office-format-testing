# PLT-0007: Annotated body mode for revisions and comments

**Date:** 2026-12-25
**Status:** Accepted
**Supersedes:** —
**Superseded by:** —

## Context

The dump's `body` is the main text as one string. It shows no tracked insertions or deletions and no comment anchors, so a reader cannot see where a change or a comment sits in the text. The revisions and comments lists give the ranges, but a reader has to join them to the text by hand. Users want the marks shown inline, but the default output must not change for existing consumers.

## Decision

1. `office-dump` takes `--body plain|annotated`. `plain` is the default and writes `body` as before. `annotated` writes `annotatedBody` instead, and omits `body`.
2. `annotatedBody` is a list of segments in document order. Each segment has a `kind` (`text`, `insertion`, `deletion`, or `commentAnchor`) and its `text`. Revision segments carry `author` and `date`. A comment anchor carries `commentIndex`, which points into `comments`, so the comment text is not repeated in the body.
3. The two forms are mutually exclusive. A dump carries `body` or `annotatedBody`, never both. The JSON Schema from PLT-0006 expresses this with a `not` rule.
4. The segments are built from the revision and comment ranges already read for `revisions` and `comments`. Where a revision covers a character, the first revision covering it sets the kind. A comment anchor is always its own segment, and it overrides the revision at its character.
5. The joined text of the segments equals the plain `body`. Tests check this on a corpus file, so the annotated form cannot drop or add characters.

## Alternatives Considered

### Option A: Add a `segments` field next to `body` in both modes

- Pros: no change to how the default is read.
- Cons: the dump then carries the text twice in annotated mode, and a consumer may read the wrong one.
- Rejected because: one form per dump is clearer, and the schema can state it.

### Option B: Put the marks inline in the `body` string (for example as markup)

- Pros: one field.
- Cons: `body` becomes a markup language, which breaks any consumer that treats it as text. Control characters in the text also collide with the markup.
- Rejected because: it changes the meaning of an existing field.

## Consequences

- Plain output is unchanged, so existing consumers and round-trip checks are not affected.
- The XML and YAML forms carry the same segments. The importer reads them back, and the round trip was checked on five corpus files (JSON as the reference).
- Overlapping revisions are resolved by the first revision that covers a character. Paragraph marks inside a revision can split a segment in a way the author would not expect. This is recorded as a limit, not fixed here.
- The annotated form is larger than the plain one for documents with many marks.
