// <copyright file="DumpFormat.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    /// <summary>The text formats a dump can be written in.</summary>
    internal enum DumpFormat
    {
        /// <summary>JSON, the default.</summary>
        Json,

        /// <summary>XML, with each element's type in a "type" attribute.</summary>
        Xml,

        /// <summary>YAML, with camel-case keys.</summary>
        Yaml,
    }
}
