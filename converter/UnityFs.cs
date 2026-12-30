// Writes an uncompressed UnityFS archive (format 8). The file with the AssetBundle object comes first. From an earlier port by the author. GPL-3.0-or-later.
using System.Text;
static class UnityFs
{
    static void Big(Stream s, ulong v, int n) { for (int i = n - 1; i >= 0; i--) s.WriteByte((byte)(v >> (8 * i))); }
    static void Text(Stream s, string t) { s.Write(Encoding.UTF8.GetBytes(t)); s.WriteByte(0); }
    public static void Write(string path, string unity, List<(string name, string file, bool asset)> files, bool flush = false) => Write(path, unity, files.Select(f => (f.name, new FileInfo(f.file).Length, (Action<Stream>)(o => { using var i = File.OpenRead(f.file); i.CopyTo(o, 1 << 20); }), f.asset)).ToList(), flush);
    // flush: only return once the file is on the storage, because the original will be deleted
    public static void Write(string path, string unity, List<(string name, long size, Action<Stream> write, bool asset)> files, bool flush)
    {
        long total = 0; var at = new List<long>();
        foreach (var f in files) { at.Add(total); total = (total + f.size + 15) & ~15L; }
        var blocks = new List<long>(); for (long left = total; left > 0; left -= blocks[^1]) blocks.Add(Math.Min(left, 1 << 30));
        var info = new MemoryStream(); info.Write(new byte[16]); Big(info, (ulong)blocks.Count, 4);
        foreach (var b in blocks) { Big(info, (ulong)b, 4); Big(info, (ulong)b, 4); Big(info, 0, 2); }
        Big(info, (ulong)files.Count, 4);
        for (int i = 0; i < files.Count; i++) { Big(info, (ulong)at[i], 8); Big(info, (ulong)files[i].size, 8); Big(info, files[i].asset ? 4u : 0u, 4); Text(info, files[i].name); }
        using var o = File.Create(path);
        Text(o, "UnityFS"); Big(o, 8, 4); Text(o, "5.x.x"); Text(o, unity); long sizeAt = o.Position;
        Big(o, 0, 8); Big(o, (ulong)info.Length, 4); Big(o, (ulong)info.Length, 4); Big(o, 0x240, 4);
        void Align() { while (o.Position % 16 != 0) o.WriteByte(0); }
        Align(); info.WriteTo(o); Align(); long start = o.Position;
        for (int i = 0; i < files.Count; i++) { while (o.Position < start + at[i]) o.WriteByte(0); files[i].write(o); if (o.Position != start + at[i] + files[i].size) throw new Exception($"{files[i].name}: wrote {o.Position - start - at[i]} of {files[i].size} bytes"); }
        while (o.Position < start + total) o.WriteByte(0);
        long end = o.Position; o.Position = sizeAt; Big(o, (ulong)end, 8); if (flush) o.Flush(true);
    }
}
