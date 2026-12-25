using OpenMcdf;

namespace OfficeDump;

/// <summary>Opens a Word Binary File and builds the dump (OLE entries plus FIB).</summary>
public static class OleDumper
{
    public static Report Dump(string path)
    {
        var report = new Report { File = Path.GetFileName(path) };

        using var root = RootStorage.OpenRead(path);
        ListEntries(root, prefix: "", report.Entries);

        if (!root.TryOpenStream("WordDocument", out var wordStream) || wordStream is null)
        {
            report.Error = "no WordDocument stream: not a Word Binary File (MS-DOC 2.1.1)";
            return report;
        }

        var data = new byte[wordStream.Length];
        wordStream.ReadExactly(data, 0, data.Length);
        var (fib, error) = FibReader.Read(data);
        report.Fib = fib;
        report.Error = error;
        return report;
    }

    /// <summary>Walks every storage and stream depth first, recording paths like "ObjectPool/_123/\u0003ObjInfo".</summary>
    public static void ListEntries(Storage storage, string prefix, List<DumpEntry> into)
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
}
