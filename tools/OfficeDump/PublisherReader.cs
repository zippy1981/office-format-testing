// <copyright file="PublisherReader.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    using System;
    using OpenMcdf;

    /// <summary>
    /// Recognises a Microsoft Publisher file (.pub) and reads its version from the start of the Contents stream.
    /// The layout follows libmspub (MPL-2.0, src/lib/MSPUBDocument.cpp getVersion): bytes E8 AC, a version byte
    /// (0x22 for Publisher 2000, 0x2C for 2002), then 00. Microsoft does not publish a Publisher format specification
    /// (see docs/formats/ms-pub/README.md), so the content is not parsed here.
    /// </summary>
    internal static class PublisherReader
    {
        private const string ContentsStream = "Contents";

        /// <summary>Gets the Publisher version as a string, from the Contents header, or null when not recognised.</summary>
        /// <param name="root">The compound file.</param>
        /// <returns>"2000", "2002", or null.</returns>
        internal static string? ReadVersion(RootStorage root)
        {
            ArgumentNullException.ThrowIfNull(root);

            if (!root.ContainsEntry(ContentsStream))
            {
                return null;
            }

            using var stream = root.OpenStream(ContentsStream);
            var head = new byte[4];
            if (stream.Read(head, 0, head.Length) < head.Length || head[0] != 0xE8 || head[1] != 0xAC || head[3] != 0x00)
            {
                return null;
            }

            return head[2] switch
            {
                0x22 => "2000",
                0x2C => "2002",
                _ => null,
            };
        }

        /// <summary>Gets a value indicating whether the file has the Publisher 2000 or 2002 layout (a Contents stream).</summary>
        /// <param name="root">The compound file.</param>
        /// <returns>True when the file has a Contents stream.</returns>
        internal static bool IsPublisher(RootStorage root)
        {
            ArgumentNullException.ThrowIfNull(root);
            return root.ContainsEntry(ContentsStream);
        }
    }
}
