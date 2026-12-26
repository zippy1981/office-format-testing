// <copyright file="PptReader.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    using System;
    using System.Buffers.Binary;
    using System.Collections.Generic;
    using System.Text;

    /// <summary>
    /// Reads presentation comments from the PowerPoint Document stream (MS-PPT 2.1.2). Records have an 8-byte header
    /// (2.3.1): recVer and recInstance in 2 bytes, recType, recLen. A recVer of 0xF is a container. A Comment10Container
    /// (type 0x2EE0) holds a Comment10Atom (index) and CString atoms for the author (instance 0), text (instance 1),
    /// and initials (instance 2).
    /// </summary>
    internal static class PptReader
    {
        private const ushort RecordComment10 = 0x2EE0;
        private const ushort RecordComment10Atom = 0x2EE1;
        private const ushort RecordCString = 0x0FBA;
        private const ushort RecordBinaryTagDataBlob = 0x138B;
        private const int HeaderSize = 8;
        private const int MaxDepth = 64;

        /// <summary>Reads the presentation comments of a .ppt file.</summary>
        /// <param name="document">The PowerPoint Document stream.</param>
        /// <param name="notes">Receives notes when a record cannot be read.</param>
        /// <returns>The comments in stream order.</returns>
        internal static List<SlideComment> ReadComments(byte[] document, List<string> notes)
        {
            ArgumentNullException.ThrowIfNull(document);
            ArgumentNullException.ThrowIfNull(notes);

            var comments = new List<SlideComment>();
            Walk(document, 0, document.Length, 0, comments, notes);
            return comments;
        }

        // Walks sibling records between start and end. Containers, and the binary tag data blob, are searched for Comment10 containers.
        private static void Walk(byte[] data, int start, int end, int depth, List<SlideComment> into, List<string> notes)
        {
            if (depth > MaxDepth)
            {
                notes.Add("record nesting is deeper than 64; the rest of this branch is not read");
                return;
            }

            var pos = start;
            while (pos + HeaderSize <= end)
            {
                var verInst = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(pos));
                var recVer = verInst & 0xF;
                var type = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(pos + 2));
                var length = (long)BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(pos + 4));
                var bodyStart = pos + HeaderSize;
                if (bodyStart + length > end)
                {
                    notes.Add($"record type 0x{type:X4} at offset {pos} runs past its parent; the rest is not read");
                    return;
                }

                var bodyEnd = bodyStart + (int)length;
                if (type == RecordComment10)
                {
                    into.Add(ReadComment(data, bodyStart, bodyEnd, notes));
                }
                else if (recVer == 0xF || type == RecordBinaryTagDataBlob)
                {
                    // A BinaryTagDataBlob atom holds records too: the PP10 tag extension puts its comment containers there (2.5.24).
                    Walk(data, bodyStart, bodyEnd, depth + 1, into, notes);
                }

                pos = bodyEnd;
            }
        }

        // The children of a Comment10Container are atoms, not containers.
        private static SlideComment ReadComment(byte[] data, int start, int end, List<string> notes)
        {
            var comment = new SlideComment();
            var pos = start;
            while (pos + HeaderSize <= end)
            {
                var verInst = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(pos));
                var instance = verInst >> 4;
                var type = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(pos + 2));
                var length = (int)BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(pos + 4));
                var body = pos + HeaderSize;
                if (body + length > end)
                {
                    notes.Add("a Comment10 child record runs past its container");
                    break;
                }

                if (type == RecordComment10Atom && length >= 4)
                {
                    comment.Index = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(body));
                }
                else if (type == RecordCString)
                {
                    var value = TrimNulls(Encoding.Unicode.GetString(data, body, length));
                    switch (instance)
                    {
                        case 0:
                            comment.Author = value;
                            break;
                        case 1:
                            comment.Text = value;
                            break;
                        case 2:
                            comment.Initials = value;
                            break;
                        default:
                            break;
                    }
                }

                pos = body + length;
            }

            return comment;
        }

        // The string atoms may end with a NUL terminator (2.2.23 PrintableUnicodeString).
        private static string TrimNulls(string value) => value.TrimEnd('\0');
    }
}
