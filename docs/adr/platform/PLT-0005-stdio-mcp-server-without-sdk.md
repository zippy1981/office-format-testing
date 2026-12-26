# PLT-0005: STDIO MCP server without an SDK

**Date:** 2026-12-25
**Status:** Accepted
**Supersedes:** —
**Superseded by:** —

## Context

Issue #9 asks for the dump tool to be exposed as a STDIO Model Context Protocol (MCP) server, so that agents can call `dump_file`, `read_fib`, and `list_entries` without shelling out. The server needs only three things from the protocol: `initialize`, `tools/list`, and `tools/call`, plus `ping` and the notification that ends initialization.

## Decision

1. `office-dump mcp [--root <folder>]` runs the server on stdin and stdout. It reads one JSON-RPC message per line and writes one reply per line. Logs go to stderr only.
2. The server is hand-written (`McpServer.cs`). It does not use the official C# MCP SDK.
3. The protocol version is `2025-06-18`. The server reports its tools capability and does not advertise resources or prompts.
4. The tools are read-only: `dump_file`, `read_fib`, and `list_entries`. Each is marked with `readOnlyHint`.
5. Every tool path is resolved in full and must stay inside the root. The default root is the working directory. A path outside the root is a tool error, and no file is opened.
6. Tool failures (a damaged file, a path outside the root) are returned as results with `isError` set. Protocol failures use the standard JSON-RPC codes: -32700, -32600, -32601, and -32602.

## Alternatives Considered

### Option A: The official ModelContextProtocol C# SDK

- Pros: protocol handling kept up to date by its maintainers.
- Cons: a new runtime package, which has to pass the vulnerability and warnings-as-errors checks in PLT-0003. The protocol surface needed here is small.
- Rejected because: the dependency is larger than the code it would replace. This can be revisited if the server grows (resources, prompts, sampling).

### Option B: Expose the tools through the CLI only

- Pros: no new protocol code.
- Cons: agents would have to parse text output from a subprocess, and every call starts a new process.
- Rejected because: the goal in issue #9 is a direct tool interface.

## Consequences

- The protocol code is ours to keep current. A new protocol version needs a change to `ProtocolVersion` and a check against the spec.
- Path containment is checked by full-path comparison. Symbolic links inside the root are followed, so a link that points outside the root is not blocked. The root should contain only corpus files.
- Tool output is the same JSON the CLI prints, so the CLI and MCP results can be compared directly.
