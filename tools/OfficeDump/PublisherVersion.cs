// <copyright file="PublisherVersion.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    using System.Text.Json.Serialization;

    /// <summary>The Publisher version, from the third byte of the Contents header. See docs/formats/ms-pub/README.md.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    internal enum PublisherVersion
    {
        /// <summary>The byte is not one of the listed values. The raw byte is in the dump next to this name.</summary>
        Unknown,

        /// <summary>Publisher 2000: byte 0x22.</summary>
        Publisher2000,

        /// <summary>Publisher 2002: byte 0x2C.</summary>
        Publisher2002,
    }
}
