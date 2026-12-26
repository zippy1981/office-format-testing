// <copyright file="Revision.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    using System.Text.Json.Serialization;

    /// <summary>A run of tracked text: an insertion or a deletion (MS-DOC 2.6.1, sprmCFRMarkIns and sprmCFRMarkDel).</summary>
    internal sealed class Revision
    {
        /// <summary>Gets or sets the kind: "insertion" or "deletion".</summary>
        [JsonPropertyName("kind")]
        public string Kind { get; set; } = string.Empty;

        /// <summary>Gets or sets the author name, from sprmCIbstRMark and SttbfRMark. Null when unknown.</summary>
        [JsonPropertyName("author")]
        public string? Author { get; set; }

        /// <summary>Gets or sets the date and time in ISO form, from sprmCDttmRMark. Null when not recorded.</summary>
        [JsonPropertyName("date")]
        public string? Date { get; set; }

        /// <summary>Gets or sets the first character position of the run, in the main document.</summary>
        [JsonPropertyName("cpStart")]
        public long CpStart { get; set; }

        /// <summary>Gets or sets the character position just after the run.</summary>
        [JsonPropertyName("cpEnd")]
        public long CpEnd { get; set; }

        /// <summary>Gets or sets the text of the run. Read as Latin-1 for compressed text, so non-ASCII may differ.</summary>
        [JsonPropertyName("text")]
        public string Text { get; set; } = string.Empty;
    }
}
