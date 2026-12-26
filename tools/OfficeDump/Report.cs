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
        public List<Revision> Revisions { get; private set; } = new List<Revision>();

        /// <summary>Gets the comments of the main document, in document order.</summary>
        [JsonPropertyName("comments")]
        [JsonInclude]
        public List<Comment> Comments { get; private set; } = new List<Comment>();

        /// <summary>Gets or sets the FIB fields, or null when the FIB could not be read.</summary>
        [JsonPropertyName("fib")]
        public FibInfo? Fib { get; set; }
    }
}
