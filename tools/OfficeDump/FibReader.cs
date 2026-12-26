using System.Buffers.Binary;

namespace OfficeDump;

/// <summary>
/// Reads the FIB base and the fields that follow it from the WordDocument stream.
/// Field offsets and rules come from MS-DOC section 2.5.
/// </summary>
public static class FibReader
{
    /// <summary>Returns the FIB, or null with an error message when the stream is not a Word Binary File.</summary>
    public static (FibInfo? Fib, string? Error) Read(byte[] data)
    {
        const int fibBaseSize = 32;            // 2.5.2
        if (data.Length < fibBaseSize + 2)     // need csw as well
        {
            return (null, "WordDocument stream too short for a FIB");
        }

        ushort wIdent = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(0));
        if (wIdent != 0xA5EC)                  // 2.5.2: MUST be 0xA5EC
        {
            return (null, $"wIdent is 0x{wIdent:X4}, expected 0xA5EC");
        }

        ushort nFib = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(2));
        ushort flags = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(0x0A));

        // Flag bits A..M are read least significant bit first, in the order
        // the spec lists them (A is bit 0). See 2.5.2.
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

        // 2.5.1 layout: csw at 32, FibRgW97 (28 bytes) at 34, cslw at 62,
        // FibRgLw97 at 64. The text counts below assume csw = 14 and cslw = 22.
        ushort csw = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(32));
        const int cbMacOffset = 64;
        if (csw != 14)
        {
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
        // If cswNew is non-zero, FibRgCswNew follows, and nFibNew (2.5.11)
        // is the real version (2.5.14).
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

        return (fib, null);
    }

    private static long? ReadInt32(byte[] data, int offset) =>
        offset + 4 <= data.Length ? BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(offset)) : null;
}
