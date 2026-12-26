// <copyright file="BodyMode.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    /// <summary>How the main document body is written in the dump (ADR PLT-0007).</summary>
    internal enum BodyMode
    {
        /// <summary>The body as one string, with no revision or comment marks. The default.</summary>
        Plain,

        /// <summary>The body as segments, with each revision and comment anchor marked.</summary>
        Annotated,
    }
}
