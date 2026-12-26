// <copyright file="BodySegmenter.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Splits the main body into segments at revision runs and comment anchors (ADR PLT-0007). Positions are character
    /// positions (CPs), and the body string holds one character per CP. The segments cover the body in order, so their
    /// texts joined together give the body. A comment anchor is a segment of its own.
    /// </summary>
    internal static class BodySegmenter
    {
        /// <summary>Builds the segments of a body.</summary>
        /// <param name="body">The body text, one character per CP.</param>
        /// <param name="revisions">The revisions of the document, with CP ranges.</param>
        /// <param name="comments">The comments, with their anchor CPs.</param>
        /// <returns>The segments in document order.</returns>
        internal static List<BodySegment> Build(string body, IReadOnlyList<Revision> revisions, IReadOnlyList<Comment> comments)
        {
            ArgumentNullException.ThrowIfNull(body);
            ArgumentNullException.ThrowIfNull(revisions);
            ArgumentNullException.ThrowIfNull(comments);

            // Where a revision covers a character, the first revision that covers it wins.
            var revisionAt = new int?[body.Length];
            for (var i = 0; i < revisions.Count; i++)
            {
                var from = Math.Max(0, revisions[i].CpStart);
                var to = Math.Min(body.Length, revisions[i].CpEnd);
                for (var cp = from; cp < to; cp++)
                {
                    revisionAt[cp] ??= i;
                }
            }

            // A comment anchor overrides the revision at its character. The anchor is the only character of its segment.
            var anchorAt = new int?[body.Length];
            for (var i = 0; i < comments.Count; i++)
            {
                var cp = comments[i].AnchorCp;
                if (cp >= 0 && cp < body.Length)
                {
                    anchorAt[cp] ??= i;
                }
            }

            var segments = new List<BodySegment>();
            var pos = 0;
            while (pos < body.Length)
            {
                if (anchorAt[pos] is int comment)
                {
                    segments.Add(new BodySegment
                    {
                        Kind = "commentAnchor",
                        Text = body[pos].ToString(),
                        CommentIndex = comment,
                    });
                    pos++;
                    continue;
                }

                // Group the run of characters that share one revision, or none.
                var revision = revisionAt[pos];
                var end = pos + 1;
                while (end < body.Length && anchorAt[end] is null && revisionAt[end] == revision)
                {
                    end++;
                }

                var text = body.Substring(pos, end - pos);
                segments.Add(revision is int r
                    ? new BodySegment
                    {
                        Kind = revisions[r].Kind,
                        Text = text,
                        Author = revisions[r].Author,
                        Date = revisions[r].Date,
                    }
                    : new BodySegment { Kind = "text", Text = text });
                pos = end;
            }

            return segments;
        }
    }
}
