// "ena-convert thin <play folder> <classdata.tpk> <out file>": simpler versions of the heaviest fixed models in the prepared packs, for showing them far away (Boot/Thin.cs reads the file).
// Outworld draws 440,000 triangles a frame, most of them market stalls 40 to 150 m off in the fog. Models that Unity joined can cover a whole street: each of their parts is cut into squares of 48 m first, in full and in simpler versions, so that every square can be simpler, or left out, by itself. Done during set-up and after an update of the app, like the walls. The work itself: meshoptimizer (tools/thin). GPL-3.0-or-later.
using System.Numerics; using System.Reflection; using System.Runtime.InteropServices; using System.Text; using AssetsTools.NET; using AssetsTools.NET.Extra;
static class Thin
{
    [DllImport("thin")] static extern unsafe int thin_make(uint* to, uint* from, int corners, float* points, int count, float* also, int each, float* weights, float error, uint options, float* off);
    [DllImport("thin")] static extern unsafe int thin_rough(uint* to, uint* from, int corners, float* points, int count, float error, float* off);
    static readonly string s_Own = OperatingSystem.IsWindows() ? Environment.GetEnvironmentVariable("THIN") : Path.Combine(AppContext.BaseDirectory, "libthin.so"); static IntPtr s_Lib;
    public static IntPtr Find(string name) => name != "thin" || s_Own == null ? IntPtr.Zero : s_Lib != IntPtr.Zero ? s_Lib : s_Lib = NativeLibrary.Load(s_Own);
    const int Least = 4000; static readonly float[] s_Off = { .04f, .1f, .25f, .5f }; const float Rough = .2f; const uint Prune = 8, Free = 32;      // triangles of a model worth it; metres it may be off; from here on the rough way, if it leaves less
    sealed record Level(float Off, int Count, int[] Corners, long At);
    sealed record Piece(int Part, int X, int Z, Vector3 Lo, Vector3 Hi, List<Level> Levels);
    sealed record Model(uint Name, uint Corners, uint Indices, Vector3 Half, int[] Stride, int Parts, List<Level> Levels, List<Piece> Cut);
    static readonly int[] s_Size = { 4, 2, 1, 1, 2, 2, 1, 1, 2, 2, 4, 4 };
    static float Value(byte[] v, long at, int format) => format switch { 0 => BitConverter.ToSingle(v, (int)at), 1 => (float)BitConverter.ToHalf(v, (int)at), 2 => v[at] / 255f, 3 => Math.Max((sbyte)v[at] / 127f, -1), 4 => BitConverter.ToUInt16(v, (int)at) / 65535f, 5 => Math.Max(BitConverter.ToInt16(v, (int)at) / 32767f, -1), _ => 0 };

    const int Each = 8; const float Square = 48;
    static unsafe uint[] Simpler(uint[] p, float[] pos, float[] also, int n, float off)
    {
        if (p.Length == 0) return p; var weights = new float[Each]; for (int k = 0; k < Each; k++) weights[k] = off * (k is 3 or 4 ? .1f : .3f);      // light, paint and pattern: they choose between equal ways, but don't forbid one
        var to = new uint[p.Length]; float real = 0; int c; fixed (uint* t = to, f = p) fixed (float* a = pos, l = also, w = weights) { c = thin_make(t, f, p.Length, a, n, l, Each, w, off, Prune | Free, &real); if (off > Rough) { var other = new uint[p.Length]; fixed (uint* o2 = other) { int c2 = thin_rough(o2, f, p.Length, a, n, off, &real); if (c2 > 0 && c2 < c) { to = other; c = c2; } } } } return to.AsSpan(0, c).ToArray();
    }
    // The points these parts use, each once, and the parts' corners among them
    static (byte[][] points, int count, byte[] index)? Pack(List<uint[]> parts, byte[] v, int[] st, long[] start)
    {
        var re = new Dictionary<uint, int>(); var used = new List<uint>(); foreach (var p in parts) foreach (uint i in p) if (re.TryAdd(i, used.Count)) used.Add(i); if (used.Count > 65535 || used.Count == 0) return null;
        var points = st.Select((s, k) => { var d = new byte[s * used.Count]; for (int i = 0; i < used.Count; i++) Buffer.BlockCopy(v, (int)(start[k] + (long)s * used[i]), d, i * s, s); return d; }).ToArray(); var index = new byte[parts.Sum(p => p.Length) * 2]; int q = 0; foreach (var p in parts) foreach (uint i in p) { BitConverter.TryWriteBytes(index.AsSpan(q), (ushort)re[i]); q += 2; } return (points, used.Count, index);
    }
    static Level Keep(float off, int[] corners, (byte[][] points, int count, byte[] index) p, Stream to) { var l = new Level(off, p.count, corners, to.Position); foreach (var d in p.points) to.Write(d); to.Write(p.index); return l; }
    // A triangle belongs to the square its middle is in (joined models are in the level's own measure). Cut first, then made simpler, so that a square fits its neighbours in any version
    static List<Piece>? Cut(List<uint[]> parts, float[] pos, float[] also, byte[] v, int[] st, long[] start, Stream to)
    {
        Vector3 At(uint i) => new(pos[i * 3], pos[i * 3 + 1], pos[i * 3 + 2]); var all = new List<(int part, int x, int z, uint[] ix)>(); bool wide = false;
        for (int part = 0; part < parts.Count; part++)
        {
            var p = parts[part]; var into = new SortedDictionary<(int, int), List<uint>>(); for (int i = 0; i < p.Length; i += 3) { var m = (At(p[i]) + At(p[i + 1]) + At(p[i + 2])) / 3; var key = ((int)MathF.Floor(m.X / Square), (int)MathF.Floor(m.Z / Square)); if (!into.TryGetValue(key, out var l)) into[key] = l = new(); l.Add(p[i]); l.Add(p[i + 1]); l.Add(p[i + 2]); }
            wide |= p.Length >= 3000 && into.Count > 1; foreach (var (k, l) in into) all.Add((part, k.Item1, k.Item2, l.ToArray()));
        }
        if (!wide) return null; var made = new (Vector3 lo, Vector3 hi, List<(float off, int corners, (byte[][], int, byte[]) data)> l)?[all.Count];
        Parallel.For(0, all.Count, k =>
        {
            var ix = all[k].ix; var re = new Dictionary<uint, uint>(); var used = new List<uint>(); var own = new uint[ix.Length]; for (int i = 0; i < ix.Length; i++) { if (!re.TryGetValue(ix[i], out uint to2)) { re[ix[i]] = to2 = (uint)used.Count; used.Add(ix[i]); } own[i] = to2; }
            var ps = new float[used.Count * 3]; var al = new float[used.Count * Each]; Vector3 lo = At(ix[0]), hi = lo; for (int i = 0; i < used.Count; i++) { Array.Copy(pos, used[i] * 3, ps, i * 3, 3); Array.Copy(also, used[i] * Each, al, i * Each, Each); lo = Vector3.Min(lo, At(used[i])); hi = Vector3.Max(hi, At(used[i])); }
            var full = Pack(new() { ix }, v, st, start); if (full == null) return; var l = new List<(float, int, (byte[][], int, byte[]))> { (0, ix.Length, full.Value) }; int last = ix.Length;
            if (ix.Length >= 300) foreach (float off in s_Off) { var s = Simpler(own, ps, al, used.Count, off); if (s.Length > last * .7f || s.Length == 0) continue; last = s.Length; for (int i = 0; i < s.Length; i++) s[i] = used[(int)s[i]]; l.Add((off, s.Length, Pack(new() { s }, v, st, start)!.Value)); }
            made[k] = (lo, hi, l);
        });
        if (made.Any(m => m == null)) return null; return all.Select((a, k) => new Piece(a.part, a.x, a.z, made[k]!.Value.lo, made[k]!.Value.hi, made[k]!.Value.l.Select(l => Keep(l.off, new[] { l.corners }, l.data, to)).ToList())).ToList();
    }

    static List<Level>? Make(AssetTypeValueField b, byte[] v, out int[] stride, out int count, out List<Piece> cut, Stream to)
    {
        count = 0; cut = new();
        stride = Array.Empty<int>(); var vd = b["m_VertexData"]; int n = (int)vd["m_VertexCount"].AsUInt; var ch = vd["m_Channels"]["Array"].Children.Select(c => (stream: c["stream"].AsInt, offset: c["offset"].AsInt, format: c["format"].AsInt, dim: c["dimension"].AsInt & 15)).ToArray();
        if (ch.Length < 14 || ch[0].dim < 3 || ch[0].format != 0 || ch[12].dim > 0 || ch[13].dim > 0 || b["m_BindPose"]["Array"].Children.Count > 0 || b["m_Shapes"]["vertices"]["Array"].Children.Count > 0) return null;      // skinned or with shapes: moves
        var st = new int[ch.Where(c => c.dim > 0).Max(c => c.stream) + 1]; foreach (var c in ch) if (c.dim > 0) { if (c.format >= s_Size.Length) return null; st[c.stream] = Math.Max(st[c.stream], c.offset + (c.dim * s_Size[c.format] + 3 & ~3)); } stride = st;
        var start = new long[st.Length]; for (int s = 1; s < st.Length; s++) start[s] = start[s - 1] + (long)st[s - 1] * n + 15 & ~15L; if (start[^1] + (long)st[^1] * n > v.Length) return null;
        float Get(int channel, int point, int k) { var c = ch[channel]; return k >= c.dim ? 0 : Value(v, start[c.stream] + (long)st[c.stream] * point + c.offset + k * s_Size[c.format], c.format); }
        var pos = new float[n * 3]; var also = new float[n * Each]; for (int i = 0; i < n; i++) { for (int k = 0; k < 3; k++) { pos[i * 3 + k] = Get(0, i, k); also[i * Each + k] = Get(1, i, k); also[i * Each + 5 + k] = Get(3, i, k); } for (int k = 0; k < 2; k++) also[i * Each + 3 + k] = Get(4, i, k); }      // normal, first picture place, colour
        if (pos.Any(x => !float.IsFinite(x))) return null; for (int i = 0; i < also.Length; i++) if (!float.IsFinite(also[i])) also[i] = 0;
        var ib = b["m_IndexBuffer"]["Array"].AsByteArray; bool wide = b["m_IndexFormat"].AsInt == 1; var parts = new List<uint[]>();
        foreach (var sm in b["m_SubMeshes"]["Array"].Children)
        {
            int c = (int)sm["indexCount"].AsUInt; long at = sm["firstByte"].AsLong; uint bv = sm["baseVertex"].AsUInt; if (sm["topology"].AsInt != 0 || c % 3 != 0 || at + (long)c * (wide ? 4 : 2) > ib.Length) return null; var ix = new uint[c];
            for (int i = 0; i < c; i++) { ix[i] = (wide ? BitConverter.ToUInt32(ib, (int)at + i * 4) : BitConverter.ToUInt16(ib, (int)at + i * 2)) + bv; if (ix[i] >= n) return null; } parts.Add(ix);
        }
        count = parts.Count; if (b["m_Name"].AsString.StartsWith("Combined Mesh") && Cut(parts, pos, also, v, st, start, to) is { } squares) { cut = squares; return new(); }
        var o = new List<Level>(); long last = parts.Sum(p => (long)p.Length);
        var made = new List<uint[]>[s_Off.Length]; Parallel.For(0, s_Off.Length, x => made[x] = parts.Select(p => Simpler(p, pos, also, n, s_Off[x])).ToList());
        for (int x = 0; x < s_Off.Length; x++) { long now = made[x].Sum(p => (long)p.Length); if (now > last * .7) continue; last = now; if (Pack(made[x], v, st, start) is { } d) o.Add(Keep(s_Off[x], made[x].Select(p => p.Length).ToArray(), d, to)); }
        return o.Count == 0 ? null : o;
    }
    public static void Run(string folder, string tpk, string to)
    {
        Astc.Ready(); var all = new List<Model>(); var had = new HashSet<(uint, uint, uint, Vector3)>(); int models = 0; long before = 0, after = 0; string store = to + ".points";
        using (var data = new FileStream(store, FileMode.Create, FileAccess.ReadWrite, FileShare.None, 1 << 16, FileOptions.DeleteOnClose))
        {
            Walls.Each(folder, tpk, b => b["m_SubMeshes"]["Array"].Children.Sum(s => (long)s["indexCount"].AsUInt) >= Least * 3L && b["m_SubMeshes"]["Array"].Children.Any(s => s["indexCount"].AsUInt >= 1500), (b, points) =>
            {
                uint ix = 0; foreach (var sm in b["m_SubMeshes"]["Array"].Children) ix += sm["indexCount"].AsUInt; var e = b["m_LocalAABB"]["m_Extent"]; var half = new Vector3(e["x"].AsFloat, e["y"].AsFloat, e["z"].AsFloat); uint name = Walls.Name(b["m_Name"].AsString), corners = b["m_VertexData"]["m_VertexCount"].AsUInt; if (!had.Add((name, corners, ix, half))) return; models++;
                var l = Make(b, points, out var stride, out int parts, out var cut, data); if (l == null) return; all.Add(new(name, corners, ix, half, stride, parts, l, cut)); before += ix / 3; after += l.Count > 0 ? l[^1].Corners.Sum() / 3 : cut.Sum(c => c.Levels[^1].Corners[0] / 3);
            });
            // 0x324e4854, models; per model: name, points, corners, half box, streams, bytes of a point in each, parts, levels; per level: how far off, points, corners of each part, place in the file, bytes of each stream, bytes of corners;
            // then squares (a model has either levels or squares), per square of a part: part, place in the net, box, levels, per level: how far off, points, corners, place. Then all points and corners
            using var w = new BinaryWriter(File.Create(to + ".part")); long head = 8 + all.Sum(m => 40L + 4 * m.Stride.Length + m.Levels.Sum(l => 16L + 4 * l.Corners.Length) + m.Cut.Sum(c => 40L + 20 * c.Levels.Count)); w.Write(0x324e4854); w.Write(all.Count);
            foreach (var m in all)
            {
                w.Write(m.Name); w.Write(m.Corners); w.Write(m.Indices); w.Write(m.Half.X); w.Write(m.Half.Y); w.Write(m.Half.Z); w.Write(m.Stride.Length); foreach (int s in m.Stride) w.Write(s); w.Write(m.Parts); w.Write(m.Levels.Count);
                foreach (var l in m.Levels) { w.Write(l.Off); w.Write(l.Count); w.Write(head + l.At); foreach (int c in l.Corners) w.Write(c); }
                w.Write(m.Cut.Count); foreach (var c in m.Cut) { w.Write(c.Part); w.Write(c.X); w.Write(c.Z); foreach (var x in new[] { c.Lo, c.Hi }) { w.Write(x.X); w.Write(x.Y); w.Write(x.Z); } w.Write(c.Levels.Count); foreach (var l in c.Levels) { w.Write(l.Off); w.Write(l.Count); w.Write(l.Corners[0]); w.Write(head + l.At); } }
            }
            w.Flush(); if (w.BaseStream.Position != head) throw new Exception($"head {w.BaseStream.Position}, not {head}"); data.Position = 0; data.CopyTo(w.BaseStream);
        }
        File.Move(to + ".part", to, true); Console.WriteLine($"thin: {all.Count} of {models} heavy models made simpler, {before / 1000}k triangles, {after / 1000}k in the simplest, {all.Count(m => m.Cut.Count > 0)} cut into {all.Sum(m => m.Cut.Count)} pieces, {new FileInfo(to).Length / 1024} KB; most memory {System.Diagnostics.Process.GetCurrentProcess().PeakWorkingSet64 >> 20} MB"); Console.WriteLine("finished");
    }
}
