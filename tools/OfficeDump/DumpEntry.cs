// <copyright file="DumpEntry.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    using System.Text.Json.Serialization;

    /// <summary>One OLE storage or stream. Names keep control characters such as the \u0003 and \u0005 prefixes.</summary>
    internal sealed class DumpEntry
    {
        /// <summary>Gets or sets the path of the entry, with "/" between storages.</summary>
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        /// <summary>Gets or sets the kind: "stream" or "storage".</summary>
        [JsonPropertyName("kind")]
        public string Kind { get; set; } = string.Empty;

        /// <summary>Gets or sets the size in bytes. Null for storages.</summary>
        [JsonPropertyName("size")]
        public long? Size { get; set; }
    }
}
