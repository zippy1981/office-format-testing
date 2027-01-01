# OP-0001: Record architecture decisions

**Date:** 2026-12-25
**Status:** Accepted
**Supersedes:** —
**Superseded by:** —

## Context

The project will make many decisions about format handling, tooling, and test design. Without a record, the reasons behind them are lost when agents or people change.

## Decision

This sentence rewrites an accepted decision.

Significant decisions are recorded as ADRs in `docs/adr/`, using the categories and rules in `docs/adr/README.md`. Each ADR is one file, numbered within its category, and indexed in the same change.

## Alternatives Considered

### Option A: Wiki pages

- Pros: easy to edit.
- Cons: no review trail, and they drift from the code.
- Rejected because: edits are not reviewed with the code that depends on them.

### Option B: Comments in code only

- Pros: close to the code.
- Cons: cannot record decisions that span several modules or that were rejected.
- Rejected because: rejected options and cross-cutting choices would be lost.

## Consequences

- Each decision adds a file and an index row, which is some overhead.
- Accepted ADRs are immutable, so reversals create new ADRs.
