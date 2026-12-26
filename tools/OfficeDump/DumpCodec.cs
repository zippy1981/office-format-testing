// <copyright file="DumpCodec.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    using System;
    using System.IO;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Text.Json.Serialization;
    using System.Xml;
    using YamlDotNet.Core;
    using YamlDotNet.Core.Events;
    using YamlDotNet.Serialization;
    using YamlDotNet.Serialization.EventEmitters;
    using YamlDotNet.Serialization.NamingConventions;

    /// <summary>Writes a <see cref="Report"/> as JSON, XML, or YAML, and reads any of them back.</summary>
    internal static class DumpCodec
    {
        /// <summary>The JSON options shared by every format, so the field names match in all three.</summary>
        public static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

        private static readonly JsonSerializerOptions IndentedJsonOptions = new JsonSerializerOptions(JsonOptions)
        {
            WriteIndented = true,
        };

        /// <summary>Serializes a report in the given format.</summary>
        /// <param name="report">The report to write.</param>
        /// <param name="format">The output format.</param>
        /// <returns>The text of the dump.</returns>
        public static string Write(Report report, DumpFormat format)
        {
            ArgumentNullException.ThrowIfNull(report);

            return format switch
            {
                DumpFormat.Json => JsonSerializer.Serialize(report, IndentedJsonOptions),
                DumpFormat.Xml => XmlCodec.Write(report, JsonOptions),
                DumpFormat.Yaml => YamlWriter.Serializer.Serialize(report),
                _ => throw new ArgumentOutOfRangeException(nameof(format), format, "unknown format"),
            };
        }

        /// <summary>Reads a dump in the given format.</summary>
        /// <param name="text">The text of the dump.</param>
        /// <param name="format">The format the text is in.</param>
        /// <returns>The report.</returns>
        /// <exception cref="FormatException">The text is not a valid dump in that format.</exception>
        public static Report Read(string text, DumpFormat format)
        {
            ArgumentNullException.ThrowIfNull(text);

            try
            {
                return format switch
                {
                    DumpFormat.Json => JsonSerializer.Deserialize<Report>(text, JsonOptions)
                        ?? throw new FormatException("empty JSON dump"),
                    DumpFormat.Xml => XmlCodec.Read(text, JsonOptions),
                    DumpFormat.Yaml => YamlWriter.Deserializer.Deserialize<Report>(text)
                        ?? throw new FormatException("empty YAML dump"),
                    _ => throw new ArgumentOutOfRangeException(nameof(format), format, "unknown format"),
                };
            }
            catch (JsonException ex)
            {
                throw new FormatException($"invalid JSON dump: {ex.Message}", ex);
            }
            catch (XmlException ex)
            {
                throw new FormatException($"invalid XML dump: {ex.Message}", ex);
            }
            catch (YamlException ex)
            {
                throw new FormatException($"invalid YAML dump: {ex.Message}", ex);
            }
        }

        /// <summary>Picks the format from a file name extension.</summary>
        /// <param name="path">The path of the dump file.</param>
        /// <returns>The format, or null when the extension is not one of .json, .xml, .yaml, .yml.</returns>
        public static DumpFormat? FormatFromPath(string path)
        {
            ArgumentNullException.ThrowIfNull(path);

            return Path.GetExtension(path).ToUpperInvariant() switch
            {
                ".JSON" => DumpFormat.Json,
                ".XML" => DumpFormat.Xml,
                ".YAML" or ".YML" => DumpFormat.Yaml,
                _ => null,
            };
        }

        // The YAML library keeps its own state, so it is held in one place here.
        private static class YamlWriter
        {
            public static readonly ISerializer Serializer = new SerializerBuilder()
                .WithNamingConvention(CamelCaseNamingConvention.Instance)
                .ConfigureDefaultValuesHandling(DefaultValuesHandling.OmitNull)
                .WithEventEmitter(next => new DoubleQuoteCarriageReturns(next))
                .Build();

            public static readonly IDeserializer Deserializer = new DeserializerBuilder()
                .WithNamingConvention(CamelCaseNamingConvention.Instance)
                .Build();

            // A block scalar folds a carriage return into a line break, and the reader then cannot tell them apart.
            // Strings that contain a carriage return are written double-quoted, where the escape \r is kept.
            private sealed class DoubleQuoteCarriageReturns : ChainedEventEmitter
            {
                public DoubleQuoteCarriageReturns(IEventEmitter next)
                    : base(next)
                {
                }

                public override void Emit(ScalarEventInfo eventInfo, IEmitter emitter)
                {
                    if (eventInfo.Source.Value is string text && Array.IndexOf(text.ToCharArray(), '\r') >= 0)
                    {
                        eventInfo.Style = ScalarStyle.DoubleQuoted;
                    }

                    base.Emit(eventInfo, emitter);
                }
            }
        }

        /// <summary>XML form of the dump. Each element records its JSON type in a "type" attribute.</summary>
        private static class XmlCodec
        {
            private const string RootName = "report";

            public static string Write(Report report, JsonSerializerOptions options)
            {
                var node = JsonSerializer.SerializeToNode(report, options);
                var root = ToElement(RootName, node);
                return new System.Xml.Linq.XDocument(new System.Xml.Linq.XDeclaration("1.0", "utf-8", null), root).ToString();
            }

            public static Report Read(string text, JsonSerializerOptions options)
            {
                // Whitespace-only text is data here (an author name can be a single space), so it is kept.
                var document = System.Xml.Linq.XDocument.Parse(text, System.Xml.Linq.LoadOptions.PreserveWhitespace);
                var root = document.Root ?? throw new FormatException("empty XML dump");
                if (root.Name.LocalName != RootName)
                {
                    throw new FormatException($"root element is <{root.Name.LocalName}>, expected <{RootName}>");
                }

                var node = FromElement(root);
                return node.Deserialize<Report>(options) ?? throw new FormatException("empty XML dump");
            }

            private static System.Xml.Linq.XElement ToElement(string name, JsonNode? node)
            {
                var element = new System.Xml.Linq.XElement(name);
                switch (node)
                {
                    case null:
                        element.SetAttributeValue("type", "null");
                        break;
                    case JsonObject obj:
                        element.SetAttributeValue("type", "object");
                        foreach (var property in obj)
                        {
                            element.Add(ToElement(property.Key, property.Value));
                        }

                        break;
                    case JsonArray array:
                        element.SetAttributeValue("type", "array");
                        foreach (var item in array)
                        {
                            element.Add(ToElement("item", item));
                        }

                        break;
                    case JsonValue value:
                        WriteScalar(element, value);
                        break;
                }

                return element;
            }

            private static void WriteScalar(System.Xml.Linq.XElement element, JsonValue value)
            {
                switch (value.GetValueKind())
                {
                    case JsonValueKind.True:
                    case JsonValueKind.False:
                        element.SetAttributeValue("type", "bool");
                        element.Value = value.GetValueKind() == JsonValueKind.True ? "true" : "false";
                        break;
                    case JsonValueKind.Number:
                        element.SetAttributeValue("type", "number");
                        element.Value = value.ToJsonString();
                        break;
                    default:
                        element.SetAttributeValue("type", "string");
                        var text = value.GetValue<string>();
                        if (HasXmlInvalidChar(text))
                        {
                            // OLE names can hold control characters such as U+0003, which XML 1.0 cannot carry.
                            element.SetAttributeValue("encoding", "base64");
                            element.Value = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(text));
                        }
                        else
                        {
                            element.Value = text;
                        }

                        break;
                }
            }

            private static bool HasXmlInvalidChar(string text)
            {
                foreach (var c in text)
                {
                    // XML parsers turn a carriage return into a line feed, so it is encoded too.
                    if (c < 0x20 && c != '\t' && c != '\n')
                    {
                        return true;
                    }
                }

                return false;
            }

            private static JsonNode? FromElement(System.Xml.Linq.XElement element)
            {
                var type = (string?)element.Attribute("type")
                    ?? throw new FormatException($"element <{element.Name.LocalName}> has no type attribute");

                switch (type)
                {
                    case "null":
                        return null;
                    case "object":
                        var obj = new JsonObject();
                        foreach (var child in element.Elements())
                        {
                            obj[child.Name.LocalName] = FromElement(child);
                        }

                        return obj;
                    case "array":
                        var array = new JsonArray();
                        foreach (var child in element.Elements())
                        {
                            array.Add(FromElement(child));
                        }

                        return array;
                    case "bool":
                        return element.Value switch
                        {
                            "true" => JsonValue.Create(true),
                            "false" => JsonValue.Create(false),
                            _ => throw new FormatException($"bad bool in <{element.Name.LocalName}>"),
                        };
                    case "number":
                        return JsonNode.Parse(element.Value);
                    case "string":
                        if ((string?)element.Attribute("encoding") == "base64")
                        {
                            var bytes = Convert.FromBase64String(element.Value);
                            return JsonValue.Create(System.Text.Encoding.UTF8.GetString(bytes));
                        }

                        return JsonValue.Create(element.Value);
                    default:
                        throw new FormatException($"unknown type '{type}' in <{element.Name.LocalName}>");
                }
            }
        }
    }
}
