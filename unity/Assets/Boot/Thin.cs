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
    // Things that Unity joined into one model (static batching) may not get another one: they fall out of the joint for good and draw all of it. They stay as they are, are kept out of the picture (rendering layers 0; their shadow stays) and a stand-in with their part of the simpler model is drawn. GPL-3.0-or-later.
    public static class Thin
    {
        class Level { public float Off; public int Count; public long At; public int[] Corners; public Mesh Made; }
        class Model { public uint Name; public int Points, Corners, Parts; public Vector3 Half; public int[] Stride; public Level[] Levels; }
        class Thing { public MeshRenderer R; public MeshFilter F; public Mesh Own; public Model M; public int Now = -1; public float Scale; public bool Joined; public int First, Parts; public uint Layers; public Mesh[] Made; public MeshRenderer Stand; public MeshFilter StandF; }
        public static bool On = true; public static float Most = 2; const float Slack = .8f, Jump = 3; const int Least = 1000;      // points it may be off; to a simpler one only with some room; metres; triangles a thing must have itself: joined models hold hundreds of small ones, not worth an object each
        static readonly List<Model> s_Models = new List<Model>(); static readonly List<Thing> s_All = new List<Thing>(); static readonly HashSet<Renderer> s_Had = new HashSet<Renderer>(); static FileStream s_File; static Action<string> s_Log; static Vector3 s_Eye; static float s_View; static int s_Next; static readonly Queue<float> s_Look = new Queue<float>(); static long s_Bytes; static bool s_Off; static readonly Dictionary<Renderer, Renderer> s_Stands = new Dictionary<Renderer, Renderer>(); static readonly List<Mesh> s_Parts = new List<Mesh>();

        public static void Start(string file, Action<string> log)
        {
            s_Log = log; if (!File.Exists(file)) { log("thin: no file of simpler models"); return; }
            try
            {
                s_File = File.OpenRead(file); var r = new BinaryReader(s_File); if (r.ReadUInt32() != 0x314e4854) throw new Exception("not such a file"); int n = r.ReadInt32();
                for (int i = 0; i < n; i++)
                {
                    var m = new Model { Name = r.ReadUInt32(), Points = r.ReadInt32(), Corners = r.ReadInt32(), Half = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()) }; m.Stride = new int[r.ReadInt32()]; for (int k = 0; k < m.Stride.Length; k++) m.Stride[k] = r.ReadInt32(); m.Parts = r.ReadInt32(); m.Levels = new Level[r.ReadInt32()];
                    for (int k = 0; k < m.Levels.Length; k++) { var l = m.Levels[k] = new Level { Off = r.ReadSingle(), Count = r.ReadInt32(), At = r.ReadInt64(), Corners = new int[m.Parts] }; for (int q = 0; q < m.Parts; q++) l.Corners[q] = r.ReadInt32(); } s_Models.Add(m);
                }
            }
            catch (Exception e) { log("FAIL simpler models: " + e.Message); s_Models.Clear(); s_File?.Dispose(); s_File = null; return; }
            log($"thin: {s_Models.Count} models have simpler versions"); UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => New(m == UnityEngine.SceneManagement.LoadSceneMode.Single);
        }
        static void New(bool all)
        {
            if (all) { s_All.Clear(); s_Had.Clear(); foreach (var m in s_Models) foreach (var l in m.Levels) if (l.Made != null) { UnityEngine.Object.Destroy(l.Made); l.Made = null; } foreach (var x in s_Parts) UnityEngine.Object.Destroy(x); s_Parts.Clear(); s_Stands.Clear(); s_Bytes = 0; } s_Look.Clear(); float t = Time.realtimeSinceStartup; foreach (var x in new[] { 1.5f, 5, 14 }) s_Look.Enqueue(t + x);      // after Hide.cs, which knows the walls by their own shape
        }
        static readonly Dictionary<(int, int), Model> s_Of = new Dictionary<(int, int), Model>();
        static Model Find(Mesh m)
        {
            Model o = null; foreach (var x in s_Models) if (x.Points == m.vertexCount && x.Parts == m.subMeshCount && (x.Half - m.bounds.extents).sqrMagnitude < 1e-4f * (1 + x.Half.sqrMagnitude) && x.Name == Hide.Name(m.name)) { o = x; break; }
            if (o == null || m.vertexBufferCount != o.Stride.Length || m.blendShapeCount > 0) return null; long c = 0; for (int i = 0; i < m.subMeshCount; i++) c += m.GetIndexCount(i); if (c != o.Corners) return null; for (int i = 0; i < o.Stride.Length; i++) if (m.GetVertexBufferStride(i) != o.Stride[i]) return null; return o;
        }
        static void Gather()
        {
            int n = 0; var cam = Camera.main; if (cam == null) return; var of = new Dictionary<Mesh, Model>(); int not = FarSky.Layers;
            foreach (var r in UnityEngine.Object.FindObjectsOfType<MeshRenderer>(true))
            {
                if (!s_Had.Add(r) || (1 << r.gameObject.layer & cam.cullingMask) == 0 || (1 << r.gameObject.layer & not) != 0 || !r.TryGetComponent<MeshFilter>(out var f) || f.sharedMesh == null) continue; var m = f.sharedMesh; if (!of.TryGetValue(m, out var o)) of[m] = o = Find(m); if (o == null || !r.sharedMaterials.All(Hide.Plain)) continue;
                bool joined = r.isPartOfStaticBatch; var z = joined ? Vector3.one : r.transform.lossyScale; int first = joined ? r.subMeshStartIndex : 0, parts = Mathf.Min(r.sharedMaterials.Length, o.Parts - first); if (joined && (parts < 1 || r.staticBatchRoot() != null)) continue; long own = 0; for (int i = 0; i < parts; i++) own += m.GetIndexCount(first + i); if (own < Least * 3) continue;
                s_All.Add(new Thing { R = r, F = f, Own = m, M = o, Scale = Mathf.Max(Mathf.Abs(z.x), Mathf.Abs(z.y), Mathf.Abs(z.z)), Joined = joined, First = first, Parts = parts, Layers = r.renderingLayerMask, Made = joined ? new Mesh[o.Levels.Length] : null }); n++;
            }
            if (n > 0) s_Log?.Invoke($"thin: {n} things in this level can be shown simpler");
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
        static bool Hidden(Renderer r) => r.forceRenderingOff || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly;
        static bool MakeStand(Thing t)
        {
            var g = new GameObject(t.R.name) { layer = t.R.gameObject.layer, hideFlags = HideFlags.DontSave }; g.transform.SetParent(t.R.transform, true); var w = g.transform.localToWorldMatrix; for (int i = 0; i < 16; i++) if (Mathf.Abs(w[i] - Matrix4x4.identity[i]) > 1e-3f) { UnityEngine.Object.Destroy(g); return false; }      // the points of joined things are in the world's measure
            t.StandF = g.AddComponent<MeshFilter>(); var o = t.Stand = g.AddComponent<MeshRenderer>(); var r = t.R; o.sharedMaterials = r.sharedMaterials; o.shadowCastingMode = ShadowCastingMode.Off; o.receiveShadows = r.receiveShadows; o.lightProbeUsage = r.lightProbeUsage; o.reflectionProbeUsage = r.reflectionProbeUsage; o.lightmapIndex = r.lightmapIndex; o.lightmapScaleOffset = r.lightmapScaleOffset; o.renderingLayerMask = t.Layers; o.sortingLayerID = r.sortingLayerID; o.sortingOrder = r.sortingOrder;
            if (r.HasPropertyBlock()) { var p = new MaterialPropertyBlock(); r.GetPropertyBlock(p); o.SetPropertyBlock(p); } s_Had.Add(o); return true;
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
            if (s_File == null) return; if (s_Look.Count > 0 && Time.realtimeSinceStartup > s_Look.Peek()) { s_Look.Dequeue(); Gather(); } if (s_All.Count == 0) return;
            if (!On || Screens.Back == "all") { if (!s_Off) { s_Off = true; foreach (var t in s_All) if (t.F != null && t.Now >= 0) Put(t, -1); } return; } var cam = Camera.main; if (cam == null) return;
            float scale = GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset rp ? rp.renderScale : 1, view = cam.pixelHeight * scale / (2 * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad)); var eye = cam.transform.position;
            bool all = s_Off || view != s_View || (eye - s_Eye).sqrMagnitude > Jump * Jump; s_Off = false; if (all) { s_View = view; s_Eye = eye; } int made = 0;      // all of them after a step of 3 m or a zoom, a few in each other frame
            for (int k = all ? s_All.Count : Mathf.Min(8, s_All.Count); k > 0; k--)
            {
                if (s_Next >= s_All.Count) s_Next = 0; int i = s_Next++; var t = s_All[i]; if (t.R == null || t.F == null) { s_All.RemoveAt(i); if (s_All.Count == 0) return; continue; } if (!t.R.enabled || !t.R.gameObject.activeInHierarchy) continue;
                float far = Mathf.Sqrt(t.R.bounds.SqrDistance(eye)) - Jump, room = far <= 0 ? 0 : Most * far / (view * t.Scale); int to = -1; for (int l = t.M.Levels.Length - 1; l >= 0; l--) if (t.M.Levels[l].Off <= room * (l > t.Now ? Slack : 1)) { to = l; break; }
                if (to == t.Now) continue; if (to >= 0 && (t.Joined ? t.Made[to] : t.M.Levels[to].Made) == null && made++ > 0) continue; bool ok = false; try { ok = Put(t, to); } catch (Exception e) { s_Log?.Invoke("FAIL simpler model " + t.Own.name + ": " + e.Message); } if (!ok) { try { Put(t, -1); } catch { } s_All.RemoveAt(i); return; }
            }
        }
        public static string Report() => s_File == null ? "thin: off" : $"thin: {s_All.Count(t => t.Now >= 0)} of {s_All.Count} shown simpler ({string.Join(", ", s_All.Where(t => t.Now >= 0).GroupBy(t => t.M.Levels[t.Now].Off).OrderBy(g => g.Key).Select(g => $"{g.Count()} by {g.Key * 100:0} cm"))}), {s_Models.Sum(m => m.Levels.Count(l => l.Made != null))} versions loaded, {s_Stands.Count} stand-ins with {s_Parts.Count} models, {s_Bytes >> 20} MB";
    }
}
