// <copyright file="FieldChange.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    /// <summary>One field that differs between two reports.</summary>
    internal sealed class FieldChange
    {
        /// <summary>Gets or sets the path of the field, such as <c>fib.nFib</c>.</summary>
        public string Path { get; set; } = string.Empty;

        /// <summary>Gets or sets how it differs: "added", "removed", or "changed".</summary>
        public string Kind { get; set; } = string.Empty;

        /// <summary>Gets or sets the value in the first report as JSON text, or null when it is not there.</summary>
        public string? Before { get; set; }

        /// <summary>Gets or sets the value in the second report as JSON text, or null when it is not there.</summary>
        public string? After { get; set; }
    }
}
