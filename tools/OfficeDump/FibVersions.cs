// <copyright file="FibVersions.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    /// <summary>Maps raw FIB version values to <see cref="WordFibVersion"/>.</summary>
    internal static class FibVersions
    {
        /// <summary>Gets the name for a raw nFib or nFibNew value.</summary>
        /// <param name="value">The raw value, as stored in the file.</param>
        /// <returns>The version name, or <see cref="WordFibVersion.Unknown"/> for a value that no row lists.</returns>
        public static WordFibVersion FromRaw(ushort value)
        {
            return value switch
            {
                0x00C1 => WordFibVersion.Word97,
                0x00D9 => WordFibVersion.Word2000,
                0x0101 => WordFibVersion.Word2002,
                0x010C => WordFibVersion.Word2003,
                0x0112 => WordFibVersion.Word2007OrLater,
                _ => WordFibVersion.Unknown,
            };
        }
    }
}
