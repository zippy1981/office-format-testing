// <copyright file="SchemaWriter.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Text.Json.Schema;
    using System.Text.Json.Serialization.Metadata;

    /// <summary>Writes the JSON Schema of the dump, generated from the model types with System.Text.Json (PLT-0006).</summary>
    internal static class SchemaWriter
    {
        private const string SchemaId = "https://github.com/zippy1981/office-format-testing/tools/OfficeDump/dump.schema.json";

        // The two forms of the body. A dump carries at most one of them.
        private static readonly string[] BodyKeys = { "body", "annotatedBody" };

        // Keys the dump always writes, in every form.
        private static readonly string[] RequiredReportKeys = { "file", "entries", "notes" };

        // Keys a full dump writes (possibly as empty lists) and a headers-only dump leaves out (see OleDumper).
        private static readonly string[] ContentKeys = { "revisions", "comments", "cellComments", "slideComments" };

        /// <summary>Builds the schema for <see cref="Report"/>, using the same JSON names and options as the dump.</summary>
        /// <returns>The schema as indented JSON.</returns>
        public static string Write()
        {
            var options = new JsonSchemaExporterOptions
            {
                TreatNullObliviousAsNonNullable = true,
                TransformSchemaNode = (context, node) =>
                {
                    if (node is not JsonObject obj || !obj.ContainsKey("properties"))
                    {
                        return node;
                    }

                    // The dump has a fixed set of keys, so an unknown key is an error.
                    obj["additionalProperties"] = false;
                    if (context.TypeInfo.Type == typeof(Report))
                    {
                        obj["$id"] = SchemaId;
                        obj["title"] = "OfficeDump report";
                        obj["description"] = "The output of office-dump for one file. Generated from the model; see PLT-0006.";
                        obj["required"] = JsonSerializer.SerializeToNode(RequiredReportKeys);

                        // A full dump has the content keys; a headers-only dump has none of them. One branch applies to each.
                        var full = new JsonObject { ["required"] = JsonSerializer.SerializeToNode(ContentKeys) };
                        var headersOnly = new JsonObject();
                        var forbidden = new JsonObject();
                        foreach (var key in ContentKeys)
                        {
                            forbidden[key] = false;
                        }

                        headersOnly["properties"] = forbidden;
                        obj["oneOf"] = new JsonArray(full, headersOnly);

                        // The body is one form or the other: plain (body) or annotated (annotatedBody), never both.
                        obj["not"] = new JsonObject { ["required"] = JsonSerializer.SerializeToNode(BodyKeys) };
                    }

                    return node;
                },
            };

            // The exporter needs a type-info resolver, which the dump's own options do not set. A copy keeps the dump unchanged.
            var exportOptions = new JsonSerializerOptions(DumpCodec.JsonOptions)
            {
                TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
            };
            var schema = JsonSchemaExporter.GetJsonSchemaAsNode(exportOptions, typeof(Report), options);
            return schema.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        }
    }
}
