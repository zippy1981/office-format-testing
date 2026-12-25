// OfficeDump: dumps the structure of a Word 97-2003 (.doc) binary file as JSON.
//
// Slice 1 (Phase 1): OLE entries (via OpenMcdf) and the FIB base fields
// from MS-DOC section 2.5. Later slices add the full FIB, PLCs, and
// YAML/XML output. Spec references are given per field.
//
// Usage: dotnet run --project tools/OfficeDump -- <file.doc>

using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Serialization;
using OpenMcdf;

if (args.Length != 1)
{
    Console.Error.WriteLine("usage: OfficeDump <file.doc>");
    return 2;
}

var path = args[0];
var report = new Report { File = Path.GetFileName(path) };

using (var root = RootStorage.OpenRead(path))
{
    ListEntries(root, prefix: "", report.Entries);

    if (!root.TryOpenStream("WordDocument", out var wordStream) || wordStream is null)
    {
        report.Error = "no WordDocument stream: not a Word Binary File (MS-DOC 2.1.1)";
    }
    else
    {
        var data = new byte[wordStream.Length];
        wordStream.ReadExactly(data, 0, data.Length);
        report.Fib = ReadFibBase(data, report);
    }
}

// Walks every storage and stream, depth first, and records paths like
// "ObjectPool/_1234567890/\u0003ObjInfo". Names are shown as-is, so control
// characters such as \u0003 and \u0005 remain visible in the dump.
static void ListEntries(Storage storage, string prefix, List<DumpEntry> into)
{
    foreach (var entry in storage.EnumerateEntries())
    {
        var path = prefix + entry.Name;
        if (entry.Type == EntryType.Stream)
        {
            into.Add(new DumpEntry { Name = path, Kind = "stream", Size = entry.Length });
        }
        else if (entry.Type == EntryType.Storage)
        {
            into.Add(new DumpEntry { Name = path + "/", Kind = "storage", Size = null });
            if (storage.TryOpenStorage(entry.Name, out var child) && child is not null)
            {
                ListEntries(child, path + "/", into);
            }
        }
    }
}

var options = new JsonSerializerOptions
{
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
};
Console.WriteLine(JsonSerializer.Serialize(report, options));
return report.Error is null ? 0 : 1;

// MS-DOC 2.5.2 FibBase: 32 bytes, fixed. Flag bits A..M are read least
// significant bit first, in the order the spec lists them (A is bit 0).
static FibInfo? ReadFibBase(byte[] data, Report report)
{
    const int fibBaseSize = 32;            // 2.5.2
    if (data.Length < fibBaseSize + 2)     // need csw as well
    {
        report.Error = "WordDocument stream too short for a FIB";
        return null;
    }

    ushort wIdent = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(0));
    if (wIdent != 0xA5EC)                  // 2.5.2: MUST be 0xA5EC
    {
        report.Error = $"wIdent is 0x{wIdent:X4}, expected 0xA5EC";
        return null;
    }

    ushort nFib = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(2));
    ushort flags = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(0x0A));

    var fib = new FibInfo
    {
        WIdent = $"0x{wIdent:X4}",
        NFib = $"0x{nFib:X4}",
        FDot = (flags & (1 << 0)) != 0,
        FGlsy = (flags & (1 << 1)) != 0,
        FComplex = (flags & (1 << 2)) != 0,
        FHasPic = (flags & (1 << 3)) != 0,
        CQuickSaves = (flags >> 4) & 0xF,
        FEncrypted = (flags & (1 << 8)) != 0,
        FWhichTblStm = (flags & (1 << 9)) != 0 ? "1Table" : "0Table",
        FReadOnlyRecommended = (flags & (1 << 10)) != 0,
        FWriteReservation = (flags & (1 << 11)) != 0,
        FExtChar = (flags & (1 << 12)) != 0,
        FLoadOverride = (flags & (1 << 13)) != 0,
        FFarEast = (flags & (1 << 14)) != 0,
        FObfuscated = (flags & (1 << 15)) != 0,
    };

    // 2.5.4 FibRgLw97 follows the csw/FibRgW97 and cslw fields.
    // csw (2.5.1) is at 32, FibRgW97 is 28 bytes after it (34..61),
    // cslw is at 62, and FibRgLw97 starts at 64.
    ushort csw = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(32));
    const int cbMacOffset = 64;            // FibRgLw97 starts here when csw == 14
    if (csw != 14)
    {
        // Spec 2.5.15: FibRgW97 is 28 bytes (csw = 14). Other values are
        // read with the fixed layout below and flagged in the output.
        fib.Notes.Add($"csw={csw}, expected 14 (FibRgW97 is 28 bytes); text counts may be wrong");
    }

    if (data.Length >= cbMacOffset + 4)
    {
        fib.CbMac = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(cbMacOffset));
    }
    fib.CcpText = ReadInt32(data, 76);     // ccpText (2.5.4)
    fib.CcpFtn = ReadInt32(data, 80);      // ccpFtn
    fib.CcpHdd = ReadInt32(data, 84);      // ccpHdd
    fib.CcpAtn = ReadInt32(data, 92);      // ccpAtn
    fib.CcpEdn = ReadInt32(data, 96);      // ccpEdn
    fib.CcpTxbx = ReadInt32(data, 100);    // ccpTxbx
    fib.CcpHdrTxbx = ReadInt32(data, 104); // ccpHdrTxbx

    // 2.5.1 layout after FibRgLw97: cbRgFcLcb (2 bytes) at 152, the
    // FibRgFcLcb blob (cbRgFcLcb * 8 bytes) at 154, then cswNew (2 bytes).
    // If cswNew is non-zero, FibRgCswNew follows and nFibNew (2.5.11) is
    // the real version. 2.5.14 says to use it in that case.
    const int cbRgFcLcbOffset = 152;
    if (data.Length >= cbRgFcLcbOffset + 2)
    {
        ushort cbRgFcLcb = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(cbRgFcLcbOffset));
        fib.CbRgFcLcb = cbRgFcLcb;
        int cswNewOffset = cbRgFcLcbOffset + 2 + 8 * cbRgFcLcb;
        if (data.Length >= cswNewOffset + 2)
        {
            ushort cswNew = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(cswNewOffset));
            fib.CswNew = cswNew;
            if (cswNew != 0 && data.Length >= cswNewOffset + 4)
            {
                ushort nFibNew = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(cswNewOffset + 2));
                fib.NFibNew = $"0x{nFibNew:X4}";
                fib.EffectiveNFib = $"0x{nFibNew:X4}";
                if (nFibNew is not (0x00D9 or 0x0101 or 0x010C or 0x0112))
                {
                    fib.Notes.Add($"nFibNew 0x{nFibNew:X4} is not one of the values listed in 2.5.11");
                }
            }
            else
            {
                fib.EffectiveNFib = fib.NFib;
            }
        }
    }

    if (fib.EffectiveNFib is not null && fib.EffectiveNFib != fib.NFib)
    {
        fib.Notes.Add($"FibBase.nFib is {fib.NFib} but FibRgCswNew.nFibNew is {fib.EffectiveNFib}; 2.5.14 uses nFibNew");
    }

    return fib;
}

static long? ReadInt32(byte[] data, int offset) =>
    offset + 4 <= data.Length ? BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(offset)) : null;

class Report
{
    [JsonPropertyName("file")] public string File { get; set; } = "";
    [JsonPropertyName("error")] public string? Error { get; set; }
    [JsonPropertyName("entries")] public List<DumpEntry> Entries { get; } = new();
    [JsonPropertyName("fib")] public FibInfo? Fib { get; set; }
}

class DumpEntry
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("kind")] public string Kind { get; set; } = "";
    [JsonPropertyName("size")] public long? Size { get; set; }
}

class FibInfo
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
