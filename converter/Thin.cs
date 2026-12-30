// "ena-convert thin <play folder> <classdata.tpk> <out file>": simpler versions of the heaviest fixed models in the prepared packs, for showing them far away (Boot/Thin.cs reads the file).
// Outworld draws 440,000 triangles a frame, most of them market stalls 40 to 150 m off in the fog. Done during set-up and after an update of the app, like the walls. The work itself: meshoptimizer (tools/thin). GPL-3.0-or-later.
using System.Numerics; using System.Reflection; using System.Runtime.InteropServices; using System.Text; using AssetsTools.NET; using AssetsTools.NET.Extra;
static class Thin
{
    [DllImport("thin")] static extern unsafe int thin_make(uint* to, uint* from, int corners, float* points, int count, float* also, int each, float* weights, float error, uint options, float* off);
    [DllImport("thin")] static extern unsafe int thin_rough(uint* to, uint* from, int corners, float* points, int count, float error, float* off);
    static readonly string s_Own = OperatingSystem.IsWindows() ? Environment.GetEnvironmentVariable("THIN") : Path.Combine(AppContext.BaseDirectory, "libthin.so"); static IntPtr s_Lib;
    public static IntPtr Find(string name) => name != "thin" || s_Own == null ? IntPtr.Zero : s_Lib != IntPtr.Zero ? s_Lib : s_Lib = NativeLibrary.Load(s_Own);
    const int Least = 4000; static readonly float[] s_Off = { .04f, .1f, .25f, .5f }; const float Rough = .2f; const uint Prune = 8, Free = 32;      // triangles of a model worth it; metres it may be off; from here on the rough way, if it leaves less
    sealed record Level(float Off, byte[][] Points, int Count, int[] Corners, byte[] Index);
    sealed record Model(uint Name, uint Corners, uint Indices, Vector3 Half, int[] Stride, List<Level> Levels);
    static readonly int[] s_Size = { 4, 2, 1, 1, 2, 2, 1, 1, 2, 2, 4, 4 };
    static float Value(byte[] v, long at, int format) => format switch { 0 => BitConverter.ToSingle(v, (int)at), 1 => (float)BitConverter.ToHalf(v, (int)at), 2 => v[at] / 255f, 3 => Math.Max((sbyte)v[at] / 127f, -1), 4 => BitConverter.ToUInt16(v, (int)at) / 65535f, 5 => Math.Max(BitConverter.ToInt16(v, (int)at) / 32767f, -1), _ => 0 };

    static unsafe List<Level>? Make(AssetTypeValueField b, byte[] v, out int[] stride)
    {
        stride = Array.Empty<int>(); var vd = b["m_VertexData"]; int n = (int)vd["m_VertexCount"].AsUInt; var ch = vd["m_Channels"]["Array"].Children.Select(c => (stream: c["stream"].AsInt, offset: c["offset"].AsInt, format: c["format"].AsInt, dim: c["dimension"].AsInt & 15)).ToArray();
        if (ch.Length < 14 || ch[0].dim < 3 || ch[0].format != 0 || ch[12].dim > 0 || ch[13].dim > 0 || b["m_BindPose"]["Array"].Children.Count > 0 || b["m_Shapes"]["vertices"]["Array"].Children.Count > 0) return null;      // skinned or with shapes: moves
        var st = new int[ch.Where(c => c.dim > 0).Max(c => c.stream) + 1]; foreach (var c in ch) if (c.dim > 0) { if (c.format >= s_Size.Length) return null; st[c.stream] = Math.Max(st[c.stream], c.offset + (c.dim * s_Size[c.format] + 3 & ~3)); } stride = st;
        var start = new long[st.Length]; for (int s = 1; s < st.Length; s++) start[s] = start[s - 1] + (long)st[s - 1] * n + 15 & ~15L; if (start[^1] + (long)st[^1] * n > v.Length) return null;
        float Get(int channel, int point, int k) { var c = ch[channel]; return k >= c.dim ? 0 : Value(v, start[c.stream] + (long)st[c.stream] * point + c.offset + k * s_Size[c.format], c.format); }
        const int Each = 8; var pos = new float[n * 3]; var also = new float[n * Each]; for (int i = 0; i < n; i++) { for (int k = 0; k < 3; k++) { pos[i * 3 + k] = Get(0, i, k); also[i * Each + k] = Get(1, i, k); also[i * Each + 5 + k] = Get(3, i, k); } for (int k = 0; k < 2; k++) also[i * Each + 3 + k] = Get(4, i, k); }      // normal, first picture place, colour
        if (pos.Any(x => !float.IsFinite(x))) return null; for (int i = 0; i < also.Length; i++) if (!float.IsFinite(also[i])) also[i] = 0;
        var ib = b["m_IndexBuffer"]["Array"].AsByteArray; bool wide = b["m_IndexFormat"].AsInt == 1; var parts = new List<uint[]>();
        foreach (var sm in b["m_SubMeshes"]["Array"].Children)
        {
            int c = (int)sm["indexCount"].AsUInt; long at = sm["firstByte"].AsLong; uint bv = sm["baseVertex"].AsUInt; if (sm["topology"].AsInt != 0 || c % 3 != 0 || at + (long)c * (wide ? 4 : 2) > ib.Length) return null; var ix = new uint[c];
            for (int i = 0; i < c; i++) { ix[i] = (wide ? BitConverter.ToUInt32(ib, (int)at + i * 4) : BitConverter.ToUInt16(ib, (int)at + i * 2)) + bv; if (ix[i] >= n) return null; } parts.Add(ix);
        }
        var o = new List<Level>(); long last = parts.Sum(p => (long)p.Length);
        var made = new List<uint[]>[s_Off.Length]; Parallel.For(0, s_Off.Length, x =>
        {
            float off = s_Off[x]; var got = new List<uint[]>(); var weights = new float[Each]; for (int k = 0; k < Each; k++) weights[k] = off * (k is 3 or 4 ? .1f : .3f);      // light, paint and pattern: they choose between equal ways, but don't forbid one
            foreach (var p in parts) { var to = new uint[p.Length]; float real = 0; int c = 0; if (p.Length > 0) fixed (uint* t = to, f = p) fixed (float* a = pos, l = also, w = weights) { c = thin_make(t, f, p.Length, a, n, l, Each, w, off, Prune | Free, &real); if (off > Rough) { var other = new uint[p.Length]; fixed (uint* o2 = other) { int c2 = thin_rough(o2, f, p.Length, a, n, off, &real); if (c2 > 0 && c2 < c) { to = other; c = c2; } } } } got.Add(to.AsSpan(0, c).ToArray()); }
            made[x] = got;
        });
        for (int x = 0; x < s_Off.Length; x++)
        {
            float off = s_Off[x]; var got = made[x];
            long now = got.Sum(p => (long)p.Length); if (now > last * .7) continue; last = now;
            var re = new Dictionary<uint, int>(); var used = new List<uint>(); foreach (var p in got) foreach (uint i in p) if (re.TryAdd(i, used.Count)) used.Add(i); if (used.Count > 65535 || used.Count == 0) continue;
            var points = st.Select((s, k) => { var d = new byte[s * used.Count]; for (int i = 0; i < used.Count; i++) Buffer.BlockCopy(v, (int)(start[k] + (long)s * used[i]), d, i * s, s); return d; }).ToArray(); var index = new byte[now * 2]; int q = 0; foreach (var p in got) foreach (uint i in p) { BitConverter.TryWriteBytes(index.AsSpan(q), (ushort)re[i]); q += 2; }
            o.Add(new(off, points, used.Count, got.Select(p => p.Length).ToArray(), index));
        }
        return o.Count == 0 ? null : o;
    }
    public static void Run(string folder, string tpk, string to)
    {
        Astc.Ready(); var all = new List<Model>(); var had = new HashSet<(uint, uint, uint, Vector3)>(); int models = 0; long before = 0, after = 0;
        Walls.Each(folder, tpk, b => b["m_SubMeshes"]["Array"].Children.Sum(s => (long)s["indexCount"].AsUInt) >= Least * 3L && b["m_SubMeshes"]["Array"].Children.Any(s => s["indexCount"].AsUInt >= 1500), (b, data) =>
        {
            uint ix = 0; foreach (var sm in b["m_SubMeshes"]["Array"].Children) ix += sm["indexCount"].AsUInt; var e = b["m_LocalAABB"]["m_Extent"]; var half = new Vector3(e["x"].AsFloat, e["y"].AsFloat, e["z"].AsFloat); uint name = Walls.Name(b["m_Name"].AsString), corners = b["m_VertexData"]["m_VertexCount"].AsUInt; if (!had.Add((name, corners, ix, half))) return; models++;
            var l = Make(b, data, out var stride); if (l == null) return; all.Add(new(name, corners, ix, half, stride, l)); before += ix / 3; after += l[^1].Index.Length / 6;
        });
        // 0x314e4854, models; per model: name, points, corners, half box, streams, bytes of a point in each, parts, levels; per level: how far off, points, corners of each part, place in the file, bytes of each stream, bytes of corners. Then all points and corners
        using (var w = new BinaryWriter(File.Create(to + ".part")))
        {
            long head = 8 + all.Sum(m => 36L + 4 * m.Stride.Length + m.Levels.Sum(l => 16L + 4 * l.Corners.Length)), at = head; w.Write(0x314e4854); w.Write(all.Count);
            foreach (var m in all)
            {
                w.Write(m.Name); w.Write(m.Corners); w.Write(m.Indices); w.Write(m.Half.X); w.Write(m.Half.Y); w.Write(m.Half.Z); w.Write(m.Stride.Length); foreach (int s in m.Stride) w.Write(s); w.Write(m.Levels[0].Corners.Length); w.Write(m.Levels.Count);
                foreach (var l in m.Levels) { w.Write(l.Off); w.Write(l.Count); w.Write(at); foreach (int c in l.Corners) w.Write(c); at += l.Points.Sum(p => (long)p.Length) + l.Index.Length; }
            }
            if (w.BaseStream.Position != head) throw new Exception($"head {w.BaseStream.Position}, not {head}"); foreach (var m in all) foreach (var l in m.Levels) { foreach (var p in l.Points) w.Write(p); w.Write(l.Index); }
        }
        File.Move(to + ".part", to, true); Console.WriteLine($"thin: {all.Count} of {models} heavy models made simpler, {before / 1000}k triangles, {after / 1000}k in the simplest, {new FileInfo(to).Length / 1024} KB; most memory {System.Diagnostics.Process.GetCurrentProcess().PeakWorkingSet64 >> 20} MB"); Console.WriteLine("finished");
    }
}
