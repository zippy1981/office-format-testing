// <copyright file="Comment.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    using System.Text.Json.Serialization;

    /// <summary>A comment in a .doc file: its author, the position it is anchored at, and its text (MS-DOC 2.8.7, 2.8.8, 2.9.7).</summary>
    internal sealed class Comment
    {
        /// <summary>Gets or sets the author name, from the author table (fcGrpXstAtnOwners). Null when the index is out of range.</summary>
        [JsonPropertyName("author")]
        public string? Author { get; set; }

        /// <summary>Gets or sets the author's initials from ATRDPre10. Null when empty.</summary>
        [JsonPropertyName("initials")]
        public string? Initials { get; set; }

        /// <summary>Gets or sets the CP of the comment mark (character 0x05) in the main document.</summary>
        [JsonPropertyName("anchorCp")]
        public long AnchorCp { get; set; }

        /// <summary>Gets or sets the comment text, without the leading annotation mark and the final paragraph mark.</summary>
        [JsonPropertyName("text")]
        public string Text { get; set; } = string.Empty;
    }
}
