---
name: stacked-prs
description: Create, extend, push, and describe stacked pull requests with gh stack. Use when a change is split across phases, or when adding a new layer on top of an open PR.
---

# Stacked PRs with gh stack

The `gh-stack` extension is installed (`gh extension install github/gh-stack`). Each layer is a branch based on the one below it, and each becomes a draft PR.

## Add a layer

```bash
cd /home/zippy1981/src/office-format-testing
gh stack add <branch-name>        # creates the branch on top of the current one
# make changes, commit (see devcontainer-exec for commits)
gh stack submit                   # pushes all layers and creates or updates PRs
```

## Describe each PR

`gh stack submit` creates PRs with no body. Edit each one with `gh pr edit <n> --body "..."`. Use this structure:

- `## Summary` with the change and the phase it belongs to.
- `## ADR impact` with a checkbox per outcome.
- `## Testing` with the commands actually run and their results. Say what was not run.
- `## Risk and rollback`.
- `## Stack` naming the base PR.
- End with the attribution line `🤖 Generated with [Claude Code](https://claude.com/claude-code)`.

Write the body to a file first if it has quotes or backticks, then pass it with `--body-file`.

## Lessons

- Base each layer on the one below. If a lower layer changes, rebase the layers above it before pushing.
- Push with `--force-with-lease`, never `--force`.
- After a rebase, rerun `gh stack submit` so the PR bases update.
- The PR list shows drafts. Keep them as drafts until a reviewer asks otherwise.
- Only the branch names and PR numbers go in the plan's status section. Keep the PR body as the record of what was tested.
