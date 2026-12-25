using System.Text.Json.Serialization;

namespace OfficeDump;

/// <summary>The whole dump for one file. Serialized as the tool's JSON output.</summary>
public class Report
{
    [JsonPropertyName("file")] public string File { get; set; } = "";
    [JsonPropertyName("error")] public string? Error { get; set; }
    [JsonPropertyName("entries")] public List<DumpEntry> Entries { get; } = new();
    [JsonPropertyName("fib")] public FibInfo? Fib { get; set; }
}

/// <summary>One OLE storage or stream. Names keep control characters such as \u0003 and \u0005.</summary>
public class DumpEntry
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("kind")] public string Kind { get; set; } = "";
    [JsonPropertyName("size")] public long? Size { get; set; }
}

/// <summary>Fields read from the File Information Block (MS-DOC 2.5).</summary>
public class FibInfo
{
    [JsonPropertyName("wIdent")] public string WIdent { get; set; } = "";
    [JsonPropertyName("nFib")] public string NFib { get; set; } = "";
    [JsonPropertyName("fDot")] public bool FDot { get; set; }
    [JsonPropertyName("fGlsy")] public bool FGlsy { get; set; }
    [JsonPropertyName("fComplex")] public bool FComplex { get; set; }
    [JsonPropertyName("fHasPic")] public bool FHasPic { get; set; }
    [JsonPropertyName("cQuickSaves")] public int CQuickSaves { get; set; }
    [JsonPropertyName("fEncrypted")] public bool FEncrypted { get; set; }
    [JsonPropertyName("fWhichTblStm")] public string FWhichTblStm { get; set; } = "";
    [JsonPropertyName("fReadOnlyRecommended")] public bool FReadOnlyRecommended { get; set; }
    [JsonPropertyName("fWriteReservation")] public bool FWriteReservation { get; set; }
    [JsonPropertyName("fExtChar")] public bool FExtChar { get; set; }
    [JsonPropertyName("fLoadOverride")] public bool FLoadOverride { get; set; }
    [JsonPropertyName("fFarEast")] public bool FFarEast { get; set; }
    [JsonPropertyName("fObfuscated")] public bool FObfuscated { get; set; }
    [JsonPropertyName("cbRgFcLcb")] public int? CbRgFcLcb { get; set; }
    [JsonPropertyName("cswNew")] public int? CswNew { get; set; }
    [JsonPropertyName("nFibNew")] public string? NFibNew { get; set; }
    [JsonPropertyName("effectiveNFib")] public string? EffectiveNFib { get; set; }
    [JsonPropertyName("cbMac")] public uint? CbMac { get; set; }
    [JsonPropertyName("ccpText")] public long? CcpText { get; set; }
    [JsonPropertyName("ccpFtn")] public long? CcpFtn { get; set; }
    [JsonPropertyName("ccpHdd")] public long? CcpHdd { get; set; }
    [JsonPropertyName("ccpAtn")] public long? CcpAtn { get; set; }
    [JsonPropertyName("ccpEdn")] public long? CcpEdn { get; set; }
    [JsonPropertyName("ccpTxbx")] public long? CcpTxbx { get; set; }
    [JsonPropertyName("ccpHdrTxbx")] public long? CcpHdrTxbx { get; set; }
    [JsonPropertyName("notes")] public List<string> Notes { get; } = new();
}
