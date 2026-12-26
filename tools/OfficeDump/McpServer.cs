// <copyright file="McpServer.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    using System;
    using System.IO;
    using System.Text.Json;
    using System.Text.Json.Nodes;

    /// <summary>
    /// A STDIO Model Context Protocol server. It reads one JSON-RPC message per line and writes one reply per line.
    /// It exposes three read-only tools: dump_file, read_fib, and list_entries.
    /// </summary>
    internal sealed class McpServer
    {
        private const string ProtocolVersion = "2025-06-18";
        private const int ParseError = -32700;
        private const int InvalidRequest = -32600;
        private const int MethodNotFound = -32601;
        private const int InvalidParams = -32602;

        private readonly string root;

        /// <summary>Initializes a new instance of the <see cref="McpServer"/> class that reads only under <paramref name="root"/>.</summary>
        /// <param name="root">The folder that tool paths must stay inside.</param>
        public McpServer(string root)
        {
            ArgumentNullException.ThrowIfNull(root);
            this.root = Path.GetFullPath(root);
        }

        /// <summary>Handles one message.</summary>
        /// <param name="line">One JSON-RPC message, without a line break.</param>
        /// <returns>The reply as one line of JSON, or null when no reply is due (a notification).</returns>
        public string? HandleLine(string line)
        {
            ArgumentNullException.ThrowIfNull(line);

            JsonNode? node;
            try
            {
                node = JsonNode.Parse(line);
            }
            catch (JsonException)
            {
                return Error(null, ParseError, "Parse error");
            }

            if (node is not JsonObject message)
            {
                return Error(null, InvalidRequest, "Invalid request: expected a JSON object");
            }

            var method = (string?)message["method"];
            var id = message["id"]?.DeepClone();

            // A message with no id is a notification, and gets no reply.
            if (method is null || id is null)
            {
                return null;
            }

            return method switch
            {
                "initialize" => Result(id, Initialize()),
                "ping" => Result(id, new JsonObject()),
                "tools/list" => Result(id, new JsonObject { ["tools"] = ToolList() }),
                "tools/call" => this.CallTool(id, message["params"] as JsonObject),
                _ => Error(id, MethodNotFound, $"Method not found: {method}"),
            };
        }

        /// <summary>Runs the server over the given streams until the input ends.</summary>
        /// <param name="input">Where requests are read from.</param>
        /// <param name="output">Where replies are written to.</param>
        public void Run(TextReader input, TextWriter output)
        {
            ArgumentNullException.ThrowIfNull(input);
            ArgumentNullException.ThrowIfNull(output);

            string? line;
            while ((line = input.ReadLine()) is not null)
            {
                if (line.Trim().Length == 0)
                {
                    continue;
                }

                var reply = this.HandleLine(line);
                if (reply is not null)
                {
                    output.WriteLine(reply);
                    output.Flush();
                }
            }
        }

        private static JsonObject Initialize()
        {
            return new JsonObject
            {
                ["protocolVersion"] = ProtocolVersion,
                ["capabilities"] = new JsonObject { ["tools"] = new JsonObject() },
                ["serverInfo"] = new JsonObject
                {
                    ["name"] = "office-dump",
                    ["version"] = typeof(McpServer).Assembly.GetName().Version?.ToString(3) ?? "0.0.0",
                },
            };
        }

        private static JsonArray ToolList()
        {
            return new JsonArray
            {
                Tool(
                    "dump_file",
                    "Dump a Word 97-2003 (.doc) binary file: its OLE entries and its FIB fields, as JSON.",
                    "Path to the .doc file, inside the server root."),
                Tool(
                    "read_fib",
                    "Read the File Information Block (MS-DOC 2.5) of a .doc file, as JSON.",
                    "Path to the .doc file, inside the server root."),
                Tool(
                    "list_entries",
                    "List the OLE storages and streams of a .doc file, as JSON.",
                    "Path to the .doc file, inside the server root."),
            };
        }

        private static JsonObject Tool(string name, string description, string pathDescription)
        {
            return new JsonObject
            {
                ["name"] = name,
                ["description"] = description,
                ["inputSchema"] = new JsonObject
                {
                    ["type"] = "object",
                    ["properties"] = new JsonObject
                    {
                        ["path"] = new JsonObject
                        {
                            ["type"] = "string",
                            ["description"] = pathDescription,
                        },
                    },
                    ["required"] = new JsonArray("path"),
                    ["additionalProperties"] = false,
                },
                ["annotations"] = new JsonObject
                {
                    ["readOnlyHint"] = true,
                },
            };
        }

        private static string ToolResult(JsonNode id, string text, bool isError)
        {
            var result = new JsonObject
            {
                ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = text }),
                ["isError"] = isError,
            };
            return Result(id, result);
        }

        private static string Result(JsonNode id, JsonNode result)
        {
            return new JsonObject
            {
                ["jsonrpc"] = "2.0",
                ["id"] = id.DeepClone(),
                ["result"] = result,
            }.ToJsonString();
        }

        private static string Error(JsonNode? id, int code, string message)
        {
            return new JsonObject
            {
                ["jsonrpc"] = "2.0",
                ["id"] = id?.DeepClone(),
                ["error"] = new JsonObject
                {
                    ["code"] = code,
                    ["message"] = message,
                },
            }.ToJsonString();
        }

        private string CallTool(JsonNode id, JsonObject? parameters)
        {
            var name = (string?)parameters?["name"];
            var arguments = parameters?["arguments"] as JsonObject;
            var path = (string?)arguments?["path"];

            if (name is null || path is null)
            {
                return Error(id, InvalidParams, "tools/call needs a tool name and a path argument");
            }

            if (name is not ("dump_file" or "read_fib" or "list_entries"))
            {
                return Error(id, InvalidParams, $"Unknown tool: {name}");
            }

            string full;
            try
            {
                full = this.ResolveInsideRoot(path);
            }
            catch (ArgumentException ex)
            {
                return ToolResult(id, ex.Message, isError: true);
            }

            var report = OleDumper.Dump(full);
            var failed = report.Error is not null;

            var text = name switch
            {
                "dump_file" => DumpCodec.Write(report, DumpFormat.Json),
                "read_fib" => JsonSerializer.Serialize(report.Fib, DumpCodec.JsonOptions),
                _ => JsonSerializer.Serialize(report.Entries, DumpCodec.JsonOptions),
            };

            return ToolResult(id, failed ? $"{report.Error}\n{text}" : text, isError: failed);
        }

        // Paths are compared in full, so ".." cannot climb out of the root.
        // Paths are checked lexically first, so ".." cannot climb out of the root. Then each segment is
        // followed through any symbolic link, and every link target must also stay inside the root.
        private string ResolveInsideRoot(string path)
        {
            var full = Path.GetFullPath(Path.Combine(this.root, path));
            if (!this.IsInsideRoot(full))
            {
                throw new ArgumentException($"path is outside the server root: {path}");
            }

            var current = this.root;
            foreach (var segment in Path.GetRelativePath(this.root, full).Split(Path.DirectorySeparatorChar))
            {
                var candidate = Path.Combine(current, segment);
                var link = new FileInfo(candidate);
                if (link.LinkTarget is not null)
                {
                    var target = link.ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? candidate;
                    if (!this.IsInsideRoot(target))
                    {
                        throw new ArgumentException($"path leads outside the server root through a link: {path}");
                    }

                    current = target;
                }
                else
                {
                    current = candidate;
                }
            }

            if (!this.IsInsideRoot(current))
            {
                throw new ArgumentException($"path is outside the server root: {path}");
            }

            return current;
        }

        private bool IsInsideRoot(string fullPath)
        {
            var rootWithSeparator = this.root.EndsWith(Path.DirectorySeparatorChar)
                ? this.root
                : this.root + Path.DirectorySeparatorChar;
            return fullPath.Equals(this.root, StringComparison.Ordinal)
                || fullPath.StartsWith(rootWithSeparator, StringComparison.Ordinal);
        }
    }
}
