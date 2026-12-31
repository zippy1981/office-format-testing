// <copyright file="LineChange.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    /// <summary>One line of a body diff.</summary>
    internal sealed class LineChange
    {
        /// <summary>Gets or sets whether the line is "same", "removed", or "added".</summary>
        public string Kind { get; set; } = string.Empty;

        /// <summary>Gets or sets the text of the line.</summary>
        public string Text { get; set; } = string.Empty;
    }
}
