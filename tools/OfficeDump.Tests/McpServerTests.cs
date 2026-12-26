// <copyright file="McpServerTests.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump.Tests
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Text.Json.Nodes;
    using OpenMcdf;
    using Xunit;

    /// <summary>Tests for the STDIO MCP server, driven one message at a time.</summary>
    public sealed class McpServerTests : IDisposable
    {
        private static readonly string[] ExpectedToolNames = { "dump_file", "read_fib", "list_entries" };

        private readonly string root;

        /// <summary>Initializes a new instance of the <see cref="McpServerTests"/> class with a temporary server root.</summary>
        public McpServerTests()
        {
            this.root = Path.Combine(Path.GetTempPath(), $"officedump-mcp-{Guid.NewGuid():N}");
            Directory.CreateDirectory(this.root);
        }

        /// <summary>Removes the temporary root.</summary>
        public void Dispose()
        {
            Directory.Delete(this.root, recursive: true);
        }

        /// <summary>initialize returns the protocol version, the tools capability, and the server name.</summary>
        [Fact]
        public void InitializeAdvertisesToolsCapability()
        {
            var reply = this.Call("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{}}");

            var result = reply["result"]!;
            Assert.Equal("2.0", (string?)reply["jsonrpc"]);
            Assert.Equal(1, (int?)reply["id"]);
            Assert.NotNull(result["protocolVersion"]);
            Assert.NotNull(result["capabilities"]!["tools"]);
            Assert.Equal("office-dump", (string?)result["serverInfo"]!["name"]);
        }

        /// <summary>A notification gets no reply, so nothing is written to stdout.</summary>
        [Fact]
        public void NotificationsGetNoReply()
        {
            var server = new McpServer(this.root);

            Assert.Null(server.HandleLine("{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}"));
        }

        /// <summary>tools/list names the three read-only tools, each with a path input.</summary>
        [Fact]
        public void ToolsListNamesThreeReadOnlyTools()
        {
            var reply = this.Call("{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/list\"}");

            var tools = reply["result"]!["tools"]!.AsArray();
            Assert.Equal(ExpectedToolNames, Names(tools));
            foreach (var tool in tools)
            {
                Assert.True((bool?)tool!["annotations"]!["readOnlyHint"]);
                Assert.Equal("path", (string?)tool["inputSchema"]!["required"]![0]);
            }
        }

        /// <summary>dump_file returns the same JSON as the command line, for a file inside the root.</summary>
        [Fact]
        public void DumpFileReturnsReportForFileInsideRoot()
        {
            this.WriteWordDocument("inside.doc", 38);

            var reply = this.CallTool("dump_file", "inside.doc");

            var result = reply["result"]!;
            Assert.False((bool?)result["isError"]);
            var text = (string?)result["content"]![0]!["text"];
            var report = JsonNode.Parse(text!)!;
            Assert.Equal("inside.doc", (string?)report["file"]);
            Assert.Equal(38, (int?)report["fib"]!["ccpText"]);
        }

        /// <summary>read_fib returns only the FIB object.</summary>
        [Fact]
        public void ReadFibReturnsFibOnly()
        {
            this.WriteWordDocument("fib.doc", 12);

            var reply = this.CallTool("read_fib", "fib.doc");

            var text = (string?)reply["result"]!["content"]![0]!["text"];
            var fib = JsonNode.Parse(text!)!;
            Assert.Equal("0xA5EC", (string?)fib["wIdent"]);
            Assert.Equal(12, (int?)fib["ccpText"]);
        }

        /// <summary>list_entries returns the OLE entries, including the WordDocument stream.</summary>
        [Fact]
        public void ListEntriesIncludesWordDocument()
        {
            this.WriteWordDocument("entries.doc", 0);

            var reply = this.CallTool("list_entries", "entries.doc");

            var text = (string?)reply["result"]!["content"]![0]!["text"];
            var entries = JsonNode.Parse(text!)!.AsArray();
            Assert.Contains(entries, e => (string?)e!["name"] == "WordDocument");
        }

        /// <summary>A path that climbs out of the root is refused, and no file is read.</summary>
        [Fact]
        public void RefusesPathOutsideRoot()
        {
            var reply = this.CallTool("dump_file", "../outside.doc");

            Assert.True((bool?)reply["result"]!["isError"]);
            var text = (string?)reply["result"]!["content"]![0]!["text"];
            Assert.Contains("outside the server root", text, StringComparison.Ordinal);
        }

        /// <summary>A damaged file is reported as a tool error, not as a crash.</summary>
        [Fact]
        public void DamagedFileIsToolError()
        {
            File.WriteAllBytes(Path.Combine(this.root, "bad.doc"), new byte[] { 0xFF, 0x20, 1, 2, 3, 4, 5, 6 });

            var reply = this.CallTool("dump_file", "bad.doc");

            Assert.True((bool?)reply["result"]!["isError"]);
        }

        /// <summary>A symbolic link inside the root that points outside it is refused.</summary>
        [Fact]
        public void RefusesSymbolicLinkLeavingRoot()
        {
            var outside = Path.Combine(Path.GetTempPath(), $"officedump-outside-{Guid.NewGuid():N}.doc");
            File.WriteAllBytes(outside, new byte[] { 0xFF, 0x20, 1, 2, 3, 4, 5, 6 });
            try
            {
                File.CreateSymbolicLink(Path.Combine(this.root, "link.doc"), outside);

                var reply = this.CallTool("dump_file", "link.doc");

                Assert.True((bool?)reply["result"]!["isError"]);
                var text = (string?)reply["result"]!["content"]![0]!["text"];
                Assert.Contains("through a link", text, StringComparison.Ordinal);
            }
            finally
            {
                File.Delete(outside);
            }
        }

        /// <summary>A symbolic link that stays inside the root is followed.</summary>
        [Fact]
        public void FollowsSymbolicLinkInsideRoot()
        {
            this.WriteWordDocument("real.doc", 7);
            File.CreateSymbolicLink(Path.Combine(this.root, "alias.doc"), Path.Combine(this.root, "real.doc"));

            var reply = this.CallTool("read_fib", "alias.doc");

            var text = (string?)reply["result"]!["content"]![0]!["text"];
            Assert.Equal(7, (int?)JsonNode.Parse(text!)!["ccpText"]);
        }

        /// <summary>An unknown method gets the standard method-not-found error.</summary>
        [Fact]
        public void UnknownMethodIsMethodNotFound()
        {
            var reply = this.Call("{\"jsonrpc\":\"2.0\",\"id\":3,\"method\":\"resources/list\"}");

            Assert.Equal(-32601, (int?)reply["error"]!["code"]);
        }

        /// <summary>Text that is not JSON gets a parse error with a null id.</summary>
        [Fact]
        public void NonJsonIsParseError()
        {
            var reply = this.Call("{not json");

            Assert.Equal(-32700, (int?)reply["error"]!["code"]);
            Assert.Null(reply["id"]);
        }

        /// <summary>An unknown tool name is an invalid-params error.</summary>
        [Fact]
        public void UnknownToolIsInvalidParams()
        {
            var reply = this.Call("{\"jsonrpc\":\"2.0\",\"id\":4,\"method\":\"tools/call\",\"params\":{\"name\":\"delete_file\",\"arguments\":{\"path\":\"x.doc\"}}}");

            Assert.Equal(-32602, (int?)reply["error"]!["code"]);
        }

        private static void BitConverterWrite(byte[] data, int offset, int value)
        {
            var bytes = BitConverter.GetBytes(value);
            Array.Copy(bytes, 0, data, offset, 4);
        }

        private static string[] Names(JsonArray tools)
        {
            var names = new string[tools.Count];
            for (var i = 0; i < tools.Count; i++)
            {
                names[i] = (string?)tools[i]!["name"] ?? string.Empty;
            }

            return names;
        }

        // Makes a minimal compound file with a WordDocument stream whose ccpText is set.
        private void WriteWordDocument(string name, int ccpText)
        {
            var data = new byte[152 + 2 + 2];
            data[0] = 0xEC;
            data[1] = 0xA5;
            data[2] = 0xC1;
            data[3] = 0x00;
            data[32] = 14;
            BitConverterWrite(data, 76, ccpText);
            BitConverterWrite(data, 64, data.Length);

            using var storage = RootStorage.Create(Path.Combine(this.root, name));
            using (var stream = storage.CreateStream("WordDocument"))
            {
                stream.Write(data, 0, data.Length);
            }
        }

        private JsonObject Call(string message)
        {
            var server = new McpServer(this.root);
            var reply = server.HandleLine(message);
            Assert.NotNull(reply);
            return JsonNode.Parse(reply!)!.AsObject();
        }

        private JsonObject CallTool(string tool, string path)
        {
            var message = $"{{\"jsonrpc\":\"2.0\",\"id\":9,\"method\":\"tools/call\",\"params\":{{\"name\":\"{tool}\",\"arguments\":{{\"path\":\"{path}\"}}}}}}";
            return this.Call(message);
        }
    }
}
