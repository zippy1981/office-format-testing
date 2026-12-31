# OfficeDump

Dumps the structure of a Word 97-2003 (`.doc`) binary file as JSON. Part of the office-format-testing project.

## Install

```bash
dotnet tool install --global OfficeDump
office-dump path/to/file.doc
```

From a local build:

```bash
dotnet pack tools/OfficeDump -c Release -o artifacts/nupkg
dotnet tool install --global --add-source artifacts/nupkg OfficeDump
```

## What it reads

- OLE storages and streams (via OpenMcdf).
- The FIB base fields, the text CP counts, `cbRgFcLcb`, `cswNew`, and the effective `nFib` (MS-DOC 2.5, 2.5.14).

## Output formats

```bash
office-dump file.doc                    # JSON (default)
office-dump --format xml file.doc       # XML
office-dump --format yaml file.doc      # YAML
```

All three carry the same fields. JSON is the reference form. Every XML element has a `type` attribute (`object`, `array`, `string`, `number`, `bool`, or `null`). Strings that hold control characters, such as the `\u0003` prefix on some OLE names, are base64 encoded in XML.

## Import

```bash
office-dump import dump.xml     # reads .json, .xml, .yaml or .yml, prints JSON
```

The importer reads a dump back into the same model and prints it as JSON, so a dump in one format can be compared with a dump in another. The exit code is 1 when the dump is malformed.

## Comparing two files

```bash
office-dump diff old.doc new.doc                    # text summary on stdout
office-dump diff --html report.html old.doc new.doc # the same, as one HTML page
office-dump diff dump-a.json dump-b.xml             # dumps are read as they are
```

Each argument is a document (dumped first) or a dump in .json, .xml, .yaml or .yml. The summary lists each field that differs, by path (for example `fib.nFib`), with its value in each file. Then it lists the body text line by line, with `-` for a line only in the first file and `+` for a line only in the second. A body of more than 2000 lines is shown as all removed and all added.

Fields are compared by their path. A list is compared by position, so one item inserted near the start shows every later item as changed. A headers-only dump has no content lists (PLT-0011), so comparing it with a full dump shows those four keys as absent.

The HTML page is one file with inline styles and no scripts or external resources, so it can be opened from disk or attached to a review. Text is escaped.

The exit code is 0 when the comparison ran, whether or not the files differ. It is 1 when a file cannot be read, and 2 for bad arguments.

## Annotated body

```bash
office-dump --headers-only document.doc  # the structure and header fields only: no body, revisions or comments
office-dump --body annotated document.doc
```

By default the dump writes `body`, the main text as one string. With `--body annotated` it writes `annotatedBody` instead: the same text as a list of segments, each with a `kind` (`text`, `insertion`, `deletion`, or `commentAnchor`). Revision segments carry `author` and `date`, and a comment anchor carries `commentIndex` into `comments`. Joined in order, the segments give the plain body. A dump carries one form or the other (ADR PLT-0007).

## JSON Schema

```bash
office-dump schema > dump.schema.json
```

The schema is generated from the model types with System.Text.Json (PLT-0006), so it matches the dump the tool writes. It uses draft 2020-12. Unknown keys are rejected, and `file`, `entries` and `notes` are always required. A full dump also has `revisions`, `comments`, `cellComments` and `slideComments`; a `--headers-only` dump has none of them (PLT-0011). Fields that can be null are optional, because the writer leaves them out. Any JSON Schema validator can check a dump against it.

## MCP server

```bash
office-dump mcp --root /path/to/corpus
```

This runs a STDIO Model Context Protocol server. It reads one JSON-RPC message per line on stdin and writes replies on stdout. Logs go to stderr.

Tools (all read-only):

- `dump_file`: the full dump, as JSON.
- `read_fib`: the FIB fields only.
- `list_entries`: the OLE storages and streams.

Each tool takes a `path` argument. The path must stay inside `--root`, which defaults to the working directory. An example client configuration:

```json
{
  "mcpServers": {
    "office-dump": {
      "command": "office-dump",
      "args": ["mcp", "--root", "/path/to/corpus"]
    }
  }
}
```

## Exit codes

- 0: the file was read (for `diff`, the comparison ran; the files may differ).
- 1: the file is not a readable compound file, or it has no WordDocument stream, or the dump is malformed, or a `diff` input does not exist or cannot be read.
- 2: bad arguments.

## Damaged and encrypted files

- A file that is not a compound file is reported with an `error` field, and the tool does not crash.
- When `fEncrypted` is set, only the first 68 bytes of the WordDocument stream are read (MS-DOC 2.2.6). Later FIB fields are not reported, and a note says so.
