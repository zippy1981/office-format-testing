# PLT-0011: Headers-only dumps omit the body-level keys

**Date:** 2026-12-28
**Status:** Accepted
**Supersedes:** [PLT-0006](PLT-0006-json-schema-from-the-model.md) (the list of required keys only)
**Superseded by:** —

## Context

`--headers-only` (PR #33) reads the file's structure and header fields and skips the body, the revisions and the comments. Under PLT-0006, the schema required `revisions`, `comments`, `cellComments` and `slideComments` in every dump, so the headers-only dump wrote them as empty lists. An empty list reads as "this file has no revisions", which is not what the dump knows: it did not read them.

## Decision

1. A headers-only dump does not write `revisions`, `comments`, `cellComments` or `slideComments`. The four lists are null in the model, and the JSON, XML and YAML writers omit null values.
2. A full dump writes all four keys, as before, possibly as empty lists. Its keys are unchanged.
3. The schema requires `file`, `entries` and `notes` in every dump. It then uses `oneOf` with two branches:
   - a full dump, which requires the four content keys;
   - a headers-only dump, which forbids them.
   A dump matches exactly one branch.
4. `format`, `fib` and the Publisher version are always kept in a headers-only dump, because they are header fields.

## Alternatives Considered

### Option A: Keep the keys, empty, and add a note

- Pros: no schema change; the shape is the same in every dump.
- Cons: an empty list still reads as "none", and a note has to be read to tell the two apart.
- Rejected because: the dump should not state a fact it did not read.

### Option B: Add a `headersOnly` flag to the dump

- Pros: a consumer can see the mode directly.
- Cons: a new key the user did not ask for, and the schema still needs a branch for it.
- Rejected because: the missing keys already show the mode, and the `oneOf` branches enforce it.

## Consequences

- A consumer that reads `revisions` from a headers-only dump must treat a missing key as "not read". A full dump always has the key.
- The schema is stricter about the form of a dump: a dump with some of the four keys, but not all, matches no branch and is rejected.
- PLT-0006 is otherwise unchanged. Its statement that the schema "requires only the keys the dump always writes" no longer lists the four keys.
