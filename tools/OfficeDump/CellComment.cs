// <copyright file="CellComment.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    using System.Text.Json.Serialization;

    /// <summary>A comment on a cell in an .xls workbook (MS-XLS 2.4.179 Note, 2.5.186 NoteSh, 2.4.329 TxO).</summary>
    internal sealed class CellComment
    {
        /// <summary>Gets or sets the sheet name from BoundSheet8. Null when the sheet cannot be matched.</summary>
        [JsonPropertyName("sheet")]
        public string? Sheet { get; set; }

        /// <summary>Gets or sets the cell address in A1 form, such as "B2".</summary>
        [JsonPropertyName("cell")]
        public string Cell { get; set; } = string.Empty;

        /// <summary>Gets or sets the author name from NoteSh.stAuthor.</summary>
        [JsonPropertyName("author")]
        public string? Author { get; set; }

        /// <summary>Gets or sets the comment text, from the TxO record and its Continue records.</summary>
        [JsonPropertyName("text")]
        public string Text { get; set; } = string.Empty;
    }
}
