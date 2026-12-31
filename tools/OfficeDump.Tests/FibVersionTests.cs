// <copyright file="FibVersionTests.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump.Tests
{
    using System;
    using System.Linq;
    using System.Text.Json.Nodes;
    using Xunit;

    /// <summary>Tests for the version names (issue #22): the mapping, the schema enum, and the round trip in each format.</summary>
    public sealed class FibVersionTests
    {
        /// <summary>Each listed nFib value has its name, and an unlisted value is Unknown.</summary>
        /// <param name="raw">The raw value, as stored in the file.</param>
        /// <param name="expected">The name of the version, as in <see cref="WordFibVersion"/>.</param>
        [Theory]
        [InlineData(0x00C1, "Word97")]
        [InlineData(0x00D9, "Word2000")]
        [InlineData(0x0101, "Word2002")]
        [InlineData(0x010C, "Word2003")]
        [InlineData(0x0112, "Word2007OrLater")]
        [InlineData(0x0999, "Unknown")]
        public void MapsRawValueToName(int raw, string expected)
        {
            Assert.Equal(Enum.Parse<WordFibVersion>(expected), FibVersions.FromRaw((ushort)raw));
        }

        /// <summary>The Publisher byte maps to its name, and an unlisted byte is Unknown.</summary>
        /// <param name="raw">The version byte from the Contents header.</param>
        /// <param name="expected">The name of the version, as in <see cref="PublisherVersion"/>.</param>
        [Theory]
        [InlineData(0x22, "Publisher2000")]
        [InlineData(0x2C, "Publisher2002")]
        [InlineData(0x33, "Unknown")]
        public void MapsPublisherByteToName(int raw, string expected)
        {
            Assert.Equal(Enum.Parse<PublisherVersion>(expected), PublisherReader.FromRaw((byte)raw));
        }

        /// <summary>The schema lists the version names as enum values.</summary>
        [Fact]
        public void SchemaListsVersionNames()
        {
            var schema = JsonNode.Parse(SchemaWriter.Write())!;
            var enums = new System.Collections.Generic.List<string[]>();
            CollectEnums(schema, enums);

            Assert.Contains(enums, names => names.Contains("Word2002") && names.Contains("Unknown"));
            Assert.Contains(enums, names => names.Contains("Publisher2002") && names.Contains("Unknown"));
        }

        /// <summary>A report with a version name survives a round trip in JSON, XML and YAML.</summary>
        /// <param name="formatName">The format name, as in <see cref="DumpFormat"/>.</param>
        [Theory]
        [InlineData("Json")]
        [InlineData("Xml")]
        [InlineData("Yaml")]
        public void VersionNamesRoundTrip(string formatName)
        {
            var format = Enum.Parse<DumpFormat>(formatName);
            var original = new Report
            {
                File = "sample.doc",
                Format = "word",
                Fib = new FibInfo { NFib = "0x0101", Version = WordFibVersion.Word2002, NFibAt0x5BC = "0x0101" },
            };

            var text = DumpCodec.Write(original, format);
            var read = DumpCodec.Read(text, format);

            Assert.Equal(WordFibVersion.Word2002, read.Fib!.Version);
            Assert.Equal("0x0101", read.Fib.NFib);
        }

        private static void CollectEnums(JsonNode? node, System.Collections.Generic.List<string[]> found)
        {
            if (node is JsonObject obj)
            {
                if (obj["enum"] is JsonArray values)
                {
                    found.Add(values.Where(v => v is not null).Select(v => v!.GetValue<string>()).ToArray());
                }

                foreach (var child in obj.Select(p => p.Value))
                {
                    CollectEnums(child, found);
                }
            }
            else if (node is JsonArray items)
            {
                foreach (var child in items)
                {
                    CollectEnums(child, found);
                }
            }
        }
    }
}
