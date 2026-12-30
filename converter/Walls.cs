// "ena-convert walls <play folder> <classdata.tpk> <out file>": the big surfaces of every model in the prepared packs as bare triangles, for finding out what stands behind them (tools/hide/hide.cpp reads the file, Boot/Hide.cs uses it).
// A model can't be read back while the game runs, so this is done once, during set-up and after an update of the app. Small faces go: they hide nothing. Method from an earlier port by the author. GPL-3.0-or-later.
using System.Numerics; using System.Text; using AssetsTools.NET; using AssetsTools.NET.Extra;
static class Walls
{
    public record Part(Vector3[] V, ushort[] I); const int Most = 3000, Fine = 20000;      // triangles of one part
    public static uint Name(string s) { uint h = 2166136261; foreach (byte b in Encoding.UTF8.GetBytes(s)) h = (h ^ b) * 16777619; return h; }
    static readonly int[] s_Size = { 4, 2, 1, 1, 2, 2, 1, 1, 2, 2, 4, 4 };
    static List<Part>? Make(AssetTypeValueField b, byte[] v)
    {
        var vd = b["m_VertexData"]; int n = (int)vd["m_VertexCount"].AsUInt; var ch = vd["m_Channels"]["Array"].Children.Select(c => (stream: c["stream"].AsInt, offset: c["offset"].AsInt, format: c["format"].AsInt, dim: c["dimension"].AsInt & 15)).ToArray();
        if (n == 0 || ch.Length == 0 || ch[0].dim < 3 || ch[0].format != 0) return null; int streams = ch.Where(c => c.dim > 0).Max(c => c.stream) + 1; var stride = new int[streams]; foreach (var c in ch) if (c.dim > 0) { if (c.format >= s_Size.Length) return null; stride[c.stream] = Math.Max(stride[c.stream], c.offset + (c.dim * s_Size[c.format] + 3 & ~3)); }
        long start = 0; for (int s = 0; s < ch[0].stream; s++) start = start + (long)stride[s] * n + 15 & ~15L; int step = stride[ch[0].stream]; if (start + (long)step * n > v.Length) return null;
        Vector3 P(uint i) { int at = (int)(start + (long)i * step + ch[0].offset); return new(BitConverter.ToSingle(v, at), BitConverter.ToSingle(v, at + 4), BitConverter.ToSingle(v, at + 8)); }
        var ib = b["m_IndexBuffer"]["Array"].AsByteArray; bool wide = b["m_IndexFormat"].AsInt == 1; var o = new List<Part>(); var none = new Part(Array.Empty<Vector3>(), Array.Empty<ushort>());
        foreach (var sm in b["m_SubMeshes"]["Array"].Children)
        {
            o.Add(none); if (sm["topology"].AsInt != 0) continue; long at = sm["firstByte"].AsLong; uint bv = sm["baseVertex"].AsUInt; int c = (int)sm["indexCount"].AsUInt / 3 * 3; if (c == 0 || at + (long)c * (wide ? 4 : 2) > ib.Length) continue;
            uint At(int i) => (wide ? BitConverter.ToUInt32(ib, (int)at + i * 4) : BitConverter.ToUInt16(ib, (int)at + i * 2)) + bv;
            var lo = new Vector3(float.MaxValue); var hi = -lo; bool bad = false; for (int i = 0; i < c && !bad; i++) { uint q = At(i); if (q >= n) { bad = true; break; } var p = P(q); bad = !float.IsFinite(p.X + p.Y + p.Z); lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); } float size = (hi - lo).Length(); if (bad || !(size > 0)) continue;
            var big = new List<(float area, int i)>(); for (int i = 0; i < c; i += 3) { var a = P(At(i)); float area = Vector3.Cross(P(At(i + 1)) - a, P(At(i + 2)) - a).Length() * .5f; big.Add((area, i)); } float whole = big.Sum(x => x.area), least = 1e-4f * size * size; var all = big; big = big.Where(x => x.area >= least).ToList(); bool fine = big.Sum(x => x.area) < .5f * whole && size > 20; if (fine) big = all.Where(x => x.area > 0).ToList();      // a long tunnel is made of small faces only
             if (big.Count == 0) continue; if (big.Count > (fine ? Fine : Most)) big = big.OrderByDescending(x => x.area).Take(fine ? Fine : Most).ToList();
            var re = new Dictionary<Vector3, ushort>(); var nv = new List<Vector3>(); var ni = new List<ushort>(); foreach (var (_, i) in big) for (int k = 0; k < 3; k++) { var p = P(At(i + k)); if (!re.TryGetValue(p, out var id)) { re[p] = id = (ushort)nv.Count; nv.Add(p); } ni.Add(id); }
            o[^1] = new(nv.ToArray(), ni.ToArray());
        }
        return o;
    }
    // every model of the finished packs that is wanted, with its points
    public static int Each(string folder, string tpk, Func<AssetTypeValueField, bool> want, Action<AssetTypeValueField, byte[]> take) => Each(folder, tpk, want, take, out _, out _);
    static int Each(string folder, string tpk, Func<AssetTypeValueField, bool> want, Action<AssetTypeValueField, byte[]> take, out int models, out int packed)
    {
        int packs = 0; models = packed = 0;
        foreach (var f in Directory.GetFiles(folder).Order(StringComparer.Ordinal))
        {
            using (var h = File.OpenRead(f)) { var m = new byte[7]; if (h.Read(m) != 7 || Encoding.ASCII.GetString(m) != "UnityFS") continue; }
            if (Path.GetFileName(f) == "shaders") continue; var am = new AssetsManager { UseTemplateFieldCache = true }; am.LoadClassPackage(tpk); var bf = am.LoadBundleFile(File.OpenRead(f), f, false); var dirs = bf.file.BlockAndDirInfo.DirectoryInfos; packs++;
            for (int i = 0; i < dirs.Count; i++)
            {
                if ((dirs[i].Flags & 4) == 0) continue; var af = am.LoadAssetsFileFromBundle(bf, i, false); if (am.ClassDatabase == null) am.LoadClassDatabaseFromPackage(af.file.Metadata.UnityVersion);
                foreach (var a in af.file.AssetInfos.Where(a => a.TypeId == 43))
                {
                    var b = am.GetBaseField(af, a); models++; if (b["m_MeshCompression"].AsInt != 0 && b["m_VertexData"]["m_VertexCount"].AsUInt == 0) { packed++; continue; } if (!want(b)) continue; var data = b["m_VertexData"]["m_DataSize"].AsByteArray; var sd = b["m_StreamData"]; long size = sd["size"].AsUInt;
                    if (size > 0) { var part = Path.GetFileName(sd["path"].AsString); var d = dirs.FirstOrDefault(x => x.Name.EndsWith(part)); if (d == null) continue; data = new byte[size]; var r = bf.file.DataReader; r.Position = d.Offset + sd["offset"].AsLong; r.BaseStream.ReadExactly(data); }
                    take(b, data);
                }
            }
            am.UnloadAll(true);
        }
        return packs;
    }
    public static void Run(string folder, string tpk, string to)
    {
        var all = new List<(uint name, uint corners, uint indices, Vector3 half, List<Part> parts)>(); var had = new HashSet<(uint, uint, uint, Vector3)>(); int packs = Each(folder, tpk, b => true, (b, data) =>
        {
            var parts = Make(b, data); if (parts == null || parts.All(p => p.I.Length == 0)) return; var e = b["m_LocalAABB"]["m_Extent"]; var half = new Vector3(e["x"].AsFloat, e["y"].AsFloat, e["z"].AsFloat); uint ix = 0; foreach (var sm in b["m_SubMeshes"]["Array"].Children) ix += sm["indexCount"].AsUInt;
            uint name = Name(b["m_Name"].AsString), corners = b["m_VertexData"]["m_VertexCount"].AsUInt; if (had.Add((name, corners, ix, half))) all.Add((name, corners, ix, half, parts));
        }, out int models, out int packed);
        // 0x31444c53, kinds, points, corners; per kind: name, corners, indices, half box, parts; per part: points, corners, place of its points, place of its corners; then all points and all corners
        using (var w = new BinaryWriter(File.Create(to + ".part")))
        {
            w.Write(0x31444c53); w.Write(all.Count); w.Write(all.Sum(x => x.parts.Sum(p => p.V.Length))); w.Write(all.Sum(x => x.parts.Sum(p => p.I.Length))); int v = 0, c = 0;
            foreach (var x in all) { w.Write(x.name); w.Write(x.corners); w.Write(x.indices); w.Write(x.half.X); w.Write(x.half.Y); w.Write(x.half.Z); w.Write(x.parts.Count); foreach (var p in x.parts) { w.Write(p.V.Length); w.Write(p.I.Length); w.Write(v); w.Write(c); v += p.V.Length; c += p.I.Length; } }
            foreach (var x in all) foreach (var p in x.parts) foreach (var q in p.V) { w.Write(q.X); w.Write(q.Y); w.Write(q.Z); } foreach (var x in all) foreach (var p in x.parts) foreach (var q in p.I) w.Write(q);
        }
        File.Move(to + ".part", to, true); Console.WriteLine($"walls: {all.Count} of {models} models in {packs} packs, {packed} squeezed ones left out, {new FileInfo(to).Length / 1024} KB; most memory {System.Diagnostics.Process.GetCurrentProcess().PeakWorkingSet64 >> 20} MB"); Console.WriteLine("finished");
    }
}
