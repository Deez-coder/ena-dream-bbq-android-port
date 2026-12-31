using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace EnaPort
{
    // Leaves out what stands behind something solid. Only one of the game's levels has data of its own for this; in Uncanny Streets up to 500 of 519 drawn things don't reach a single pixel.
    // For each picture the big walls are held against the boxes of all other things (tools/hide/hide.cpp; the walls' shapes come from converter/Walls.cs), so the answer is for this very camera and nothing appears late:
    // the scripts have moved the camera -> another core starts on the answer -> just before the cameras draw: collect it. What casts a shadow keeps casting it. From an earlier port by the author. GPL-3.0-or-later.
    public static class Hide
    {
        [DllImport("hide")] static extern int hide_open(string path);
        [DllImport("hide")] static extern void hide_clear();
        [DllImport("hide")] static extern int hide_solid(uint name, int vertices, int indices, float x, float y, float z, int part, float[] place);
        [DllImport("hide")] static extern void hide_solid_on(int id, int on);
        [DllImport("hide")] static extern int hide_box(float x, float y, float z, float hx, float hy, float hz, float from);
        [DllImport("hide")] static extern void hide_box_small(int id, float size);
        [DllImport("hide")] static extern void hide_tiny(float size);
        [DllImport("hide")] static extern void hide_box_on(int id, int on);
        [DllImport("hide")] static extern void hide_box_move(int id, float x, float y, float z, float hx, float hy, float hz);
        [DllImport("hide")] static extern int hide_run(float[] vp, float[] eye, int most, int[] changed, int room);
        [DllImport("hide")] static extern void hide_start(float[] vp, float[] eye, int most);
        [DllImport("hide")] static extern void hide_ahead(int[] to);
        [DllImport("hide")] static extern int hide_used(int[] to, int room);
        [DllImport("hide")] static extern void hide_stats(int[] to);

        sealed class Thing { public Renderer R; public Transform T; public int Box, Still, Seen, Queue; public float More; public List<int> Solids; public Material M; public int Of; public ShadowCastingMode Mode; public bool Fixed, Skin, Alive, Hidden; public Matrix4x4 Stood; public ParticleSystem Part; public float Reach; public bool Goes; public ParticleSystemCullingMode Was; public Animator Mover; }
        static readonly List<Thing> s_Owners = new List<Thing>(), s_Things = new List<Thing>(), s_Moving = new List<Thing>(), s_Walls = new List<Thing>(); static readonly int[] s_Changed = new int[8192], s_Used = new int[1024], s_Stats = new int[8], s_Ahead = new int[7]; static readonly float[] s_M = new float[16], s_E = new float[3];
        static readonly Queue<float> s_Look = new Queue<float>(); static bool s_Open, s_On; static Camera s_Eye; static int s_Next, s_Layers, s_Frames, s_Others; static float s_Wait; static int s_Fell; static long s_Watched, s_Collected; static readonly long[] s_Part = new long[3]; static int s_Moved, s_UsedCount; static Action<string> s_Log; static string s_Other = "";
        public static int Most = 8000; static bool Off => !Screens.On || Screens.Back == "all"; public static int Count => s_On ? s_Stats[3] : 0;

        public static void Start(string file, Action<string> log)
        {
            s_Log = log; if (!File.Exists(file)) { log("hiding: no file of walls, everything is drawn"); return; } int n; try { n = hide_open(file); } catch (Exception e) { log("FAIL hiding: " + e.Message); return; } if (n < 0) { log("FAIL walls " + n); return; }
            s_Open = true; log($"hiding: {n} models can stand in front of others"); RenderPipelineManager.beginContextRendering += Before; UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => New();
            var loop = PlayerLoop.GetCurrentPlayerLoop(); var top = loop.subSystemList; for (int i = 0; i < top.Length; i++) if (top[i].type == typeof(UnityEngine.PlayerLoop.PreLateUpdate)) top[i].subSystemList = top[i].subSystemList.Append(new PlayerLoopSystem { type = typeof(Hide), updateDelegate = Late }).ToArray(); PlayerLoop.SetPlayerLoop(loop);
        }
        static void New() { ShowAll(); s_Gather = null; s_Found = null; s_Rounds = 0; hide_clear(); s_Things.Clear(); s_Empty.Clear(); s_Moving.Clear(); s_Walls.Clear(); s_Owners.Clear(); s_UsedCount = 0; s_Next = s_Layers = 0; s_Eye = null; s_Look.Clear(); float t = Time.realtimeSinceStartup; foreach (var x in new[] { .2f, 3, 12 }) s_Look.Enqueue(t + x); }

        static readonly Dictionary<string, uint> s_Names = new Dictionary<string, uint>();
        public static uint Name(string s) { if (s_Names.TryGetValue(s, out var h)) return h; h = 2166136261; foreach (var b in Encoding.UTF8.GetBytes(s)) h = (h ^ b) * 16777619; return s_Names[s] = h; }
        static void M(Matrix4x4 m) { for (int i = 0; i < 16; i++) s_M[i] = m[i]; }
        static float P(Material m, string n, float no) => m.HasProperty(n) ? m.GetFloat(n) : no;
        // stays inside its box, is drawn where it is and only if nothing is in front of it
        static readonly HashSet<string> s_Plain = new HashSet<string> { "EnaPort/Master", "EnaPort/Cel", "EnaPort/Ground", "EnaPort/Triplanar", "EnaPort/ShadowedUnlit", "EnaPort/Dithered", "Universal Render Pipeline/Unlit", "Universal Render Pipeline/Lit", "Universal Render Pipeline/Simple Lit", "EnaPort/Glass", "EnaPort/Mirror", "EnaPort/HdrColor", "EnaPort/GodRay", "EnaPort/Goo", "EnaPort/DepthFog", "EnaPort/Crystal", "EnaPort/Coral", "EnaPort/CensorBar", "EnaPort/Tinted", "EnaPort/Smoke3d", "EnaPort/OutworldSolid", "EnaPort/DoorVfx" };
        public static bool Plain(Material m) => m != null && m.shader != null && (m.shader.name == "EnaPort/Decal" || s_Plain.Contains(m.shader.name) && !Screens.Odd(m));      // a stain ignores what is in front, but only colours what lies inside its box
        static readonly HashSet<string> s_Walling = new HashSet<string> { "EnaPort/Master", "EnaPort/Ground", "EnaPort/Triplanar", "EnaPort/ShadowedUnlit", "EnaPort/OutworldSolid", "Universal Render Pipeline/Unlit", "Universal Render Pipeline/Lit", "Universal Render Pipeline/Simple Lit" };
        // covers all behind it, seen from its front
        static bool Solid(Material m)
        {
            if (!Plain(m) || m.IsKeywordEnabled("_ALPHATEST_ON") || P(m, "_AlphaClip", 0) != 0 || P(m, "_Surface", 0) != 0 || P(m, "_SrcBlend", 1) != 1 || P(m, "_DstBlend", 0) != 0 || P(m, "_ZWrite", 1) != 1 || P(m, "_Cull", 2) == 1) return false;
            return s_Walling.Contains(m.shader.name);
        }
        // how far it may reach out of its box: a smoke column sways, in the model's own measure (Smoke3d.shader)
        static float Sways(Renderer r, Mesh mesh, List<Material> mats)
        {
            float most = 0; foreach (var m in mats) if (m != null && m.shader.name == "EnaPort/Smoke3d") most = Mathf.Max(most, 1.5f * Mathf.Abs(P(m, "_Amplitude", 1)) * Mathf.Pow(Mathf.Max(mesh.bounds.max.z * P(m, "_HeightScale", 1), 0), P(m, "_HeightFalloff", 1))); var z = r.transform.lossyScale; return most * Mathf.Max(Mathf.Abs(z.x), Mathf.Abs(z.y), Mathf.Abs(z.z));
        }
        // Whether what animates it also goes on while nobody sees it: otherwise a hidden thing would stand still, and stay hidden
        static bool Lives(Transform t, out bool moves, out bool body)
        {
            moves = body = false; bool ok = true; for (; t != null; t = t.parent)
            {
                if (t.TryGetComponent<Animator>(out var a)) { moves = true; ok &= a.cullingMode == AnimatorCullingMode.AlwaysAnimate; } if (t.TryGetComponent<Animation>(out var l)) { moves = true; ok &= l.cullingType == AnimationCullingType.AlwaysAnimate; } if (t.TryGetComponent<Rigidbody>(out _)) body = true;
            }
            return ok;
        }
        // Clouds of particles that go along with their owner, never end and can be worked out for any moment: hidden ones rest, and are where they should be when they show again, as when the game itself looks away
        static bool Keeps(ParticleSystem p) { var m = p.main; return m.loop && m.simulationSpace == ParticleSystemSimulationSpace.Local && p.proceduralSimulationSupported && !p.trails.enabled && !p.lights.enabled && !p.subEmitters.enabled && p.isPlaying && p.particleCount > 0 && p.time + (m.prewarm ? 1000 : 0) > m.startLifetime.constantMax; }
        // Clouds with trails, and ones too short-lived to be asked at the right moment, can't be worked out for any moment. While hidden they go on moving and are only not drawn: their culling is set to "always" for that time.
        static bool Goes(ParticleSystem p) { var m = p.main; return m.loop && m.simulationSpace == ParticleSystemSimulationSpace.Local && !p.lights.enabled && !p.subEmitters.enabled && p.isPlaying && (!p.trails.enabled || !p.trails.worldSpace); }
        // The largest grain of a cloud, in metres; -1: can't be told. A cloud is left out when that is under a point and a half: Lost Village's 86 clouds of dust are specks of 5 cm, most of them 30 m away and more
        static float Grain(ParticleSystem p, ParticleSystemRenderer r)
        {
            var m = p.main; var big = p.sizeOverLifetime; if (m.startSize3D || p.sizeBySpeed.enabled || big.enabled && big.separateAxes || r.renderMode == ParticleSystemRenderMode.Stretch) return -1; var z = p.transform.lossyScale; float size = m.startSize.constantMax * Mathf.Max(Mathf.Abs(z.x), Mathf.Abs(z.y), Mathf.Abs(z.z)); if (m.startSize.mode == ParticleSystemCurveMode.Curve || m.startSize.mode == ParticleSystemCurveMode.TwoCurves) return -1;
            if (big.enabled) { var c = big.size; float most = 1; if (c.mode == ParticleSystemCurveMode.Constant || c.mode == ParticleSystemCurveMode.TwoConstants) most = c.constantMax; else { most = 0; foreach (var curve in new[] { c.curveMax, c.curveMin }) if (curve != null) for (int i = 0; i <= 16; i++) most = Mathf.Max(most, curve.Evaluate(i / 16f)); most *= c.curveMultiplier; } size *= most; }
            if (r.renderMode == ParticleSystemRenderMode.Mesh) { if (r.meshCount != 1 || r.mesh == null) return -1; size *= r.mesh.bounds.size.magnitude; } return size;
        }
        // how far such a cloud can get from its owner in a life: a first guess, before it has been watched
        static float Far(ParticleSystem p) { var m = p.main; var h = p.shape; var z = p.transform.lossyScale; float size = Mathf.Max(Mathf.Abs(z.x), Mathf.Abs(z.y), Mathf.Abs(z.z)); return 1.5f * size * (Mathf.Abs(m.startSpeed.constantMax) * m.startLifetime.constantMax + m.startSize.constantMax + (h.enabled ? h.radius + h.position.magnitude + h.scale.magnitude : 0)); }
        // the box of a resting cloud is old, so: as far as it ever reached from its owner, and half as much again
        static Bounds Cloud(Thing t) { var at = t.T.position; if (!t.Hidden || t.Goes) { var b = t.R.bounds; var d = b.center - at; var e = b.extents; t.Reach = Mathf.Max(t.Reach, 1.5f * new Vector3(Mathf.Abs(d.x) + e.x, Mathf.Abs(d.y) + e.y, Mathf.Abs(d.z) + e.z).magnitude); } return new Bounds(at, Vector3.one * (2 * t.Reach)); }
        // Clouds the game ships without any material (Lost Village: 45): they can't show, but are prepared and drawn all the same
        static readonly List<Renderer> s_Empty = new List<Renderer>(); static bool s_EmptyOff; static readonly List<Material> s_Mats = new List<Material>();
        static void Empty(bool off)
        {
            if (off != s_EmptyOff) { s_EmptyOff = off; foreach (var r in s_Empty) if (r != null) r.forceRenderingOff = off; }
            if (s_Empty.Count == 0 || !off) return; int k = Time.frameCount % s_Empty.Count; var e = s_Empty[k]; if (e == null) { s_Empty.RemoveAt(k); return; } e.GetSharedMaterials(s_Mats); bool none = true; foreach (var m in s_Mats) none &= m == null; e.forceRenderingOff = none; if (!none) s_Empty.RemoveAt(k);
        }
        static bool On(Thing t) => t.R != null && t.R.enabled && t.R.gameObject.activeInHierarchy;
        // In steps, a few ms of a frame each (Late): 4,700 things in one go took 440 ms on a Mali-G52 phone. What is found so far already hides and is hidden.
        static IEnumerator<bool> s_Gather; static long s_Until, s_Longest, s_Worked; static int s_Rounds, s_Slices; const double First = 6, Later = 2;      // ms; the first round comes right after loading, when most is still to be found
        static readonly Dictionary<Material, bool> s_IsPlain = new Dictionary<Material, bool>(); static bool PlainOnce(Material m) { if (m == null) return false; if (!s_IsPlain.TryGetValue(m, out bool b)) s_IsPlain[m] = b = Plain(m); return b; }
        static void GatherOn()
        {
            if (s_Gather == null) { if (s_Look.Count == 0 || Time.realtimeSinceStartup <= s_Look.Peek()) return; s_Look.Dequeue(); s_Rounds++; s_Longest = s_Worked = 0; s_Slices = 0; s_IsPlain.Clear(); s_Gather = Gather(); }
            long t0 = Stopwatch.GetTimestamp(); s_Until = t0 + (long)((s_Rounds == 1 ? First : Later) * Stopwatch.Frequency / 1000); if (!s_Gather.MoveNext()) s_Gather = null; long d = Stopwatch.GetTimestamp() - t0; s_Longest = Math.Max(s_Longest, d); s_Worked += d; s_Slices++;
            if (s_Gather == null && s_Found != null) { double ms = 1000.0 / Stopwatch.Frequency; s_Log?.Invoke($"{s_Found}; {s_Worked * ms:0} ms in {s_Slices} frames, longest {s_Longest * ms:0.0}"); s_Found = null; }
        }
        // One that Thin.cs made: a square of a street, drawn in place of a part of it. Casts no shadow, never moves. "b": where it is; it has no model yet, so asking the thing itself gives a point in the middle of the world, and whole streets vanished whenever that point was behind a wall
        public static void Add(Renderer r, Bounds b)
        {
            if (!s_Open) return; var c = b.center; var h = b.extents; var t = new Thing { R = r, T = r.transform, Mode = ShadowCastingMode.Off, Fixed = true, M = r.sharedMaterial, Alive = r.enabled && r.gameObject.activeInHierarchy }; t.Box = hide_box(c.x, c.y, c.z, h.x + .01f, h.y + .01f, h.z + .01f, .5f); if (!t.Alive) hide_box_on(t.Box, 0); while (s_Things.Count <= t.Box) s_Things.Add(null); s_Things[t.Box] = t;
        }
        static string s_Found;
        static IEnumerator<bool> Gather()
        {
            var had = new HashSet<Renderer>(s_Things.Concat(s_Walls).Select(t => t.R).Concat(s_Empty)); var mats = new List<Material>(); int all = 0, still = 0, other = 0, surfaces = 0; int not = FarSky.Layers | Screens.LampLayers; foreach (var c in Camera.allCameras) if (c != s_Eye) not |= c.cullingMask & ~(c.targetTexture == null ? s_Eye.cullingMask : 0);
            yield return true; var found = UnityEngine.Object.FindObjectsOfType<Renderer>(true); yield return true;
            foreach (var r in found)
            {
                if (Stopwatch.GetTimestamp() > s_Until) yield return true; if (r == null) continue;
                var skin = r as SkinnedMeshRenderer; bool flat = r is SpriteRenderer; var part = r is ParticleSystemRenderer ? r.GetComponent<ParticleSystem>() : null; if (skin == null && !(r is MeshRenderer) && !flat && part == null || had.Contains(r)) continue; all++; int bit = 1 << r.gameObject.layer; if ((bit & s_Eye.cullingMask) == 0 || (bit & not) != 0 || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly || r.forceRenderingOff) { other++; continue; }
                var m = skin != null ? skin.sharedMesh : r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null; r.GetSharedMaterials(mats); if (part != null && mats.All(x => x == null)) { s_Empty.Add(r); other++; continue; } if (m == null && !flat && part == null || mats.Count == 0 || part != null && !Keeps(part) && !Goes(part)) { other++; continue; } bool body = false, fix = r.isPartOfStaticBatch; bool lives = fix || Lives(r.transform, out _, out body);
                var t = new Thing { R = r, T = r.transform, Mode = r.shadowCastingMode, Skin = skin != null, Mover = skin != null ? skin.GetComponentInParent<Animator>() : null, Fixed = fix, M = mats[0], Queue = mats[0] != null ? mats[0].renderQueue : 0, Box = -1 }; t.Alive = On(t); bool hides = !lives ? false : mats.All(x => PlainOnce(x) || flat && x != null && x.shader.name == "Sprites/Default" || part != null && (x == null || x.shader.name.StartsWith("Universal Render Pipeline/Particles/") && !Screens.Odd(x))) && r.GetComponents<MonoBehaviour>().All(c => c == null || c.GetType().Name != "SpriteBillboard" && c.GetType().Name != "OscillationAnimator"); if (!lives) still++; else if (!hides) other++;
                if (hides) { var b = r.bounds; if (part != null) { t.Part = part; if (!Keeps(part)) { t.Goes = true; t.Reach = Far(part); } b = Cloud(t); } var c = b.center; var h = b.extents; float more = t.More = (t.Skin ? .1f : .01f) + Sways(r, m, mats); t.Box = hide_box(c.x, c.y, c.z, h.x + more, h.y + more, h.z + more, .5f); if (!t.Skin && !flat) { float grain = part == null ? 0 : Grain(part, (ParticleSystemRenderer)r); if (grain >= 0) hide_box_small(t.Box, grain * Specks / 1.5f); } if (!t.Alive) hide_box_on(t.Box, 0); while (s_Things.Count <= t.Box) s_Things.Add(null); s_Things[t.Box] = t; s_Layers |= bit; if (!fix) { t.T.hasChanged = false; s_Moving.Add(t); } }
                if (t.Skin || flat || part != null || body || r.bounds.extents.sqrMagnitude < 1 || r.GetComponentInParent<LODGroup>() != null) continue;
                int first = fix ? ((MeshRenderer)r).subMeshStartIndex : 0, ix = 0; for (int i = 0; i < m.subMeshCount; i++) ix += (int)m.GetIndexCount(i); var half = m.bounds.extents; M(fix ? Matrix4x4.identity : r.localToWorldMatrix); if (fix && r.transform.root != null && r.staticBatchRoot() is Transform root) M(root.localToWorldMatrix);
                for (int i = 0; i < mats.Count && first + i < m.subMeshCount; i++) { if (!Solid(mats[i])) continue; int id = hide_solid(Name(m.name), m.vertexCount, ix, half.x, half.y, half.z, first + i, s_M); if (id < 0) continue; if (t.Solids == null) { t.Of = i; t.M = mats[i]; t.Queue = t.M.renderQueue; } (t.Solids ??= new List<int>()).Add(id); while (s_Owners.Count <= id) s_Owners.Add(null); s_Owners[id] = t; if (!t.Alive) hide_solid_on(id, 0); surfaces++; }
                if (t.Solids != null) { t.Stood = t.T.localToWorldMatrix; if (t.Box < 0 && !fix) t.T.hasChanged = false; s_Walls.Add(t); }
            }
            if (all > 0) s_Found = $"hiding: {s_Things.Count} things can be hidden, {s_Walls.Count} can stand in front ({surfaces} new surfaces); new {all}, of them {still} would stand still, {other} of other kinds";
        }
        public static Transform staticBatchRoot(this Renderer r) => s_Root?.GetValue(r) as Transform; static readonly System.Reflection.PropertyInfo s_Root = typeof(Renderer).GetProperty("staticBatchRootTransform", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);

        static void Show(Thing t, bool hidden) { if (t.Goes && t.Hidden != hidden && t.Part != null) { var m = t.Part.main; if (hidden) { t.Was = m.cullingMode; m.cullingMode = ParticleSystemCullingMode.AlwaysSimulate; } else m.cullingMode = t.Was; } t.Hidden = hidden; if (t.R == null) return; Thin.Also(t.R, hidden); if (t.Mode == ShadowCastingMode.Off) t.R.forceRenderingOff = hidden; else t.R.shadowCastingMode = hidden ? ShadowCastingMode.ShadowsOnly : t.Mode; }
        static void ShowAll() { if (!s_On) return; s_On = false; foreach (var t in s_Things) if (t.Hidden) { Show(t, false); hide_box_on(t.Box, t.Alive ? 1 : 0); } }
        static void Alive(Thing t, bool on) { t.Alive = on; if (t.Box >= 0) { if (t.Hidden) Show(t, false); hide_box_on(t.Box, on ? 1 : 0); } if (t.Solids != null) foreach (int s in t.Solids) hide_solid_on(s, on ? 1 : 0); }
        static void Fall(Thing t) { foreach (int s in t.Solids) hide_solid_on(s, 0); t.Solids = null; }      // it moves or is no longer solid: from now on it hides nothing

        static bool Went(Thing t) => !t.Fixed && t.T.localToWorldMatrix != t.Stood;      // an animation that holds a hut in its place writes it anew in every frame, so "changed" alone says nothing
        // a house's first material can be its see-through trim: what counts is the first solid one
        static Material Of(Thing t) { if (t.Of == 0) return t.R.sharedMaterial; t.R.GetSharedMaterials(s_Mats); return t.Of < s_Mats.Count ? s_Mats[t.Of] : null; }
        static void Wall(Thing t, bool material)
        {
            if (t.Solids == null) return; bool on = On(t); if (on != t.Alive) Alive(t, on); if (on && (Went(t) || material && (Of(t) != t.M || t.M == null || t.M.renderQueue != t.Queue || (t.Seen++ & 7) == 0 && !Solid(t.M)))) Fall(t);
        }
        // Right after all scripts have had their LateUpdate: what changed, then start on the answer
        static void Late()
        {
            if (!s_Open) return; Empty(!Off); if (Off) return; long t0 = Stopwatch.GetTimestamp(); s_Frames++; if (s_Eye != null) GatherOn();
            for (int i = 0; i < s_UsedCount; i++) { var t = s_Owners[s_Used[i]]; if (t == null || i > 0 && t == s_Owners[s_Used[i - 1]]) continue; Wall(t, (i + s_Frames & 15) == 0); }      // one that hides something right now goes or moves: at once
            for (int i = s_Walls.Count - 1 - (s_Frames & 31); i >= 0; i -= 32) { var t = s_Walls[i]; if (t.Solids == null) s_Walls.RemoveAt(i); else Wall(t, true); }      // the others: each about twice a second
            long t1 = Stopwatch.GetTimestamp(); s_Part[0] += t1 - t0;
            for (int i = 0; i < s_Moving.Count; i++)      // what stood still for two seconds is asked in every eighth frame
            {
                var t = s_Moving[i]; if (!t.Alive || t.Still > 120 && (i + s_Frames & 7) != 0 || t.R == null) continue; if ((!t.Skin || t.Mover is object && t.Mover != null && !t.Mover.enabled) && (t.Part == null || t.Hidden && !t.Goes || (i + s_Frames & 15) != 0) && !t.T.hasChanged) { t.Still++; continue; } t.Still = 0; s_Moved++; t.T.hasChanged = false; var b = t.Part != null ? Cloud(t) : t.R.bounds; var c = b.center; var h = b.extents; float more = t.More; hide_box_move(t.Box, c.x, c.y, c.z, h.x + more, h.y + more, h.z + more);
            }
            long t2 = Stopwatch.GetTimestamp(); s_Part[1] += t2 - t1;
            for (int i = Mathf.Min(s_Things.Count, 60); i > 0; i--) { if (s_Next >= s_Things.Count) s_Next = 0; var t = s_Things[s_Next++]; bool on = On(t); if (on != t.Alive) Alive(t, on); }      // the others: a few in each frame
            s_Part[2] += Stopwatch.GetTimestamp() - t2;
            if (s_Eye != null && s_Eye.isActiveAndEnabled && s_Things.Count > 0 && Time.unscaledTime >= s_Wait) { Place(s_Eye); hide_start(s_M, s_E, Most); } s_Watched += Stopwatch.GetTimestamp() - t0;
        }
        // Pieces whose whole box is smaller than this many points of the 3D picture, from corner to corner, are left out: at most a speck, but each a draw of its own (D1Grey's street: 353 of 466 unseen things)
        public static float Specks = 4;      // at 1560x720: 215 pixels of 1.1 million changed there, 109 in the bright street
        static void Place(Camera c) { float scale = GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset rp ? rp.renderScale : 1; hide_tiny(Specks * 2 * Mathf.Tan(c.fieldOfView * .5f * Mathf.Deg2Rad) / Mathf.Max(200, c.pixelHeight * scale)); var p = c.transform.position; s_E[0] = p.x; s_E[1] = p.y; s_E[2] = p.z; M(c.projectionMatrix * c.worldToCameraMatrix); }

        // Before any camera of this frame draws. Unity asks more than once per frame: cameras that draw into a picture of their own come as a group of their own
        static void Before(ScriptableRenderContext context, List<Camera> cams)
        {
            if (Off) { ShowAll(); return; } Camera eye = null, second = null; foreach (var c in cams) { if (c.cameraType != CameraType.Game) continue; if (c.targetTexture == null && !c.orthographic && c.name == "Main Camera") eye = c; else if ((c.cullingMask & s_Layers) != 0) second = c; }
            if (eye == null && second == null) return; if (eye == null) { s_Others++; s_Other = second.name; s_Wait = Time.unscaledTime + 1; ShowAll(); return; } if (s_Eye != eye) { ShowAll(); s_Eye = eye; } if (second != null) { s_Others++; s_Other = second.name; s_Wait = Time.unscaledTime + 1; }      // another camera sees the same things from elsewhere: show everything
            if (Time.unscaledTime < s_Wait) { ShowAll(); return; } if (s_Things.Count == 0) return; long t0 = Stopwatch.GetTimestamp(); s_On = true; Place(eye); int n = hide_run(s_M, s_E, Most, s_Changed, s_Changed.Length); s_UsedCount = hide_used(s_Used, s_Used.Length);
            for (int i = 0; i < s_UsedCount; i++) { var t = s_Owners[s_Used[i]]; if (t != null && t.Solids != null && !t.Fixed && t.T != null && Went(t)) { Fall(t); ShowAll(); s_Fell++; return; } }      // one that hid nothing until now may have moved since it was last looked at: everything is drawn once
            for (int i = 0; i < n; i++) { int k = s_Changed[i]; Show(s_Things[k >= 0 ? k : -1 - k], k >= 0); } hide_stats(s_Stats); s_Collected += Stopwatch.GetTimestamp() - t0;
        }
        public static List<Renderer> Now() => s_Things.Where(t => t.Hidden && t.R != null).Select(t => t.R).ToList();      // tests
        // tests: how large it is on the screen, and how old its box
        public static string Told(Renderer r)
        {
            var t = s_Things.Find(x => x != null && x.R == r); var c = s_Eye; if (t == null) return "not in the list"; var b = r.bounds; float far = Vector3.Distance(b.center, c.transform.position); return $"{b.size.magnitude / far / (2 * Mathf.Tan(c.fieldOfView / 2 * Mathf.Deg2Rad)) * c.pixelHeight:0.0} pixels at {far:0} m, angle of view {c.fieldOfView:0}, box {t.Box}, skinned {t.Skin}, cloud {t.Part != null}, fixed {t.Fixed}, still {t.Still}, camera at {c.transform.position}";
        }
        // tests: why is it drawn although nobody sees it?
        public static string Why(Renderer r)
        {
            var t = s_Things.Find(x => x.R == r); if (t != null) { var b = r.bounds; float far = Vector3.Distance(b.center, s_Eye.transform.position), tall = b.size.magnitude / far / (2 * Mathf.Tan(s_Eye.fieldOfView / 2 * Mathf.Deg2Rad)) * Screen.height; return tall < 6 ? "box under 6 pixels" : tall < 30 ? "box under 30 pixels" : t.Skin ? "larger, skinned" : "larger"; }
            if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) return r.GetType().Name; if (!r.isPartOfStaticBatch && !Lives(r.transform, out _, out _)) return "would stand still"; var m = r.sharedMaterials.FirstOrDefault(x => !Plain(x)); return m != null ? "material " + m.shader.name : "script or layer " + r.gameObject.layer;
        }
        // tests: the largest things that hide nothing, and why
        public static void NoWalls(Action<string> log)
        {
            foreach (var g in UnityEngine.Object.FindObjectsOfType<ParticleSystemRenderer>().Where(r => r.enabled).GroupBy(r => (r.name, r.sharedMaterials.Length, r.sharedMaterial)).Select(k => k)) { var r = g.First(); var p = r.GetComponent<ParticleSystem>(); var m = p.main; log($"particles {g.Count()}x {r.name}: {p.particleCount} now, max {m.maxParticles}, culling {m.cullingMode}, {m.simulationSpace}, loop {m.loop}, life {m.startLifetime.constantMax}, speed {m.startSpeed.constantMax}, size {m.startSize.constantMax}, {r.renderMode}, trails {p.trails.enabled} {p.trails.lifetime.constantMax} {(p.trails.enabled ? p.trails.worldSpace : false)}, materials {string.Join(" / ", r.sharedMaterials.Select(x => x == null ? "-" : x.shader.name))}, mesh {(r.mesh == null ? "-" : (r.mesh.bounds.size * 100).ToString() + " cm")}, scale {r.transform.lossyScale}, {m.scalingMode}, trail {p.trails.widthOverTrail.constantMax} ratio {p.trails.ratio} by size {p.trails.sizeAffectsWidth}, colour {m.startColor.colorMax}, rate {p.emission.rateOverTime.constantMax}, box {r.bounds.size}, procedural {p.proceduralSimulationSupported}, on {r.transform.parent?.name}"); }
            string Mat(Material m) => m == null ? "no material" : m.shader.name + (m.IsKeywordEnabled("_ALPHATEST_ON") ? " cut out" : "") + string.Concat(new[] { "_AlphaClip", "_Surface", "_SrcBlend", "_DstBlend", "_ZWrite", "_Cull" }.Where(m.HasProperty).Select(n => $" {n.Substring(1)}{m.GetFloat(n)}"));
            string No(Renderer r)
            {
                if (r is SkinnedMeshRenderer) return "skinned"; if (!(r is MeshRenderer) || !r.TryGetComponent<MeshFilter>(out var f) || f.sharedMesh == null) return null; if (r.bounds.extents.sqrMagnitude < 1) return null; if (!r.isPartOfStaticBatch) { Lives(r.transform, out _, out bool body); if (body) return "a body"; } if (r.GetComponentInParent<LODGroup>() != null) return "LOD group";
                var bad = r.sharedMaterials.FirstOrDefault(m => !Solid(m)); return bad != null || r.sharedMaterials.Length == 0 ? "material " + Mat(bad) : "solid, but not in the file or fell";
            }
            var walls = new HashSet<Renderer>(s_Walls.Where(t => t.Solids != null).Select(t => t.R)); foreach (var g in UnityEngine.Object.FindObjectsOfType<Renderer>().Where(r => r.enabled && !walls.Contains(r) && r.bounds.size.magnitude > 2).Select(r => (r, why: No(r))).Where(x => x.why != null).GroupBy(x => x.why).OrderByDescending(g => g.Sum(x => x.r.bounds.size.sqrMagnitude)).Take(12)) log($"no wall, {g.Key}: {g.Count()}, {string.Join(", ", g.GroupBy(x => x.r.name).OrderByDescending(n => n.Max(x => x.r.bounds.size.magnitude)).Take(6).Select(n => $"{n.Count()}x {n.Key} {n.Max(x => x.r.bounds.size.magnitude):0} m"))}");
        }
        // For the log: the last picture, and the main thread's time per frame since the last report
        public static string Report()
        {
            if (!s_Open) return "off"; if (s_Frames == 0) return "resting"; hide_ahead(s_Ahead); double f = 1000.0 / Stopwatch.Frequency / s_Frames; string s = $"{(s_On ? "" : "NOT NOW, ")}{s_Stats[3]} of {s_Stats[2]} in view hidden by {s_Stats[0]} walls ({s_Stats[1]} faces), {s_Stats[4] + s_Stats[5]} us; main thread {s_Watched * f:0.00} + {s_Collected * f:0.00} ms, waited {s_Ahead[4] / 1000.0 / s_Frames:0.00}; walls {s_Part[0] * f:0.00} ({s_Walls.Count}), movers {s_Part[1] * f:0.00} ({s_Moving.Count(t => t.Alive)} of {s_Moving.Count}, {s_Moved / s_Frames} moved, {s_Moving.Count(t => t.Alive && t.Skin)} skinned), others {s_Part[2] * f:0.00}; ready {s_Ahead[0]}, own {s_Ahead[1]} ({s_Ahead[5]} taken back), begun after {s_Ahead[6] / Mathf.Max(1, s_Ahead[0] + s_Ahead[5])} us, camera moved {s_Ahead[2]}, unchanged {s_Ahead[3]}; other cameras {s_Others} {s_Other}, moved walls {s_Fell}";
            s_Moved = 0; Array.Clear(s_Part, 0, 3); s_Frames = 0; s_Watched = s_Collected = 0; return s;
        }
    }
}
