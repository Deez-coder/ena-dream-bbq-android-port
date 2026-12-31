// The Supporter Edition's extras: one bundle of 0.6 GB with videos and pictures. Never held in memory as a whole. GPL-3.0-or-later.
using System.Buffers.Binary; using System.Text; using AssetsTools.NET; using AssetsTools.NET.Extra;

// What is inside a UnityFS bundle (LZ4 or not packed), read block by block: only the block in use is unpacked.
sealed class Bundle
{
    readonly Stream m_File; readonly List<(long at, int size, long packedAt, int packed, int kind)> m_Blocks = new(); readonly object m_Lock = new(); int m_Have = -1; byte[] m_Block = Array.Empty<byte>();
    public readonly List<(string name, long at, long size, bool asset)> Files = new(); public readonly string Engine;
    public Bundle(Stream file)
    {
        m_File = file; string Text() { var b = new List<byte>(); for (int c; (c = file.ReadByte()) > 0;) b.Add((byte)c); return Encoding.UTF8.GetString(b.ToArray()); }
        byte[] Get(int n) { var b = new byte[n]; file.ReadExactly(b); return b; } uint U32() => BinaryPrimitives.ReadUInt32BigEndian(Get(4)); long U64() => BinaryPrimitives.ReadInt64BigEndian(Get(8));
        if (Text() != "UnityFS" || U32() != 8) throw new Exception("not a bundle of this Unity version"); Text(); Engine = Text(); long total = U64(); int packed = (int)U32(), plain = (int)U32(); uint flags = U32();
        if (file.Length < total) throw new Exception("the bundle isn't complete"); if ((flags & 0x80) != 0) throw new Exception("the bundle's list is at its end"); file.Position = (file.Position + 15) & ~15L; var info = Unpack(Get(packed), plain, (int)flags & 63);
        long at = file.Position; if ((flags & 0x200) != 0) at = (at + 15) & ~15L; int p = 16; uint I32() { p += 4; return BinaryPrimitives.ReadUInt32BigEndian(info.AsSpan(p - 4)); } long I64() { p += 8; return BinaryPrimitives.ReadInt64BigEndian(info.AsSpan(p - 8)); }
        long pos = 0; for (int n = (int)I32(); n > 0; n--) { int size = (int)I32(), small = (int)I32(); int kind = BinaryPrimitives.ReadUInt16BigEndian(info.AsSpan(p)) & 63; p += 2; m_Blocks.Add((pos, size, at, small, kind)); pos += size; at += small; }
        for (int n = (int)I32(); n > 0; n--) { long o = I64(), size = I64(); uint kind = I32(); int end = Array.IndexOf(info, (byte)0, p); Files.Add((Encoding.UTF8.GetString(info, p, end - p), o, size, (kind & 4) != 0)); p = end + 1; if (o + size > pos) throw new Exception("the bundle's list doesn't fit"); }
    }
    static byte[] Unpack(byte[] b, int size, int kind) => kind switch { 0 => b, 2 or 3 => Lz4(b, size), _ => throw new Exception("packed in a way we don't read: " + kind) };
    public void Read(long at, Span<byte> to)
    {
        lock (m_Lock) while (to.Length > 0)
        {
            int lo = 0, hi = m_Blocks.Count - 1; while (lo < hi) { int mid = (lo + hi + 1) / 2; if (m_Blocks[mid].at <= at) lo = mid; else hi = mid - 1; } var b = m_Blocks[lo];
            if (m_Have != lo) { var raw = new byte[b.packed]; m_File.Position = b.packedAt; m_File.ReadExactly(raw); m_Block = Unpack(raw, b.size, b.kind); m_Have = lo; }
            int i = (int)(at - b.at), n = Math.Min(to.Length, b.size - i); if (n <= 0) throw new EndOfStreamException("past the end of the bundle"); m_Block.AsSpan(i, n).CopyTo(to); at += n; to = to[n..];
        }
    }
    public void Copy(long at, long size, Stream to) { var b = new byte[1 << 20]; while (size > 0) { int n = (int)Math.Min(size, b.Length); Read(at, b.AsSpan(0, n)); to.Write(b, 0, n); at += n; size -= n; } }
    public static byte[] Lz4(ReadOnlySpan<byte> s, int size)
    {
        var o = new byte[size]; int i = 0, p = 0;
        while (i < s.Length)
        {
            int t = s[i++], n = t >> 4; if (n == 15) { int x; do { x = s[i++]; n += x; } while (x == 255); } s.Slice(i, n).CopyTo(o.AsSpan(p)); i += n; p += n; if (i >= s.Length) break;
            int back = s[i] | s[i + 1] << 8; i += 2; n = t & 15; if (n == 15) { int x; do { x = s[i++]; n += x; } while (x == 255); } n += 4; for (int k = 0; k < n; k++, p++) o[p] = o[p - back];
        }
        if (p != size) throw new Exception($"LZ4: {p} of {size}"); return o;
    }
}

// An H.264 file's picture size (its track header). The phone writes a see-through clip at half or a quarter of the size when its encoder is too small (VideoConverter.java);
// the clip must then say that size. For any other file, and for one at full size, the clip keeps what it says.
static class Mp4
{
    static (int w, int h) Size(string file)
    {
        using var f = File.OpenRead(file); var head = new byte[8]; long end = f.Length;
        while (f.Position + 8 <= end)
        {
            long at = f.Position; f.ReadExactly(head); long n = BinaryPrimitives.ReadUInt32BigEndian(head); var kind = Encoding.ASCII.GetString(head, 4, 4); int skip = 8;
            if (n == 1) { f.ReadExactly(head); n = BinaryPrimitives.ReadInt64BigEndian(head); skip = 16; } else if (n == 0) n = end - at;
            if (n < skip || at + n > end) break;
            if (kind is "moov" or "trak") { end = at + n; continue; }      // go inside
            if (kind == "tkhd") { f.Position = at + n - 8; f.ReadExactly(head); return ((int)(BinaryPrimitives.ReadUInt32BigEndian(head) >> 16), (int)(BinaryPrimitives.ReadUInt32BigEndian(head.AsSpan(4)) >> 16)); }
            f.Position = at + n;
        }
        return (0, 0);
    }
    public static void Fit(string mp4, AssetTypeValueField clip)
    {
        if (!mp4.EndsWith(".split.mp4")) return; var (w, h) = Size(mp4); int fw = (int)clip["Width"].AsUInt, fh = (int)clip["Height"].AsUInt;
        foreach (int k in new[] { 2, 4 })
        {
            int a = fw / k & ~1, b = fh / k & ~1; if (w / 2 < a || w / 2 >= a + 16 || h < b || h >= b + 16) continue;      // an encoder may round up to whole blocks
            clip["Width"].AsUInt = (uint)a; clip["Height"].AsUInt = (uint)b; Console.WriteLine($"  video {clip["m_Name"].AsString}: smaller, {a}x{b} instead of {fw}x{fh}"); return;
        }
    }
}

static class Supporter
{
    // <data>: the game's data folder, or with --ask the app's answers; the bundle is the only file read. videos: <name>.mp4 / .split.mp4 in there are used; missing ones are asked of the app: "clip <name>" once <name>.webm lies there, the app answers
    // 1 or 0 (4 bytes). A clip nobody converted stays VP8. webm: write the originals there and end (tests on the PC, tools/videos.sh).
    public static void Run(string data, string tpk, string target, string cache, string videos, string? webm, int cores, long budget, bool pc)
    {
        var name = Source.List("StreamingAssets/aa").FirstOrDefault(f => Path.GetFileName(f).StartsWith("supportercontent", StringComparison.OrdinalIgnoreCase)) ?? throw Source.Missing("the Supporter Edition's bundle is");
        using var file = Source.Open(name); var b = new Bundle(file); var main = b.Files.Single(f => f.asset); (string name, long at, long size, bool asset) Part(string path) => b.Files.Single(f => f.name == Path.GetFileName(path));
        var am = new AssetsManager(); am.LoadClassPackage(tpk); var bytes = new byte[main.size]; b.Read(main.at, bytes); var af = am.LoadAssetsFile(new MemoryStream(bytes), main.name, false); am.LoadClassDatabaseFromPackage(af.file.Metadata.UnityVersion);
        var pictures = af.file.AssetInfos.Where(a => a.TypeId == 28).Select(a => (a, v: am.GetBaseField(af, a))).OrderByDescending(x => (long)x.v["m_Width"].AsInt * x.v["m_Height"].AsInt).ToList(); var clips = af.file.AssetInfos.Where(a => a.TypeId == 329).Select(a => (a, v: am.GetBaseField(af, a))).ToList();
        if (pictures.Count == 0 || clips.Count == 0) throw new Exception("no extras in the bundle"); Directory.CreateDirectory(cache); Directory.CreateDirectory(videos);
        (long at, long size) Film(AssetTypeValueField v) { var x = v["m_ExternalResources"]; var p = Part(x["m_Source"].AsString); long at = (long)x["m_Offset"].AsULong, size = (long)x["m_Size"].AsULong; if (at + size > p.size) throw new Exception("a video outside its file"); return (p.at + at, size); }
        void Extract(AssetTypeValueField v, string to) { var (at, size) = Film(v); using var o = File.Create(to); b.Copy(at, size, o); }
        if (webm != null) { Directory.CreateDirectory(webm); foreach (var (_, v) in clips) Extract(v, Path.Combine(webm, v["m_Name"].AsString + ".webm")); Console.WriteLine($"{clips.Count} videos written"); Console.WriteLine("finished"); return; }
        string? Converted(string clip) => new[] { ".split.mp4", ".mp4" }.Select(x => Path.Combine(videos, clip + x)).FirstOrDefault(File.Exists);

        // videos count by their size in 100 KB, pictures by their pixels
        long Weight(AssetTypeValueField v) => 1 + (long)v["m_Width"].AsInt * v["m_Height"].AsInt / 40000; long steps = clips.Sum(c => 1 + Film(c.v).size / 100000) + pictures.Sum(p => Weight(p.v)), step = 0; object said = new(); void Step(long n) { lock (said) { step += n; Console.Out.Write($"progress {step} {steps}\n"); Console.Out.Flush(); } }
        int kept = 0; Astc.Light = true;      // the game loads all of them with its main menu
        foreach (var (_, v) in clips)
        {
            var n = v["m_Name"].AsString; if (Converted(n) == null && Source.Asks) { var w = Path.Combine(videos, n + ".webm"); Extract(v, w); if (Source.Tell("clip " + n) != 1) Console.WriteLine($"  video {n} stays as it is"); File.Delete(w); }
            if (Converted(n) == null) kept++; Step(1 + Film(v).size / 100000);
        }

        var made = new Dictionary<long, Astc.Result>(); var todo = new System.Collections.Concurrent.ConcurrentQueue<(AssetFileInfo a, AssetTypeValueField v)>(pictures); long busy = 0; object gate = new(); Exception? failed = null;
        var workers = Enumerable.Range(0, cores).Select(_ => new Thread(() => { try { while (failed == null && todo.TryDequeue(out var j)) Picture(j.a, j.v); } catch (Exception e) { failed = e; lock (gate) Monitor.PulseAll(gate); } finally { Astc.Done(); } })).ToList(); foreach (var t in workers) t.Start(); foreach (var t in workers) t.Join(); if (failed != null) throw new Exception(failed.Message, failed);
        void Picture(AssetFileInfo a, AssetTypeValueField v)
        {
            int f = v["m_TextureFormat"].AsInt, w = v["m_Width"].AsInt, h = v["m_Height"].AsInt; if (f is not (3 or 4 or 10 or 12 or 25 or 28 or 29) || v["m_ImageCount"].AsInt != 1) { Console.WriteLine($"  picture left alone, format {f}: {v["m_Name"].AsString}"); Step(Weight(v)); return; }
            long need = Astc.Need(f, w, h); lock (gate) { while (busy > 0 && busy + need > budget) Monitor.Wait(gate); busy += need; }
            try
            {
                var s = v["m_StreamData"]; byte[] raw; if (s["path"].AsString != "" && s["size"].AsUInt > 0) { var p = Part(s["path"].AsString); long at = (long)s["offset"].AsULong; raw = new byte[s["size"].AsUInt]; if (at + raw.Length > p.size) throw new Exception("a picture outside its file"); b.Read(p.at + at, raw); } else raw = v["image data"].AsByteArray;
                var x = Astc.Best(v["m_Name"].AsString, raw, f, w, h, v["m_MipCount"].AsInt, 1, v["m_ColorSpace"].AsInt == 1, v["m_LightmapFormat"].AsInt == 3, cache);
                if (pc && x.Format != 4) { if (v["m_MipCount"].AsInt != 1) throw new Exception("smaller levels, not expected here"); x = new Astc.Result(4, Astc.Decode(x.Data, w, h, v["m_ColorSpace"].AsInt == 1, x.Format switch { 48 => 4, 49 => 5, 50 => 6, _ => 8 }), x.Db); }      // Unity's Windows player can't show ASTC
                lock (made) made[a.PathId] = x; Step(Weight(v));
            }
            finally { lock (gate) { busy -= need; Monitor.PulseAll(gate); } }
        }

        string images = main.name + ".resS", films = main.name + ".resource"; var parts = new Dictionary<string, (long size, List<(long at, Action<Stream> write)> l)> { [images] = (0, new()), [films] = (0, new()) };
        long Put(string part, long size, Action<Stream> write) { var (end, l) = parts[part]; long at = (end + 15) & ~15L; l.Add((at, write)); parts[part] = (at + size, l); return at; }
        foreach (var (a, v) in pictures)
        {
            var s = v["m_StreamData"]; long at, size; if (made.TryGetValue(a.PathId, out var x)) { size = x.Length; at = Put(images, size, x.CopyTo); v["m_TextureFormat"].AsInt = x.Format; v["m_CompleteImageSize"].AsUInt = (uint)size; v["m_IsReadable"].AsBool = false; v["image data"].AsByteArray = Array.Empty<byte>(); }
            else if (s["path"].AsString == "" || s["size"].AsUInt == 0) continue; else { var p = Part(s["path"].AsString); long from = p.at + (long)s["offset"].AsULong; size = s["size"].AsUInt; long n = size; at = Put(images, size, o => b.Copy(from, n, o)); }
            s["path"].AsString = $"archive:/{main.name}/{images}"; s["offset"].AsULong = (ulong)at; s["size"].AsUInt = (uint)size; a.SetNewData(v);
        }
        foreach (var (a, v) in clips)
        {
            var x = v["m_ExternalResources"]; long at, size; if (Converted(v["m_Name"].AsString) is { } mp4)      // as in Program.cs, "pack". Four of these videos carry sound; the game's window for them has sound switched off
            {
                size = new FileInfo(mp4).Length; at = Put(films, size, o => { using var i = File.OpenRead(mp4); i.CopyTo(o, 1 << 20); }); foreach (var q in new[] { "m_AudioChannelCount", "m_AudioSampleRate", "m_AudioLanguage" }) v[q]["Array"].Children.Clear();
                v["m_Format"].AsInt = 1; v["m_HasSplitAlpha"].AsBool = mp4.EndsWith(".split.mp4"); v["m_OriginalPath"].AsString = Path.ChangeExtension(v["m_OriginalPath"].AsString, ".mp4"); Mp4.Fit(mp4, v);
            }
            else { var (from, n) = Film(v); size = n; at = Put(films, n, o => b.Copy(from, n, o)); }
            x["m_Source"].AsString = $"archive:/{main.name}/{films}"; x["m_Offset"].AsULong = (ulong)at; x["m_Size"].AsULong = (ulong)size; a.SetNewData(v);
        }
        af.file.Metadata.TargetPlatform = pc ? 19u : 13u; var head = new MemoryStream(); af.file.Write(new AssetsFileWriter(head)); Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        void All(Stream o, string part) { long start = o.Position; foreach (var (at, write) in parts[part].l) { while (o.Position < start + at) o.WriteByte(0); write(o); } }
        UnityFs.Write(target + ".part", b.Engine, new List<(string name, long size, Action<Stream> write, bool asset)> { (main.name, head.Length, o => head.WriteTo(o), true), (images, parts[images].size, o => All(o, images), false), (films, parts[films].size, o => All(o, films), false) }, true); File.Move(target + ".part", target, true);
        if (made.Count > 0) Console.WriteLine("pictures by format: " + string.Join(", ", made.Values.GroupBy(x => x.Format).OrderBy(g => g.Key).Select(g => $"{g.Count()} x {g.Key}")) + $"; lowest quality {made.Values.Min(x => x.Db):0.0} dB, middle {made.Values.Select(x => x.Db).Order().ElementAt(made.Count / 2):0.0} dB");
        Console.WriteLine($"Supporter Edition: {pictures.Count} pictures ({parts[images].size >> 20} MB), {clips.Count} videos ({parts[films].size >> 20} MB, {kept} as they were)"); using (var me = System.Diagnostics.Process.GetCurrentProcess()) Console.WriteLine($"most memory {me.PeakWorkingSet64 >> 20} MB; {Source.Asked} reads through the app, {Source.Bytes >> 20} MB"); Console.WriteLine("finished");
    }
}
