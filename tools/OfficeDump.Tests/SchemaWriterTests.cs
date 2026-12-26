// <copyright file="SchemaWriterTests.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump.Tests
{
    using System.Linq;
    using System.Text.Json.Nodes;
    using Xunit;

    /// <summary>Tests for the JSON Schema generated from the dump model (PLT-0006).</summary>
    public sealed class SchemaWriterTests
    {
        private static readonly string[] BodyForms = { "body", "annotatedBody" };

        /// <summary>The schema is a JSON object that names every top-level key of the dump.</summary>
        [Fact]
        public void SchemaDescribesEveryTopLevelKey()
        {
            var schema = JsonNode.Parse(SchemaWriter.Write())!.AsObject();
            var properties = schema["properties"]!.AsObject().Select(p => p.Key).ToArray();

            foreach (var key in new[] { "file", "entries", "revisions", "comments", "cellComments", "slideComments", "body", "fib", "format", "notes", "publisherVersion", "error" })
            {
                Assert.Contains(key, properties);
            }
        }

        /// <summary>Unknown keys are rejected, and the keys the dump always writes are required.</summary>
        [Fact]
        public void SchemaIsStrictAboutKeys()
        {
            var schema = JsonNode.Parse(SchemaWriter.Write())!.AsObject();

            Assert.False(schema["additionalProperties"]!.GetValue<bool>());
            var required = schema["required"]!.AsArray().Select(n => n!.GetValue<string>()).ToArray();
            Assert.Contains("revisions", required);
            Assert.Contains("file", required);
        }

        /// <summary>The body is plain or annotated, never both: the schema forbids a dump that has both keys.</summary>
        [Fact]
        public void SchemaAllowsOnlyOneBodyForm()
        {
            var schema = JsonNode.Parse(SchemaWriter.Write())!.AsObject();
            var forbidden = schema["not"]!["required"]!.AsArray().Select(n => n!.GetValue<string>()).ToArray();

            Assert.Equal(BodyForms, forbidden);
            Assert.Contains("annotatedBody", schema["properties"]!.AsObject().Select(p => p.Key));
        }

        /// <summary>A revision's character positions are integers in the schema, as in the model.</summary>
        [Fact]
        public void RevisionPositionsAreIntegers()
        {
            var schema = JsonNode.Parse(SchemaWriter.Write())!.AsObject();
            var item = schema["properties"]!["revisions"]!["items"]!["properties"]!;

            Assert.Equal("integer", item["cpStart"]!["type"]!.GetValue<string>());
        }
    }
}
