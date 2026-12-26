// <copyright file="BodySegment.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    using System.Text.Json.Serialization;

    /// <summary>A run of the main document body with one kind: plain text, an insertion, a deletion, or a comment anchor (ADR PLT-0007).</summary>
    internal sealed class BodySegment
    {
        /// <summary>Gets or sets the kind: "text", "insertion", "deletion", or "commentAnchor".</summary>
        [JsonPropertyName("kind")]
        public string Kind { get; set; } = "text";

        /// <summary>Gets or sets the characters of the segment, as stored in the body.</summary>
        [JsonPropertyName("text")]
        public string Text { get; set; } = string.Empty;

        /// <summary>Gets or sets the author of a revision segment. Null for other segments.</summary>
        [JsonPropertyName("author")]
        public string? Author { get; set; }

        /// <summary>Gets or sets the date of a revision segment, when recorded. Null for other segments.</summary>
        [JsonPropertyName("date")]
        public string? Date { get; set; }

        /// <summary>Gets or sets the index of the comment in the report's comments list, for a comment anchor.</summary>
        [JsonPropertyName("commentIndex")]
        public int? CommentIndex { get; set; }
    }
}
