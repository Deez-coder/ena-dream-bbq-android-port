using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace EnaPort
{
    // Heavy fixed models are shown in a simpler version while they are so far away that it is off by less than a point of the 3D picture. Made during set-up (converter/Thin.cs).
    // Outworld's market is made of tiles 41 x 54 m wide with 27,000 triangles each, always drawn whole: 440,000 a frame, most of them outlines in the fog. Only the shape is exchanged; the object, its materials, its box and its colliders stay.
    // Things that Unity joined into one model (static batching) may not get another one: they fall out of the joint for good and draw all of it. They stay as they are, are kept out of the picture (rendering layers 0; their shadow stays) and a stand-in with their part of the simpler model is drawn.
    // Joined ones that cover a whole street come cut into squares of 48 m. What lies in the same square and looks alike becomes one object with its own box: the camera leaves out those behind the player, Hide.cs those behind houses, and each is as simple as its own distance allows. GPL-3.0-or-later.
    public static class Thin
    {
        class Level { public float Off; public int Count; public long At; public int[] Corners; public Mesh Made; }
        class Step { public float Off; public int Count, Corners; public long At; }
        class Piece { public int Part, X, Z; public Bounds Box; public Step[] Steps; }
        class Part { public Model M; public Piece P; public Material Look; }
        class Square { public Part[] Parts; public float[] Offs; public MeshRenderer R; public MeshFilter F; public int Now; public Bounds Box; public Group G; public int Bytes; }
        class Group { public Thing[] Things; public Square[] Squares; public int Built, Seen; public bool Used; public Transform Middle; }
        class Model { public Piece[] Cut; public uint Name; public int Points, Corners, Parts; public Vector3 Half; public int[] Stride; public Level[] Levels; }
        class Thing { public MeshRenderer R; public MeshFilter F; public Mesh Own; public Model M; public int Now = -1; public float Scale; public bool Joined; public int First, Parts; public uint Layers; public Mesh[] Made; public MeshRenderer Stand; public MeshFilter StandF; }
        public static bool On = true; public static float Most = 2; const float Slack = .8f, Jump = 3; const int Least = 1000;      // points it may be off; to a simpler one only with some room; metres; triangles a thing must have itself: joined models hold hundreds of small ones, not worth an object each
        static readonly List<Model> s_Models = new List<Model>(); static readonly List<Thing> s_All = new List<Thing>(); static readonly List<Group> s_Groups = new List<Group>(); static readonly List<Square> s_Squares = new List<Square>(); static readonly Queue<Group> s_New = new Queue<Group>(); static int s_NextSquare; static readonly HashSet<Renderer> s_Had = new HashSet<Renderer>(); static FileStream s_File; static Action<string> s_Log; static Vector3 s_Eye; static float s_View; static int s_Next; static readonly Queue<float> s_Look = new Queue<float>(); static long s_Bytes; static bool s_Off; static readonly Dictionary<Renderer, Renderer> s_Stands = new Dictionary<Renderer, Renderer>(); static readonly List<Mesh> s_Parts = new List<Mesh>();

        public static void Start(string file, Action<string> log)
        {
            s_Log = log; if (!File.Exists(file)) { log("thin: no file of simpler models"); return; }
            try
            {
                s_File = File.OpenRead(file); s_Path = file; var r = new BinaryReader(s_File); if (r.ReadUInt32() != 0x324e4854) throw new Exception("not such a file"); int n = r.ReadInt32();
                for (int i = 0; i < n; i++)
                {
                    var m = new Model { Name = r.ReadUInt32(), Points = r.ReadInt32(), Corners = r.ReadInt32(), Half = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()) }; m.Stride = new int[r.ReadInt32()]; for (int k = 0; k < m.Stride.Length; k++) m.Stride[k] = r.ReadInt32(); m.Parts = r.ReadInt32(); m.Levels = new Level[r.ReadInt32()];
                    for (int k = 0; k < m.Levels.Length; k++) { var l = m.Levels[k] = new Level { Off = r.ReadSingle(), Count = r.ReadInt32(), At = r.ReadInt64(), Corners = new int[m.Parts] }; for (int q = 0; q < m.Parts; q++) l.Corners[q] = r.ReadInt32(); }
                    m.Cut = new Piece[r.ReadInt32()]; for (int k = 0; k < m.Cut.Length; k++) { var c = m.Cut[k] = new Piece { Part = r.ReadInt32(), X = r.ReadInt32(), Z = r.ReadInt32() }; Vector3 lo = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()), hi = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); c.Box.SetMinMax(lo, hi); c.Steps = new Step[r.ReadInt32()]; for (int q = 0; q < c.Steps.Length; q++) c.Steps[q] = new Step { Off = r.ReadSingle(), Count = r.ReadInt32(), Corners = r.ReadInt32(), At = r.ReadInt64() }; } s_Models.Add(m);
                }
            }
            catch (Exception e) { log("FAIL simpler models: " + e.Message); s_Models.Clear(); s_File?.Dispose(); s_File = null; return; }
            log($"thin: {s_Models.Count} models have simpler versions"); UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => New(m == UnityEngine.SceneManagement.LoadSceneMode.Single);
        }
        static void New(bool all)
        {
            if (all) { s_All.Clear(); s_Groups.Clear(); s_Squares.Clear(); s_New.Clear(); s_NextSquare = 0; s_Had.Clear(); foreach (var m in s_Models) foreach (var l in m.Levels) if (l.Made != null) { UnityEngine.Object.Destroy(l.Made); l.Made = null; } foreach (var x in s_Parts) UnityEngine.Object.Destroy(x); s_Parts.Clear(); s_Stands.Clear(); s_Bytes = 0; } s_Look.Clear(); float t = Time.realtimeSinceStartup; foreach (var x in new[] { 1.5f, 5, 14 }) s_Look.Enqueue(t + x);      // after Hide.cs, which knows the walls by their own shape
        }
        static readonly Dictionary<(int, int), Model> s_Of = new Dictionary<(int, int), Model>();
        static Model Find(Mesh m)
        {
            Model o = null; foreach (var x in s_Models) if (x.Points == m.vertexCount && x.Parts == m.subMeshCount && (x.Half - m.bounds.extents).sqrMagnitude < 1e-4f * (1 + x.Half.sqrMagnitude) && x.Name == Hide.Name(m.name)) { o = x; break; }
            if (o == null || m.vertexBufferCount != o.Stride.Length || m.blendShapeCount > 0) return null; long c = 0; for (int i = 0; i < m.subMeshCount; i++) c += m.GetIndexCount(i); if (c != o.Corners) return null; for (int i = 0; i < o.Stride.Length; i++) if (m.GetVertexBufferStride(i) != o.Stride[i]) return null; return o;
        }
        static void Gather()
        {
            int n = 0; var join = new List<(string, Thing)>(); var cam = Camera.main; if (cam == null) return; var of = new Dictionary<Mesh, Model>(); int not = FarSky.Layers;
            foreach (var r in UnityEngine.Object.FindObjectsOfType<MeshRenderer>(true))
            {
                if (!s_Had.Add(r) || (1 << r.gameObject.layer & cam.cullingMask) == 0 || (1 << r.gameObject.layer & not) != 0 || !r.TryGetComponent<MeshFilter>(out var f) || f.sharedMesh == null) continue; var m = f.sharedMesh; if (!of.TryGetValue(m, out var o)) of[m] = o = Find(m); if (o == null || !r.sharedMaterials.All(Hide.Plain)) continue;
                bool joined = r.isPartOfStaticBatch; var z = joined ? Vector3.one : r.transform.lossyScale; int first = joined ? r.subMeshStartIndex : 0, parts = Mathf.Min(r.sharedMaterials.Length, o.Parts - first); if (joined && (parts < 1 || r.staticBatchRoot() != null)) continue; long own = 0; for (int i = 0; i < parts; i++) own += m.GetIndexCount(first + i); if (own < Least * 3) continue;
                if (o.Cut.Length > 0) { var t = new Thing { R = r, F = f, Own = m, M = o, Joined = true, First = first, Parts = parts, Layers = r.renderingLayerMask }; if (!joined) continue; if (!There(t)) { s_Had.Remove(r); continue; } join.Add((Kind(r, m), t)); n++; continue; }
                s_All.Add(new Thing { R = r, F = f, Own = m, M = o, Scale = Mathf.Max(Mathf.Abs(z.x), Mathf.Abs(z.y), Mathf.Abs(z.z)), Joined = joined, First = first, Parts = parts, Layers = r.renderingLayerMask, Made = joined ? new Mesh[o.Levels.Length] : null }); n++;
            }
            Join(join); if (n > 0) s_Log?.Invoke($"thin: {n} things in this level can be shown simpler");
        }
        static Mesh Make(Model m, Level l, Mesh own)
        {
            if (l.Made != null) return l.Made; var o = new Mesh { name = own.name, hideFlags = HideFlags.DontSave }; const MeshUpdateFlags quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds; o.SetVertexBufferParams(l.Count, own.GetVertexAttributes()); s_File.Position = l.At;
            for (int s = 0; s < m.Stride.Length; s++) { var d = Read(l.Count * m.Stride[s]); o.SetVertexBufferData(d, 0, 0, d.Length, s, quiet); s_Bytes += d.Length; } int c = l.Corners.Sum(); var ix = new ushort[c]; var b = Read(c * 2); Buffer.BlockCopy(b, 0, ix, 0, b.Length); s_Bytes += b.Length; o.SetIndexBufferParams(c, IndexFormat.UInt16); o.SetIndexBufferData(ix, 0, 0, c, quiet);
            o.subMeshCount = m.Parts; int at = 0; for (int i = 0; i < m.Parts; i++) { o.SetSubMesh(i, new SubMeshDescriptor(at, l.Corners[i]) { bounds = own.GetSubMesh(i).bounds, firstVertex = 0, vertexCount = l.Count }, quiet); at += l.Corners[i]; } o.bounds = own.bounds; o.UploadMeshData(true); return l.Made = o;
        }
        static byte[] Read(int n) { var d = new byte[n]; for (int at = 0; at < n;) { int k = s_File.Read(d, at, n - at); if (k <= 0) throw new EndOfStreamException(); at += k; } return d; }
        const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;
        // Only this thing's parts of a joined model. Points are stored in the order the parts use them, so they lie next to each other in the file.
        static void MakePart(Thing t, int level)
        {
            var m = t.M; var l = m.Levels[level]; long points = 0; foreach (int s in m.Stride) points += (long)s * l.Count; int skip = 0, c = 0; for (int i = 0; i < t.First; i++) skip += l.Corners[i]; for (int i = 0; i < t.Parts; i++) c += l.Corners[t.First + i];
            var o = new Mesh { name = t.R.name, hideFlags = HideFlags.DontSave }; t.Made[level] = o; s_Parts.Add(o); if (c == 0) return;
            s_File.Position = l.At + points + skip * 2L; var b = Read(c * 2); var ix = new ushort[c]; Buffer.BlockCopy(b, 0, ix, 0, b.Length); int lo = 65535, hi = 0; foreach (ushort x in ix) { if (x < lo) lo = x; if (x > hi) hi = x; } for (int i = 0; i < c; i++) ix[i] -= (ushort)lo; int n = hi - lo + 1; s_Bytes += b.Length;
            o.SetVertexBufferParams(n, t.Own.GetVertexAttributes()); long at = l.At; for (int s = 0; s < m.Stride.Length; s++) { s_File.Position = at + (long)lo * m.Stride[s]; var d = Read(n * m.Stride[s]); o.SetVertexBufferData(d, 0, 0, d.Length, s, Quiet); s_Bytes += d.Length; at += (long)l.Count * m.Stride[s]; }
            o.SetIndexBufferParams(c, IndexFormat.UInt16); o.SetIndexBufferData(ix, 0, 0, c, Quiet); o.subMeshCount = t.Parts; int k = 0; for (int i = 0; i < t.Parts; i++) { int q = l.Corners[t.First + i]; o.SetSubMesh(i, new SubMeshDescriptor(k, q) { bounds = t.R.bounds, firstVertex = 0, vertexCount = n }, Quiet); k += q; } o.bounds = t.R.bounds; o.UploadMeshData(true);
        }
        // Things that may share an object: same layout of points, layer and light. The four models of a market tile use the same three materials, so a square of all of them is three draws and not eleven
        static string Kind(MeshRenderer r, Mesh m)
        {
            var probes = LightmapSettings.lightProbes; bool alone = r.HasPropertyBlock() || r.lightProbeUsage != LightProbeUsage.Off && probes != null && probes.count > 0 || r.lightmapIndex >= 0 && r.lightmapIndex < 0xfffe;
            return $"{(alone ? r.GetInstanceID() : 0)} {r.gameObject.layer} {r.renderingLayerMask} {r.receiveShadows} {r.reflectionProbeUsage} {r.sortingLayerID} {r.sortingOrder} {string.Join(",", m.GetVertexAttributes().Select(a => a.ToString()))}";
        }
        static void Join(List<(string kind, Thing t)> all)
        {
            foreach (var g in all.GroupBy(x => x.kind))
            {
                var o = new Group { Things = g.Select(x => x.t).ToArray() }; var parts = new List<Part>(); foreach (var t in o.Things) { var own = t.R.sharedMaterials; foreach (var c in t.M.Cut) if (c.Part >= t.First && c.Part < t.First + t.Parts) parts.Add(new Part { M = t.M, P = c, Look = own[c.Part - t.First] }); }
                o.Squares = parts.GroupBy(c => (c.P.X, c.P.Z)).Select(q =>
                {
                    var p = q.GroupBy(c => c.Look).SelectMany(c => c).ToArray(); var box = p[0].P.Box; foreach (var c in p) box.Encapsulate(c.P.Box); return new Square { Parts = p, Box = box, Offs = p.SelectMany(c => c.P.Steps).Select(x => x.Off).Distinct().OrderBy(x => x).ToArray(), Now = -1 };
                }).ToArray(); s_Groups.Add(o); s_New.Enqueue(o);
            }
        }
        // A square is read and put together on another thread, one at a time; only handing it to the graphics card is done here
        class Load { public Group G; public Square Q; public int Level, Points, Corners, Bytes; public byte[][] Data; public ushort[] Small; public int[] Large; public List<SubMeshDescriptor> Subs = new List<SubMeshDescriptor>(); public System.Threading.Tasks.Task Work; }
        static Load s_Load; static string s_Path; static int s_LoadKB, s_Loads; static float s_LoadMs, s_LoadSum;      // the largest, for the log
        static void Begin(Group g, Square q, int level)
        {
            var o = s_Load = new Load { G = g, Q = q, Level = level }; var stride = g.Things[0].M.Stride; string path = s_Path; o.Work = System.Threading.Tasks.Task.Run(() => Gather(o, stride, path));
        }
        static void Gather(Load o, int[] stride, string path)
        {
            var q = o.Q; var use = q.Parts.Select(c => c.P.Steps.Last(x => x.Off <= q.Offs[o.Level])).ToArray(); int n = o.Points = use.Sum(c => c.Count), corners = o.Corners = use.Sum(c => c.Corners); bool wide = n > 65535; if (wide) o.Large = new int[corners]; else o.Small = new ushort[corners]; o.Data = stride.Select(s => new byte[n * s]).ToArray();
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16)) for (int i = 0, k = 0, from = 0; i < use.Length; i++)
            {
                file.Position = use[i].At; for (int s = 0; s < stride.Length; s++) Read(file, o.Data[s], from * stride[s], use[i].Count * stride[s]); var d = new byte[use[i].Corners * 2]; Read(file, d, 0, d.Length); int begin = k; for (int x = 0; x < d.Length; x += 2, k++) { int c = (d[x] | d[x + 1] << 8) + from; if (wide) o.Large[k] = c; else o.Small[k] = (ushort)c; }
                var box = q.Parts[i].P.Box; if (i > 0 && ReferenceEquals(q.Parts[i].Look, q.Parts[i - 1].Look)) { var l = o.Subs[o.Subs.Count - 1]; box.Encapsulate(l.bounds); l.bounds = box; l.indexCount += use[i].Corners; l.vertexCount += use[i].Count; o.Subs[o.Subs.Count - 1] = l; } else o.Subs.Add(new SubMeshDescriptor(begin, use[i].Corners) { bounds = box, firstVertex = from, vertexCount = use[i].Count }); from += use[i].Count;
            }
            o.Bytes = o.Data.Sum(d => d.Length) + corners * (wide ? 4 : 2);
        }
        static void Read(Stream file, byte[] to, int at, int n) { for (int end = at + n; at < end;) { int k = file.Read(to, at, end - at); if (k <= 0) throw new EndOfStreamException(); at += k; } }
        static Mesh MakeSquare(Load l)
        {
            var g = l.G; var o = new Mesh { name = g.Things[0].R.name + " square", hideFlags = HideFlags.DontSave }; s_Parts.Add(o); o.SetVertexBufferParams(l.Points, g.Things[0].Own.GetVertexAttributes()); for (int s = 0; s < l.Data.Length; s++) o.SetVertexBufferData(l.Data[s], 0, 0, l.Data[s].Length, s, Quiet);
            o.SetIndexBufferParams(l.Corners, l.Large != null ? IndexFormat.UInt32 : IndexFormat.UInt16); if (l.Large != null) o.SetIndexBufferData(l.Large, 0, 0, l.Corners, Quiet); else o.SetIndexBufferData(l.Small, 0, 0, l.Corners, Quiet); o.subMeshCount = l.Subs.Count; for (int i = 0; i < l.Subs.Count; i++) o.SetSubMesh(i, l.Subs[i], Quiet); o.bounds = l.Q.Box; o.UploadMeshData(true);
            s_Bytes += l.Bytes - l.Q.Bytes; l.Q.Bytes = l.Bytes; return o;
        }
        // Whether this frame has done something
        static bool Finish()
        {
            var l = s_Load; if (l == null || !l.Work.IsCompleted) return false; s_Load = null; if (!s_Groups.Contains(l.G)) return false; var watch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                if (l.Work.IsFaulted) throw l.Work.Exception.GetBaseException(); var q = l.Q; var g = l.G; if (!There(g.Things[0])) throw new Exception("one of them is gone");
                if (q.R == null) Dress(g, q); var old = q.F.sharedMesh; q.F.sharedMesh = MakeSquare(l); q.Now = l.Level; if (old != null) { s_Parts.Remove(old); UnityEngine.Object.Destroy(old); }
                else if (++g.Built == g.Squares.Length) { s_New.Dequeue(); Use(g, true); s_Squares.AddRange(g.Squares); }
            }
            catch (Exception e) { s_Log?.Invoke("FAIL squares: " + e.Message); Drop(l.G); }
            float ms = (float)watch.Elapsed.TotalMilliseconds; s_Loads++; s_LoadSum += ms; s_LoadMs = Mathf.Max(s_LoadMs, ms); s_LoadKB = Mathf.Max(s_LoadKB, l.Bytes >> 10); return true;
        }
        static int Choose(Square q, Vector3 eye, float view)
        {
            float room = Most * Mathf.Max(0, Mathf.Sqrt(q.Box.SqrDistance(eye)) - Jump) / view; int l = q.Offs.Length - 1; while (l > 0 && q.Offs[l] > room * (l > q.Now && q.Now >= 0 ? Slack : 1)) l--; return l;
        }
        static void Use(Group g, bool squares) { g.Used = squares; foreach (var t in g.Things) if (t.R != null) t.R.renderingLayerMask = squares ? 0 : t.Layers; foreach (var q in g.Squares) if (q.R != null) q.R.enabled = squares; }
        static bool There(Thing t) => t.R != null && t.R.enabled && t.R.gameObject.activeInHierarchy;
        static void Drop(Group g) { Use(g, false); s_Groups.Remove(g); s_Squares.RemoveAll(q => q.G == g); foreach (var q in g.Squares) if (q.R != null) { s_Parts.Remove(q.F.sharedMesh); UnityEngine.Object.Destroy(q.F.sharedMesh); s_Bytes -= q.Bytes; q.Bytes = 0; q.R.gameObject.SetActive(false); } }      // the object itself stays: Hide.cs knows it
        static void Dress(Group g, Square q)
        {
            var o = new GameObject(g.Things[0].R.name + " square") { layer = g.Things[0].R.gameObject.layer, hideFlags = HideFlags.DontSave }; UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(o, g.Things[0].R.gameObject.scene); q.F = o.AddComponent<MeshFilter>(); q.G = g; q.R = Dress(g.Things[0], o, q.Parts.Select(c => c.Look).Distinct().ToArray()); q.R.enabled = false;
            if (g.Things.Length == 1) { if (g.Middle == null) { g.Middle = new GameObject("middle") { hideFlags = HideFlags.DontSave }.transform; UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(g.Middle.gameObject, o.scene); g.Middle.position = g.Things[0].R.bounds.center; } q.R.probeAnchor = g.Things[0].R.probeAnchor != null ? g.Things[0].R.probeAnchor : g.Middle; }      // light from probes is looked up at the middle of the whole thing, as before
            Hide.Add(q.R, q.Box);
        }
        // New ones, one after the other. The whole things stay in sight until all squares are there
        static void Build(Vector3 eye, float view)
        {
            while (s_Load == null && s_New.Count > 0) { var g = s_New.Peek(); if (!s_Groups.Contains(g)) { s_New.Dequeue(); continue; } if (g.Built == 0 && !g.Things.All(There)) { s_New.Dequeue(); Drop(g); continue; } var q = g.Squares[g.Built]; Begin(g, q, Choose(q, eye, view)); }
        }
        static bool Hidden(Renderer r) => r.forceRenderingOff || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly;
        static GameObject Child(MeshRenderer r, string name)
        {
            var g = new GameObject(name) { layer = r.gameObject.layer, hideFlags = HideFlags.DontSave }; g.transform.SetParent(r.transform, true); var w = g.transform.localToWorldMatrix; for (int i = 0; i < 16; i++) if (Mathf.Abs(w[i] - Matrix4x4.identity[i]) > 1e-3f) { UnityEngine.Object.Destroy(g); return null; }      // the points of joined things are in the world's measure
            g.AddComponent<MeshFilter>(); return g;
        }
        static bool MakeStand(Thing t) { var g = Child(t.R, t.R.name); if (g == null) return false; t.StandF = g.GetComponent<MeshFilter>(); t.Stand = Dress(t, g, t.R.sharedMaterials); return true; }
        static MeshRenderer Dress(Thing t, GameObject g, Material[] m)
        {
            var r = t.R; var o = g.AddComponent<MeshRenderer>(); o.sharedMaterials = m; o.shadowCastingMode = ShadowCastingMode.Off; o.receiveShadows = r.receiveShadows; o.lightProbeUsage = r.lightProbeUsage; o.reflectionProbeUsage = r.reflectionProbeUsage; o.lightmapIndex = r.lightmapIndex; o.lightmapScaleOffset = r.lightmapScaleOffset; o.renderingLayerMask = t.Layers; o.sortingLayerID = r.sortingLayerID; o.sortingOrder = r.sortingOrder;
            if (r.HasPropertyBlock()) { var p = new MaterialPropertyBlock(); r.GetPropertyBlock(p); o.SetPropertyBlock(p); } s_Had.Add(o); return o;
        }
        static bool Put(Thing t, int level)
        {
            if (!t.Joined) { if (level >= 0 && t.M.Levels[level].Made == null) Make(t.M, t.M.Levels[level], t.Own); t.F.sharedMesh = level < 0 ? t.Own : t.M.Levels[level].Made; t.Now = level; return true; }
            if (level < 0) { t.R.renderingLayerMask = t.Layers; if (t.Stand != null) t.Stand.enabled = false; s_Stands.Remove(t.R); t.Now = -1; return true; }
            if (t.Made[level] == null) MakePart(t, level); if (t.Stand == null && !MakeStand(t)) return false; t.StandF.sharedMesh = t.Made[level]; t.Stand.enabled = true; t.Stand.forceRenderingOff = Hidden(t.R); t.R.renderingLayerMask = 0; s_Stands[t.R] = t.Stand; t.Now = level; return true;
        }
        // Hide.cs hid or showed this one
        public static void Also(Renderer r, bool hidden) { if (s_Stands.Count > 0 && s_Stands.TryGetValue(r, out var s) && s != null) s.forceRenderingOff = hidden; }
        public static void Tick()
        {
            if (s_File == null) return; if (s_Look.Count > 0 && Time.realtimeSinceStartup > s_Look.Peek()) { s_Look.Dequeue(); Gather(); } if (s_All.Count == 0 && s_Groups.Count == 0) return;
            if (!On || Screens.Back == "all") { if (!s_Off) { s_Off = true; foreach (var t in s_All) if (t.F != null && t.Now >= 0) Put(t, -1); foreach (var g in s_Groups) if (g.Used) Use(g, false); } return; } var cam = Camera.main; if (cam == null) return;
            float scale = GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset rp ? rp.renderScale : 1, view = cam.pixelHeight * scale / (2 * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad)); var eye = cam.transform.position;
            bool all = s_Off || view != s_View || (eye - s_Eye).sqrMagnitude > Jump * Jump; if (s_Off) foreach (var g in s_Groups) if (g.Built == g.Squares.Length) Use(g, true); s_Off = false; if (all) { s_View = view; s_Eye = eye; } int made = 0;      // all of them after a step of 3 m or a zoom, a few in each other frame
            if (Finish()) made++; Build(eye, view); foreach (var g in s_Groups) if (g.Used && !There(g.Things[g.Seen++ % g.Things.Length])) { s_Log?.Invoke($"thin: {g.Things.Length} things are shown whole again, one of them went"); Drop(g); break; }      // the game took one away
            for (int k = Mathf.Min(24, s_Squares.Count); k > 0 && s_Load == null; k--) { if (s_NextSquare >= s_Squares.Count) s_NextSquare = 0; var q = s_Squares[s_NextSquare++]; if (q.R == null) continue; int to = Choose(q, eye, view); if (to != q.Now) Begin(q.G, q, to); }
            for (int k = all ? s_All.Count : Mathf.Min(8, s_All.Count); k > 0; k--)
            {
                if (s_Next >= s_All.Count) s_Next = 0; int i = s_Next++; var t = s_All[i]; if (t.R == null || t.F == null) { s_All.RemoveAt(i); if (s_All.Count == 0) return; continue; } if (!t.R.enabled || !t.R.gameObject.activeInHierarchy) continue;
                float far = Mathf.Sqrt(t.R.bounds.SqrDistance(eye)) - Jump, room = far <= 0 ? 0 : Most * far / (view * t.Scale); int to = -1; for (int l = t.M.Levels.Length - 1; l >= 0; l--) if (t.M.Levels[l].Off <= room * (l > t.Now ? Slack : 1)) { to = l; break; }
                if (to == t.Now) continue; if (to >= 0 && (t.Joined ? t.Made[to] : t.M.Levels[to].Made) == null && made++ > 0) continue; bool ok = false; try { ok = Put(t, to); } catch (Exception e) { s_Log?.Invoke("FAIL simpler model " + t.Own.name + ": " + e.Message); } if (!ok) { try { Put(t, -1); } catch { } s_All.RemoveAt(i); return; }
            }
        }
        public static string Loads() => $"{s_Loads} squares loaded, most {s_LoadMs:0.0} ms";
        public static string Report() => s_File == null ? "thin: off" : $"thin: {s_All.Count(t => t.Now >= 0)} of {s_All.Count} shown simpler ({string.Join(", ", s_All.Where(t => t.Now >= 0).GroupBy(t => t.M.Levels[t.Now].Off).OrderBy(g => g.Key).Select(g => $"{g.Count()} by {g.Key * 100:0} cm"))}), {s_Models.Sum(m => m.Levels.Count(l => l.Made != null))} versions loaded, {s_Groups.Where(g => g.Used).Sum(g => g.Things.Length)} of {s_Groups.Sum(g => g.Things.Length)} cut and joined into {s_Groups.Count} groups, {s_Squares.Count} squares ({string.Join(", ", s_Squares.GroupBy(q => q.Offs[q.Now]).OrderBy(g => g.Key).Select(g => $"{g.Count()} by {g.Key * 100:0} cm"))}), {s_Stands.Count} stand-ins with {s_Parts.Count} models, {s_Bytes >> 20} MB; {s_Loads} squares loaded, {s_LoadSum / Mathf.Max(1, s_Loads):0.0} ms each, most {s_LoadMs:0.0} ms, {s_LoadKB} KB";
    }
}
