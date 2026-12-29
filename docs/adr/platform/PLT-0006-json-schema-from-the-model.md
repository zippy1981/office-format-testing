# PLT-0006: JSON Schema generated from the dump model

**Date:** 2026-12-25
**Status:** Superseded
**Supersedes:** —
**Superseded by:** [PLT-0011](PLT-0011-headers-only-omits-content-keys.md)

## Context

The dump has no published schema. PLT-0004 chose the model as the single source of truth and rejected a hand-kept schema because the model changes often. Consumers of the dump still need a way to check a file against the format, and a schema generated from the model stays in step with it without hand maintenance.

## Decision

1. `office-dump schema` prints the JSON Schema of the report (`Report`), generated with `System.Text.Json.Schema.JsonSchemaExporter`, which is part of .NET 9 and later. No new dependency is added.
2. The schema uses draft 2020-12. It sets `additionalProperties: false` on every object, because the dump has a fixed set of keys. It requires only the keys the dump always writes (`file`, `entries`, `notes`, `revisions`, `comments`, `cellComments`, `slideComments`). Fields that can be null are optional, because the writer omits them.
3. The exporter needs a type-info resolver. The schema command uses a copy of the dump's JSON options with the reflection resolver, so the dump options do not change.
4. Tests check that the schema names every top-level key, that it is strict about keys, and that revision positions are integers. The validation run on the corpus is a manual check (see Consequences).

## Alternatives Considered

### Option A: NJsonSchema or JsonSchema.Net

- Pros: more options, and a validator in the same library.
- Cons: a new runtime or test dependency, which needs the vulnerability check in PLT-0003 each time it is updated.
- Rejected because: the built-in exporter covers the model, and the validator is not needed in the tool.

### Option B: Keep a hand-written schema

- Pros: full control over the wording.
- Cons: it drifts from the model, which the ADR PLT-0004 rules out.
- Rejected because: the model is the source of truth.

## Consequences

- Adding a model property changes the schema the next time `office-dump schema` runs. The schema tests check the top-level keys and the revision layout.
- Every object in the schema is closed. A consumer that stores a copy of the schema must regenerate it when the tool version changes.
- Validation of the corpus dumps against the schema was run by hand with a Python validator (jsonschema 4.26.0) outside the repo: all 20 dumps are valid, and a wrong type, an unknown key, and a missing required key are each rejected. This check is not automated in CI. Adding a validator as a test dependency needs its own decision.
- PLT-0004 is not changed. Its statement that "28 combinations" are checked is out of date: the round-trip check now covers more files (17 corpus files through JSON, XML and YAML, plus the new readers' files).
