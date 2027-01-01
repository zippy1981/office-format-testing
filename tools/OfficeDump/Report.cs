// <copyright file="Report.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    using System.Collections.Generic;
    using System.Text.Json.Serialization;

    /// <summary>The whole dump for one file. Serialized as the tool's JSON output.</summary>
    internal sealed class Report
    {
        /// <summary>Gets or sets the file name, without its folder.</summary>
        [JsonPropertyName("file")]
        public string File { get; set; } = string.Empty;

        /// <summary>Gets or sets the error message, or null when the file was read.</summary>
        [JsonPropertyName("error")]
        public string? Error { get; set; }

        /// <summary>Gets the OLE storages and streams, in walk order.</summary>
        [JsonPropertyName("entries")]
        [JsonInclude]
        public List<DumpEntry> Entries { get; private set; } = new List<DumpEntry>();

        /// <summary>Gets the tracked insertions and deletions of the main document, in document order.</summary>
        [JsonPropertyName("revisions")]
        [JsonInclude]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<Revision>? Revisions { get; private set; }

        /// <summary>Gets the comments of the main document, in document order.</summary>
        [JsonPropertyName("comments")]
        [JsonInclude]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<Comment>? Comments { get; private set; }

        /// <summary>Gets the notes about the file as a whole, such as a workbook record that could not be read.</summary>
        [JsonPropertyName("notes")]
        [JsonInclude]
        public List<string> Notes { get; private set; } = new List<string>();

        /// <summary>Gets the presentation comments of a .ppt file, in stream order.</summary>
        [JsonPropertyName("slideComments")]
        [JsonInclude]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<SlideComment>? SlideComments { get; private set; }

        /// <summary>Gets or sets the Publisher version name read from the Contents header, or null.</summary>
        [JsonPropertyName("publisherVersion")]
        public PublisherVersion? PublisherVersion { get; set; }

        /// <summary>Gets or sets the raw version byte from the Contents header (for example "0x22"), or null.</summary>
        [JsonPropertyName("publisherVersionRaw")]
        public string? PublisherVersionRaw { get; set; }

        /// <summary>Gets or sets the main document body as segments, when the annotated body mode is asked for. Mutually exclusive with <see cref="Body"/>.</summary>
        [JsonPropertyName("annotatedBody")]
        [JsonInclude]
        public List<BodySegment>? AnnotatedBody { get; set; }

        /// <summary>Gets or sets the text of the main document (CP 0 to ccpText), as stored: paragraph marks are \r, and field codes are kept. Null when not read.</summary>
        [JsonPropertyName("body")]
        public string? Body { get; set; }

        /// <summary>Gets or sets the file kind: "word", "excel", "powerpoint", "publisher", or null when unknown.</summary>
        [JsonPropertyName("format")]
        public string? Format { get; set; }

        /// <summary>Gets the cell comments of an .xls workbook, in stream order.</summary>
        [JsonPropertyName("cellComments")]
        [JsonInclude]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<CellComment>? CellComments { get; private set; }

        /// <summary>Gets or sets the FIB fields, or null when the FIB could not be read.</summary>
        [JsonPropertyName("fib")]
        public FibInfo? Fib { get; set; }

        /// <summary>Creates the four lists that hold body-level content. A full dump has them, possibly empty; a headers-only dump does not (PLT-0011).</summary>
        public void InitContentLists()
        {
            this.Revisions = new List<Revision>();
            this.Comments = new List<Comment>();
            this.SlideComments = new List<SlideComment>();
            this.CellComments = new List<CellComment>();
        }

        /// <summary>Removes the four lists that hold body-level content, so a headers-only dump does not carry them.</summary>
        public void RemoveContentLists()
        {
            this.Revisions = null;
            this.Comments = null;
            this.SlideComments = null;
            this.CellComments = null;
        }
    }
}
