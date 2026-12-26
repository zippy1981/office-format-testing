// <copyright file="FibInfo.cs" company="office-format-testing contributors">
// Licensed under the MIT License. See LICENSE in the project root.
// </copyright>

namespace OfficeDump
{
    using System.Collections.Generic;
    using System.Text.Json.Serialization;

    /// <summary>Fields read from the File Information Block (MS-DOC 2.5).</summary>
    internal sealed class FibInfo
    {
        /// <summary>Gets or sets wIdent (2.5.2), which must be 0xA5EC.</summary>
        [JsonPropertyName("wIdent")]
        public string WIdent { get; set; } = string.Empty;

        /// <summary>Gets or sets FibBase.nFib (2.5.2).</summary>
        [JsonPropertyName("nFib")]
        public string NFib { get; set; } = string.Empty;

        /// <summary>Gets or sets a value indicating whether fDot (flag A) is set.</summary>
        [JsonPropertyName("fDot")]
        public bool FDot { get; set; }

        /// <summary>Gets or sets a value indicating whether fGlsy (flag B) is set.</summary>
        [JsonPropertyName("fGlsy")]
        public bool FGlsy { get; set; }

        /// <summary>Gets or sets a value indicating whether fComplex (flag C) is set.</summary>
        [JsonPropertyName("fComplex")]
        public bool FComplex { get; set; }

        /// <summary>Gets or sets a value indicating whether fHasPic (flag D) is set.</summary>
        [JsonPropertyName("fHasPic")]
        public bool FHasPic { get; set; }

        /// <summary>Gets or sets cQuickSaves (flag E, 4 bits).</summary>
        [JsonPropertyName("cQuickSaves")]
        public int CQuickSaves { get; set; }

        /// <summary>Gets or sets a value indicating whether fEncrypted (flag F) is set.</summary>
        [JsonPropertyName("fEncrypted")]
        public bool FEncrypted { get; set; }

        /// <summary>Gets or sets which table stream is used, from fWhichTblStm (flag G).</summary>
        [JsonPropertyName("fWhichTblStm")]
        public string FWhichTblStm { get; set; } = string.Empty;

        /// <summary>Gets or sets a value indicating whether fReadOnlyRecommended (flag H) is set.</summary>
        [JsonPropertyName("fReadOnlyRecommended")]
        public bool FReadOnlyRecommended { get; set; }

        /// <summary>Gets or sets a value indicating whether fWriteReservation (flag I) is set.</summary>
        [JsonPropertyName("fWriteReservation")]
        public bool FWriteReservation { get; set; }

        /// <summary>Gets or sets a value indicating whether fExtChar (flag J) is set.</summary>
        [JsonPropertyName("fExtChar")]
        public bool FExtChar { get; set; }

        /// <summary>Gets or sets a value indicating whether fLoadOverride (flag K) is set.</summary>
        [JsonPropertyName("fLoadOverride")]
        public bool FLoadOverride { get; set; }

        /// <summary>Gets or sets a value indicating whether fFarEast (flag L) is set.</summary>
        [JsonPropertyName("fFarEast")]
        public bool FFarEast { get; set; }

        /// <summary>Gets or sets a value indicating whether fObfuscated (flag M) is set.</summary>
        [JsonPropertyName("fObfuscated")]
        public bool FObfuscated { get; set; }

        /// <summary>Gets or sets cbRgFcLcb (2.5.5), the count of 64-bit values in FibRgFcLcb.</summary>
        [JsonPropertyName("cbRgFcLcb")]
        public int? CbRgFcLcb { get; set; }

        /// <summary>Gets or sets cswNew (2.5.11), zero when FibRgCswNew is absent.</summary>
        [JsonPropertyName("cswNew")]
        public int? CswNew { get; set; }

        /// <summary>Gets or sets nFibNew (2.5.11), present only when cswNew is non-zero.</summary>
        [JsonPropertyName("nFibNew")]
        public string? NFibNew { get; set; }

        /// <summary>Gets or sets the version that applies, following 2.5.14.</summary>
        [JsonPropertyName("effectiveNFib")]
        public string? EffectiveNFib { get; set; }

        /// <summary>Gets or sets cbMac (2.5.4), the bytes written to the WordDocument stream.</summary>
        [JsonPropertyName("cbMac")]
        public uint? CbMac { get; set; }

        /// <summary>Gets or sets ccpText (2.5.4), the CP count of the main document.</summary>
        [JsonPropertyName("ccpText")]
        public long? CcpText { get; set; }

        /// <summary>Gets or sets ccpFtn (2.5.4), the CP count of the footnotes.</summary>
        [JsonPropertyName("ccpFtn")]
        public long? CcpFtn { get; set; }

        /// <summary>Gets or sets ccpHdd (2.5.4), the CP count of the headers and footers.</summary>
        [JsonPropertyName("ccpHdd")]
        public long? CcpHdd { get; set; }

        /// <summary>Gets or sets ccpAtn (2.5.4), the CP count of the comments.</summary>
        [JsonPropertyName("ccpAtn")]
        public long? CcpAtn { get; set; }

        /// <summary>Gets or sets ccpEdn (2.5.4), the CP count of the endnotes.</summary>
        [JsonPropertyName("ccpEdn")]
        public long? CcpEdn { get; set; }

        /// <summary>Gets or sets ccpTxbx (2.5.4), the CP count of the textboxes.</summary>
        [JsonPropertyName("ccpTxbx")]
        public long? CcpTxbx { get; set; }

        /// <summary>Gets or sets ccpHdrTxbx (2.5.4), the CP count of the header textboxes.</summary>
        [JsonPropertyName("ccpHdrTxbx")]
        public long? CcpHdrTxbx { get; set; }

        /// <summary>
        /// Gets the author names of tracked changes and comments, from SttbfRMark (2.9.290), in table order.
        /// Null when the table was not read (for example, when the file is encrypted).
        /// </summary>
        [JsonPropertyName("revisionAuthors")]
        [JsonInclude]
        public List<string>? RevisionAuthors { get; private set; }

        /// <summary>Gets the warnings about values that do not match the spec.</summary>
        [JsonPropertyName("notes")]
        [JsonInclude]
        public List<string> Notes { get; private set; } = new List<string>();

        /// <summary>Sets the revision author list. Called by the reader after it has parsed SttbfRMark.</summary>
        /// <param name="authors">The author names, in table order.</param>
        internal void SetRevisionAuthors(List<string> authors)
        {
            this.RevisionAuthors = authors;
        }
    }
}
