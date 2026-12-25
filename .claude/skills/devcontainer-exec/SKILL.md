---
name: devcontainer-exec
description: Run builds, tests, and git commits inside the dev container of this repo. Use whenever a command needs LibreOffice, pandoc, .NET 10, or pre-commit, or whenever a commit must pass the repo's pre-commit hook.
---

# Run commands in the dev container

The repo's pre-commit hook runs `pre-commit`, which is only installed in the dev container. Commits made on the host fail with `pre-commit not found`. Commands that need .NET 10, LibreOffice, or pandoc also belong in the container.

## Start or rebuild the container

```bash
cd /home/zippy1981/src/office-format-testing
nohup bash -c "devcontainer up --workspace-folder . --remove-existing-container > <scratch>/devcontainer.log 2>&1; echo EXIT=\$? >> <scratch>/devcontainer.log" >/dev/null 2>&1 &
```

The build takes about 5 minutes. Check the log for `EXIT=0`. Do not start a second build while one runs.

## Run a command

```bash
devcontainer exec --workspace-folder . bash -lc 'cd /workspaces/office-format-testing && <command>'
```

Use `timeout` on anything that may run long. The container shares the repo folder with the host, so file changes appear in both.

## Commit from the container

1. Write the commit message to `.git/<NAME>_MSG.txt` on the host. The `.git` folder is shared with the container.
2. Commit inside the container with an identity passed on the command line:

```bash
devcontainer exec --workspace-folder . bash -lc 'cd /workspaces/office-format-testing && git add <paths> && git -c user.name="Justin Dearing" -c user.email="zippy1981@gmail.com" commit -q -F .git/<NAME>_MSG.txt && rm -f .git/<NAME>_MSG.txt'
```

The commit command above removes the message file. If it remains, delete it on the host.

## Lessons

- Do not put a heredoc with apostrophes inside `bash -lc '...'`. The quoting breaks and the message is cut. Use a message file.
- Do not chain a commit and the next `git checkout` on separate lines without checking the exit code. A failed commit still lets the next line run.
- `git rebase` needs a committer identity too. Set `GIT_COMMITTER_NAME` and `GIT_COMMITTER_EMAIL` in the environment, not with `-c`.
- The host has no git identity. Do not write one into the config. Pass it per command.
