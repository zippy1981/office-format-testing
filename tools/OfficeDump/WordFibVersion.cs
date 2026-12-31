// <copyright file="WordFibVersion.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// The Word format version that a FIB names: FibBase.nFib, or FibRgCswNew.nFibNew when cswNew is non-zero (MS-DOC 2.5.14).
    /// The raw value is kept next to the name in the dump. Mapping and sources: docs/formats/ms-doc/fib-versions.md.
    /// </summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    internal enum WordFibVersion
    {
        /// <summary>No listed version has this value. The raw number is in the dump next to this name.</summary>
        Unknown,

        /// <summary>Word 97: nFib 0x00C1 (2.5.2 says nFib SHOULD be 0x00C1).</summary>
        Word97,

        /// <summary>Word 2000: nFibNew 0x00D9 (2.7.1 row for Dop2000).</summary>
        Word2000,

        /// <summary>Word 2002: nFibNew 0x0101 (2.7.1 row for Dop2002).</summary>
        Word2002,

        /// <summary>Word 2003: nFibNew 0x010C (2.7.1 row for Dop2003).</summary>
        Word2003,

        /// <summary>Word 2007, 2010 or 2013: nFibNew 0x0112 (2.7.1; lcbDop tells the three apart).</summary>
        Word2007OrLater,
    }
}
