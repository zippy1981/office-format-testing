// <copyright file="SlideComment.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    using System.Text.Json.Serialization;

    /// <summary>A presentation comment in a .ppt file (MS-PPT 2.5.25 Comment10Container and its atoms).</summary>
    internal sealed class SlideComment
    {
        /// <summary>Gets or sets the author name (Comment10AuthorAtom). Null when absent.</summary>
        [JsonPropertyName("author")]
        public string? Author { get; set; }

        /// <summary>Gets or sets the author's initials (Comment10AuthorInitialAtom). Null when absent.</summary>
        [JsonPropertyName("initials")]
        public string? Initials { get; set; }

        /// <summary>Gets or sets the index of the comment, from Comment10Atom.</summary>
        [JsonPropertyName("index")]
        public int? Index { get; set; }

        /// <summary>Gets or sets the comment text (Comment10TextAtom).</summary>
        [JsonPropertyName("text")]
        public string Text { get; set; } = string.Empty;
    }
}
