using System;
using System.Linq;
using UnityEngine;

namespace EnaPort
{
    // Test lines only: "readers <s>" lists everything that reads a camera's depth or picture copy, "sky <s>" how bright the far sky's own picture is. GPL-3.0-or-later.
    public static class Probe
    {
        public static void Readers(Action<string> log)
        {
            foreach (var g in Resources.FindObjectsOfTypeAll<Renderer>().SelectMany(r => r.sharedMaterials.Select(m => (r, m, k: Screens.Reads(m)))).Where(x => x.k.depth || x.k.picture)
                .GroupBy(x => $"{x.m.shader.name} {(x.k.depth ? "depth" : "")}{(x.k.picture ? "picture" : "")}, layer {x.r.gameObject.layer}, {(x.r.gameObject.scene.IsValid() ? "in the level" : "PREFAB")}, {(x.r.enabled && x.r.gameObject.activeInHierarchy ? x.r.isVisible ? "SEEN" : "on" : "off")}"))
                log($"reader: {g.Count()}x {g.Key}: {string.Join(", ", g.Take(4).Select(x => $"{x.r.name} [{x.m.name}] {x.r.bounds.size}"))}");
        }
        // "spikes <s> <seconds>": every frame's time and what was drawn, a line a second and the heaviest frames, to find work that comes and goes while nothing moves
        public static System.Collections.IEnumerator Spikes(float sec, Action<string> log)
        {
            var names = new[] { "Draw Calls Count", "SetPass Calls Count", "Vertices Count", "Shadow Casters Count", "Render Textures Count", "Vertex Buffer Upload In Frame Bytes", "Index Buffer Upload In Frame Bytes", "Triangles Count" }; var r = names.Select(k => Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, k)).ToArray();
            var all = new System.Collections.Generic.List<double[]>(); float t0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t0 < sec) { yield return null; all.Add(new[] { Time.realtimeSinceStartup - t0, Time.unscaledDeltaTime * 1000.0, Diary.Gpu }.Concat(r.Select(x => x.Valid ? (double)x.LastValue : -1)).ToArray()); }
            string Row(double[] v) => $"{v[0]:0.00} s: frame {v[1]:0.0}, chip {v[2]:0.00} ms; draws {v[3]}, passes {v[4]}, points {v[5] / 1000:0}k, casters {v[6]}, pictures {v[7]}, sent {v[8] / 1024:0}+{v[9] / 1024:0} KB";
            foreach (var g in all.GroupBy(v => (int)v[0])) { var s = Enumerable.Range(0, 11).Select(i => g.Average(v => v[i])).ToArray(); log($"spikes, second {g.Key}: chip {s[2]:0.00} most {g.Max(v => v[2]):0.00} ms, draws {g.Min(v => v[3])}-{g.Max(v => v[3])}, points {g.Min(v => v[5]) / 1000:0}-{g.Max(v => v[5]) / 1000:0}k, triangles {g.Max(v => v[10]) / 1000:0}k, sent {s[8] / 1024:0}+{s[9] / 1024:0} KB"); }
            foreach (var v in all.OrderByDescending(v => v[2]).Take(8)) log("spike at " + Row(v)); foreach (var x in r) x.Dispose();
        }
        // "cpu <s> <seconds>": what all threads of the program together work in a frame
        public static System.Collections.IEnumerator Cpu(float sec, Action<string> log)
        {
            var p = System.Diagnostics.Process.GetCurrentProcess(); double a = p.TotalProcessorTime.TotalMilliseconds; int f = Time.frameCount; yield return new WaitForSecondsRealtime(sec); p.Refresh(); f = Time.frameCount - f;
            log($"cpu: {(p.TotalProcessorTime.TotalMilliseconds - a) / f:0.00} ms a frame over {f} frames; {UnityEngine.Object.FindObjectsOfType<ParticleSystem>().Sum(x => x.particleCount)} grains; {Sparks.Report()}; {Rest.Report().Split(',')[0]}");
        }
        // "sounds <s>": every channel FMOD has open, by group, with how it is stored and how loud it is; then what the mixer spends where
        internal static object Out(object on, string what, int nth, params object[] more) { var m = on.GetType().GetMethods().Where(x => x.Name == what && x.GetParameters().Count(q => !q.IsOut) == more.Length).OrderBy(x => -x.GetParameters().Length).First(); int k = 0; var a = m.GetParameters().Select(q => q.IsOut ? null : more[k++]).ToArray(); m.Invoke(on, a); return a[nth]; }
        public static void Sounds(Action<string> log, bool all = false, float quiet = -1)
        {
            if (quiet >= 0) { var c0 = Type.GetType("FMODUnity.RuntimeManager, FMODUnity", true).GetProperty("CoreSystem").GetValue(null); var a = new[] { Activator.CreateInstance(c0.GetType().Assembly.GetType("FMOD.ADVANCEDSETTINGS")) }; var r1 = c0.GetType().GetMethod("getAdvancedSettings").Invoke(c0, a); var v = a[0].GetType().GetField("vol0virtualvol"); log($"sounds: asleep below {v.GetValue(a[0])} ({r1})"); v.SetValue(a[0], quiet); log($"sounds: now below {quiet}: {c0.GetType().GetMethod("setAdvancedSettings").Invoke(c0, a)}"); return; }
            try
            {
                var run = Type.GetType("FMODUnity.RuntimeManager, FMODUnity", true); object core = run.GetProperty("CoreSystem").GetValue(null), use = Out(core, "getCPUUsage", 0); float F(string f) => (float)use.GetType().GetField(f).GetValue(use);
                log($"sounds: of one core: mixer {F("dsp"):0.0} %, stream {F("stream"):0.0} %, update {F("update"):0.0} %; {Out(core, "getSoftwareFormat", 0)} Hz {Out(core, "getSoftwareFormat", 1)}, buffer {Out(core, "getDSPBufferSize", 0)} x {Out(core, "getDSPBufferSize", 1)}, at most {Out(core, "getSoftwareChannels", 0)} real");
                int seen = 0, ghosts = 0; var dsps = new System.Collections.Generic.Dictionary<string, (int n, int off)>();
                void Units(object x) { int n = (int)Out(x, "getNumDSPs", 0); for (int i = 0; i < n; i++) { var d = Out(x, "getDSP", 1, i); string s = (string)Out(d, "getInfo", 0) ?? "?"; bool off = (bool)Out(d, "getBypass", 0); dsps.TryGetValue(s, out var o); dsps[s] = (o.n + 1, o.off + (off ? 1 : 0)); } }
                void Group(object g, string path)
                {
                    Units(g); int n = (int)Out(g, "getNumChannels", 0); for (int i = 0; i < n; i++)
                    {
                        var c = Out(g, "getChannel", 1, i); seen++; Units(c); bool ghost = (bool)Out(c, "isVirtual", 0); if (ghost) ghosts++; var s = Out(c, "getCurrentSound", 0); if ((bool)s.GetType().GetMethod("hasHandle").Invoke(s, null) == false) { if (!ghost) log($"sounds:   {path}: made on the spot"); continue; }
                        if (ghost && !all) continue; var pcm = Enum.Parse(core.GetType().Assembly.GetType("FMOD.TIMEUNIT"), "PCM");
                        log($"sounds:   {Out(s, "getName", 0, 200)} in {path}: {Out(s, "getFormat", 0)} {Out(s, "getFormat", 1)} x{Out(s, "getFormat", 2)}, {Convert.ToSingle(Out(c, "getFrequency", 0)):0} Hz, {(ghost ? "ASLEEP" : "worked out")}, heard {Out(c, "getAudibility", 0):0.000000}, at {Out(c, "getPosition", 0, pcm)} of {Out(s, "getLength", 0, pcm)}, {(Out(s, "getMode", 0).ToString().Contains("STREAM") ? "stream" : "memory")}, clock {Out(c, "getDSPClock", 1)}");
                    }
                    n = (int)Out(g, "getNumGroups", 0); for (int i = 0; i < n; i++) { var k = Out(g, "getGroup", 1, i); Group(k, path + "/" + Out(k, "getName", 0, 60)); }
                }
                Group(Out(core, "getMasterChannelGroup", 0), ""); log($"sounds: {seen} channels, {ghosts} of them silent and not worked out; units: " + string.Join(", ", dsps.OrderByDescending(x => x.Value.n).Select(x => $"{x.Value.n} {x.Key}{(x.Value.off > 0 ? $" ({x.Value.off} off)" : "")}")));
            }
            catch (Exception e) { log("sounds: FAIL " + (e.InnerException ?? e)); }
        }
        // "heavy <s>": what is drawn now with the most points; a joined or shared mesh counts with the part this thing draws
        public static void Heavy(Action<string> log)
        {
            var hid = new System.Collections.Generic.HashSet<Renderer>(Hide.Now()); var all = new System.Collections.Generic.List<(long p, long t, Renderer r, Mesh m)>();
            foreach (var r in Resources.FindObjectsOfTypeAll<Renderer>())      // also our own stand-ins (DontSave), which FindObjectsOfType leaves out
            {
                if (!r.gameObject.scene.IsValid() || !r.gameObject.activeInHierarchy || !r.isVisible || !r.enabled || hid.Contains(r) || r.forceRenderingOff || r.renderingLayerMask == 0) continue; Mesh m = r is SkinnedMeshRenderer s ? s.sharedMesh : r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null; if (m == null) continue; long p = 0, tr = 0; int at = r is MeshRenderer q && r.isPartOfStaticBatch ? q.subMeshStartIndex : 0;
                int parts = r.isPartOfStaticBatch ? r.sharedMaterials.Length : m.subMeshCount; for (int i = at; i < Math.Min(m.subMeshCount, at + parts); i++) { var d = m.GetSubMesh(i); p += d.vertexCount; tr += d.indexCount / 3; } all.Add((p, tr, r, m));
            }
            log($"heavy: {all.Count} things drawn, {all.Sum(x => x.p) / 1000}k points, {all.Sum(x => x.t) / 1000}k triangles");
            var eye = Camera.main == null ? Vector3.zero : Camera.main.transform.position; foreach (var g in all.GroupBy(x => { float d = Mathf.Sqrt(x.r.bounds.SqrDistance(eye)); return d < 5 ? 0 : d < 15 ? 5 : d < 30 ? 15 : d < 50 ? 30 : d < 80 ? 50 : d < 120 ? 80 : 120; }).OrderBy(g => g.Key)) log($"heavy: from {g.Key} m: {g.Count()} things, {g.Sum(x => x.p) / 1000}k points, {g.Sum(x => x.t) / 1000}k triangles");
            foreach (var g in all.GroupBy(x => (x.m, x.r.sharedMaterial)).OrderByDescending(g => g.Sum(x => x.t)).Take(14))
            {
                var x = g.OrderByDescending(y => y.t).First(); string path = x.r.name; for (var u = x.r.transform.parent; u != null; u = u.parent) path = u.name + "/" + path; var c = Camera.main; float far = c == null ? 0 : Mathf.Sqrt(x.r.bounds.SqrDistance(c.transform.position));
                log($"heavy: {g.Count()}x {x.t / 1000.0:0.0}k triangles, {x.p / 1000.0:0.0}k points, {path}, mesh {x.m.name} ({x.m.vertexCount} points, {x.m.subMeshCount} parts){(x.r.isPartOfStaticBatch ? ", joined" : "")}, {far:0} m away, size {x.r.bounds.size}, layer {x.r.gameObject.layer}, {x.r.GetType().Name}, {(x.r.sharedMaterial == null ? "-" : x.r.sharedMaterial.shader.name)}, group {(x.r.GetComponentInParent<LODGroup>() != null ? "LOD" : "-")}");
            }
        }
        // "grains <s>": the particle clouds with the most grains
        public static void Grains(Action<string> log)
        {
            var hid = new System.Collections.Generic.HashSet<Renderer>(Hide.Now()); foreach (var p in UnityEngine.Object.FindObjectsOfType<ParticleSystem>().OrderByDescending(p => p.particleCount).Take(12))
            {
                var m = p.main; var r = p.GetComponent<ParticleSystemRenderer>(); string path = p.name; for (var x = p.transform.parent; x != null; x = x.parent) path = x.name + "/" + path; float far = Camera.main == null ? 0 : Vector3.Distance(Camera.main.transform.position, p.transform.position);
                log($"grains: {p.particleCount} of {m.maxParticles}, {path}, {far:0} m away, {(r.isVisible ? "SEEN" : "unseen")}{(hid.Contains(r) ? " hidden by us" : "")}{(r.enabled ? "" : " not drawn")}, culling {m.cullingMode}, loop {m.loop}, life {m.startLifetime.constantMax}, rate {p.emission.rateOverTime.constantMax}, {m.simulationSpace}, speed {m.simulationSpeed}, collision {p.collision.enabled}, trails {p.trails.enabled}, noise {p.noise.enabled}, lights {p.lights.enabled}, sub {p.subEmitters.enabled}, sorted {r.sortMode}, {r.renderMode}, {(r.sharedMaterial == null ? "-" : r.sharedMaterial.shader.name)}");
            }
        }
        // "census <s>": how much is going on in the level, to see what a cutscene leaves behind
        public static string Census()
        {
            var an = UnityEngine.Object.FindObjectsOfType<Animator>().Where(a => a.isActiveAndEnabled && a.runtimeAnimatorController != null).ToArray(); var skin = UnityEngine.Object.FindObjectsOfType<SkinnedMeshRenderer>().Where(r => r.enabled).ToArray(); var parts = UnityEngine.Object.FindObjectsOfType<ParticleSystem>(); var all = UnityEngine.Object.FindObjectsOfType<Renderer>();
            var dir = UnityEngine.Object.FindObjectsOfType<UnityEngine.Playables.PlayableDirector>().Where(d => d.state == UnityEngine.Playables.PlayState.Playing).ToArray(); var body = UnityEngine.Object.FindObjectsOfType<Rigidbody>(); var film = UnityEngine.Object.FindObjectsOfType<UnityEngine.Video.VideoPlayer>().Where(v => v.isPlaying).ToArray();
            return $"census: animators {an.Length} (seen {an.Count(a => a.GetComponentsInChildren<Renderer>().Any(r => r.isVisible))}), skins {skin.Length} (seen {skin.Count(r => r.isVisible)}, unseen but worked out {skin.Count(r => r.updateWhenOffscreen && !r.isVisible)}), clouds {parts.Length} ({parts.Sum(p => p.particleCount)} grains), things {all.Length} (seen {all.Count(r => r.isVisible)}), bodies {body.Length} (awake {body.Count(b => !b.IsSleeping())}), cloths {UnityEngine.Object.FindObjectsOfType<Cloth>().Length}, "
                + $"timelines [{string.Join(", ", dir.Select(d => $"{d.name} {d.time:0}/{d.duration:0} s"))}], videos [{string.Join(", ", film.Select(v => v.name + " " + v.width + "x" + v.height))}], sounds {UnityEngine.Object.FindObjectsOfType<MonoBehaviour>().Count(m => m.GetType().Name == "StudioEventEmitter")}; {Rest.Report()}; kinds: {string.Join(", ", an.GroupBy(a => (a.transform.parent != null ? a.transform.parent.name + "/" : "") + System.Text.RegularExpressions.Regex.Replace(a.name, @"[ (]*\d*\)?$", "") + " " + a.cullingMode + " " + a.runtimeAnimatorController.name + (a.GetComponentsInChildren<Renderer>().Any(r => r.isVisible) ? " SEEN" : "")).OrderByDescending(g => g.Count()).Take(14).Select(g => g.Count() + "x " + g.Key))}";
        }
        // "moving <s> [off|on]": the collision shapes that move, by what moves them, and what the physics step has to do; off and on: those shapes left out, to see their price in "PhysicsFixedUpdate"
        static Collider[] s_Moving = new Collider[0];
        public static System.Collections.IEnumerator Moving(string how, Action<string> log)
        {
            if (how == "far" || how == "triggers" || how == "touching") { var at = Camera.main.transform.position; s_Moving = UnityEngine.Object.FindObjectsOfType<Collider>().Where(c => c.enabled && c.attachedRigidbody == null && (how == "far" ? c.bounds.SqrDistance(at) > 625 : how == "triggers" ? c.isTrigger : c.isTrigger && c.bounds.SqrDistance(at) < 4)).ToArray(); if (how == "touching") foreach (var c in s_Moving) log($"moving: near trigger {c.name}, {c.transform.root.name}, {c.bounds.size}, {string.Join(" ", c.GetComponents<MonoBehaviour>().Select(b => b.GetType().Name))}"); how = "off"; }
            if (how != "") { foreach (var c in s_Moving) if (c != null) c.enabled = how == "on"; log($"moving: {s_Moving.Length} shapes {how}"); yield break; }
            var all = UnityEngine.Object.FindObjectsOfType<Collider>().Where(c => c.enabled).ToArray(); var was = all.Select(c => c.transform.localToWorldMatrix).ToArray(); var times = new int[all.Length];
            for (int k = 0; k < 20; k++) { yield return new WaitForFixedUpdate(); for (int i = 0; i < all.Length; i++) if (all[i] != null) { var m = all[i].transform.localToWorldMatrix; if (m != was[i]) { times[i]++; was[i] = m; } } }
            s_Moving = all.Where((c, i) => c != null && times[i] > 0 && c.GetComponentInParent<Camera>() == null && c.gameObject.layer != LayerMask.NameToLayer("Player") && !c.transform.root.name.Contains("Player")).ToArray(); var body = UnityEngine.Object.FindObjectsOfType<Rigidbody>();
            log($"moving: {all.Length} shapes, {times.Count(t => t > 0)} move; {body.Length} bodies, {body.Count(b => !b.isKinematic)} free, {body.Count(b => !b.IsSleeping())} awake; own sync {Physics.autoSyncTransforms}; animators in step with physics {UnityEngine.Object.FindObjectsOfType<Animator>().Count(x => x.isActiveAndEnabled && x.updateMode == AnimatorUpdateMode.AnimatePhysics)}");
            foreach (var g in all.Where((c, i) => c != null && times[i] > 0).GroupBy(c => $"{c.GetType().Name}{(c is MeshCollider m ? m.convex ? " convex" : " open, " + (m.sharedMesh != null ? m.sharedMesh.name : "-") : "")}{(c.isTrigger ? " trigger" : "")}, {(c.attachedRigidbody == null ? "NO body" : c.attachedRigidbody.isKinematic ? "kinematic" : "free")}, layer {c.gameObject.layer}, {c.transform.root.name}").OrderByDescending(g => g.Count()).Take(40)) log($"moving: {g.Count()}x {g.Key}: {string.Join(", ", g.Take(3).Select(c => c.name + " " + c.bounds.size))}");
            foreach (var b in body.Where(b => !b.isKinematic && !b.IsSleeping()).Take(12)) log($"moving: awake {b.name}, {b.GetComponentsInChildren<Collider>().Length} shapes, speed {b.velocity.magnitude:0.00}, layer {b.gameObject.layer}");
        }
        // "alike <s>": what is drawn here, and how few draws it would be if still things of one material were joined per square of so many metres
        // "bent <s>": the characters being bent, the biggest first, and those nobody sees
        public static void Bent(Action<string> log)
        {
            var hid = new System.Collections.Generic.HashSet<Renderer>(Hide.Now()); var eye = Camera.main == null ? Vector3.zero : Camera.main.transform.position; var all = Resources.FindObjectsOfTypeAll<SkinnedMeshRenderer>().Where(r => r.gameObject.scene.IsValid() && r.gameObject.activeInHierarchy && r.enabled && r.sharedMesh != null).ToArray();
            string Kind(SkinnedMeshRenderer r) => !r.isVisible ? r.updateWhenOffscreen ? "unseen, still bent" : "unseen" : r.forceRenderingOff || hid.Contains(r) || r.renderingLayerMask == 0 ? "hidden by us" : "seen"; log("bent: " + string.Join(", ", all.GroupBy(Kind).Select(g => $"{g.Key} {g.Count()} ({g.Sum(r => r.sharedMesh.vertexCount) / 1000.0:0.0}k points, {g.Sum(r => (long)r.sharedMesh.vertexCount * r.sharedMesh.GetVertexBufferStride(0)) / 1024} KB)")));
            foreach (var r in all.Where(r => Kind(r) != "unseen").OrderByDescending(r => r.sharedMesh.vertexCount).Take(24)) log($"bent: {r.sharedMesh.vertexCount} points, {r.sharedMesh.blendShapeCount} shapes, {r.bones.Length} bones, {r.quality}, {Mathf.Sqrt(r.bounds.SqrDistance(eye)):0} m, size {r.bounds.size.magnitude:0.0}, {Kind(r)}, {r.transform.root.name}/{r.name}");
        }
        // "dead <s>": of the characters being bent, those whose bones and shapes didn't change at all in 4 s
        public static System.Collections.IEnumerator Dead(Action<string> log)
        {
            var all = UnityEngine.Object.FindObjectsOfType<SkinnedMeshRenderer>().Where(r => r.isVisible && r.enabled && r.sharedMesh != null).ToArray(); var bones = all.Select(r => r.bones.Where(b => b != null).ToArray()).ToArray(); var was = all.Select((r, i) => bones[i].Select(b => b.localToWorldMatrix).ToArray()).ToArray(); var root = all.Select(r => r.transform.localToWorldMatrix).ToArray(); var moved = new bool[all.Length]; var together = new bool[all.Length]; var shapes = all.Select(r => Enumerable.Range(0, r.sharedMesh.blendShapeCount).Select(r.GetBlendShapeWeight).ToArray()).ToArray();
            for (int k = 0; k < 40; k++) { yield return new WaitForSeconds(.1f); for (int i = 0; i < all.Length; i++) if (!moved[i] && all[i] != null) { for (int j = 0; j < bones[i].Length && !moved[i]; j++) if (bones[i][j] == null || bones[i][j].localToWorldMatrix != was[i][j]) moved[i] = true; for (int j = 0; j < shapes[i].Length; j++) if (all[i].GetBlendShapeWeight(j) != shapes[i][j]) moved[i] = true; if (all[i].transform.localToWorldMatrix != root[i]) moved[i] = true; } }
            log($"dead: {all.Length} seen, {all.Sum(r => r.sharedMesh.vertexCount) / 1000.0:0.0}k points; never moved: {moved.Count(m => !m)}, {all.Where((r, i) => !moved[i]).Sum(r => r.sharedMesh.vertexCount) / 1000.0:0.0}k points");
            foreach (var g in all.Select((r, i) => (r, i)).Where(x => x.r != null).GroupBy(x => { var a = x.r.GetComponentInParent<Animator>(); return (moved[x.i], x.r.sharedMesh.name, a == null ? "no animator" : !a.isActiveAndEnabled ? "animator off" : a.runtimeAnimatorController == null ? "animator without a plan" : "animator on"); }).OrderByDescending(g => g.Sum(x => x.r.sharedMesh.vertexCount))) log($"dead: {(g.Key.Item1 ? "moves" : "STILL")} {g.Count()}x {g.Key.Item2}, {g.Sum(x => x.r.sharedMesh.vertexCount)} points, {g.Key.Item3}, {g.Min(x => Vector3.Distance(x.r.bounds.center, Camera.main.transform.position)):0} m and more: {g.First().r.transform.root.name}");
        }
        // pair "extra": without the things that joining would take away as draws of their own (their picture is missing too: this only shows the most it can bring)
        static Renderer[] s_Extra = new Renderer[0]; public static string Extra(bool off) { foreach (var r in s_Extra) if (r != null) r.forceRenderingOff = off; return s_Extra.Length + " things"; }
        public static void Alike(Action<string> log)
        {
            var seen = UnityEngine.Object.FindObjectsOfType<Renderer>().Where(r => r.isVisible && r.enabled && !r.forceRenderingOff).ToArray(); var b = new MaterialPropertyBlock();
            string Why(Renderer r) { if (!(r is MeshRenderer)) return r.GetType().Name; var f = r.GetComponent<MeshFilter>(); if (f == null || f.sharedMesh == null) return "no mesh"; if (r.HasPropertyBlock()) return "own values"; if (r.sharedMaterials.Any(m => m == null)) return "no material"; if (r.isPartOfStaticBatch) return "joined"; for (var t = r.transform; t != null; t = t.parent) if (t.GetComponent<Animator>() || t.GetComponent<Rigidbody>() || t.GetComponent<MonoBehaviour>()) return "may move"; return "loose"; }
            var why = seen.ToDictionary(r => r, Why); log($"alike: {seen.Length} things, {seen.Sum(r => r.sharedMaterials.Length)} draws at least: " + string.Join(", ", why.GroupBy(x => x.Value).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()} ({g.Sum(x => x.Key.sharedMaterials.Length)})")));
            foreach (var kinds in new[] { new[] { "joined" }, new[] { "joined", "loose" } }) foreach (float cell in new[] { 24f, 48f, 96f })
            {
                var l = seen.Where(r => kinds.Contains(why[r])).SelectMany(r => r.sharedMaterials.Select(m => (r, m))).ToArray(); int n = l.GroupBy(x => { var c = x.r.bounds.center; return (x.m, x.r.gameObject.layer, x.r.lightmapIndex, x.r.sortingOrder, Mathf.FloorToInt(c.x / cell), Mathf.FloorToInt(c.z / cell)); }).Count();
                log($"alike: {string.Join(" and ", kinds)}, squares of {cell} m: {l.Length} -> {n} draws; see-through ones {l.Count(x => x.m.renderQueue > 2500)}");
            }
            s_Extra = seen.Where(r => why[r] == "joined" || why[r] == "loose").Where(r => r.sharedMaterials.Length == 1).GroupBy(r => { var c = r.bounds.center; return (r.sharedMaterial, r.gameObject.layer, Mathf.FloorToInt(c.x / 24), Mathf.FloorToInt(c.z / 24)); }).SelectMany(g => g.OrderByDescending(r => r.bounds.size.sqrMagnitude).Skip(1)).ToArray();
            foreach (var g in seen.SelectMany(r => r.sharedMaterials.Where(m => m != null).Select(m => (r, m))).GroupBy(x => x.m).OrderByDescending(g => g.Count()).Take(16)) log($"alike: {g.Count()}x {g.Key.name}, {g.Key.shader.name}, queue {g.Key.renderQueue}, {string.Join(" ", g.GroupBy(x => why[x.r]).Select(x => $"{x.Key} {x.Count()}"))}: {string.Join(", ", g.Select(x => x.r.name).Distinct().Take(4))}");
        }
        // "clouds <s> <part of a name>": what a particle cloud is made of
        public static void Clouds(string name, Action<string> log)
        {
            foreach (var r in UnityEngine.Object.FindObjectsOfType<ParticleSystemRenderer>().Where(r => r.name.Contains(name)))
            {
                var p = r.GetComponent<ParticleSystem>(); var all = new ParticleSystem.Particle[p.particleCount]; int n = p.GetParticles(all); var m = r.sharedMaterial; var cam = Camera.main; float sum = 0, half = Mathf.Tan(cam.fieldOfView / 2 * Mathf.Deg2Rad);
                foreach (var q in all) { var at = p.main.simulationSpace == ParticleSystemSimulationSpace.World ? q.position : p.transform.TransformPoint(q.position); float far = Vector3.Dot(at - cam.transform.position, cam.transform.forward); if (far > 0) { float tall = q.GetCurrentSize(p) / (2 * far * half); sum += tall * tall / cam.aspect; } }
                log($"cloud: {r.name}: {n} particles, size {(n > 0 ? all.Take(n).Min(q => q.GetCurrentSize(p)) : 0):0.0} to {(n > 0 ? all.Take(n).Max(q => q.GetCurrentSize(p)) : 0):0.0} m, alpha {(n > 0 ? all.Take(n).Min(q => (int)q.GetCurrentColor(p).a) : 0)} to {(n > 0 ? all.Take(n).Max(q => (int)q.GetCurrentColor(p).a) : 0)} of 255, colour {(n > 0 ? all[0].GetCurrentColor(p) : default)}, about {sum:0.0} screens at most, {r.renderMode}, sorting {r.sortMode}, shape {p.shape.shapeType} {p.shape.scale}, lifetime {p.main.startLifetime.constantMax}, rate {p.emission.rateOverTime.constantMax}, space {p.main.simulationSpace}, box {r.bounds.size}");
                var sh = m.shader; log($"cloud's material: {m.name}, {sh.name}, queue {m.renderQueue}, words {string.Join(" ", m.shaderKeywords)}; {string.Join(", ", Enumerable.Range(0, sh.GetPropertyCount()).Select(i => { var k = sh.GetPropertyName(i); switch (sh.GetPropertyType(i)) { case UnityEngine.Rendering.ShaderPropertyType.Texture: var t = m.GetTexture(k); return t == null ? k + "=none" : $"{k}={t.name} {t.width}x{t.height}"; case UnityEngine.Rendering.ShaderPropertyType.Color: return $"{k}={m.GetColor(k)}"; case UnityEngine.Rendering.ShaderPropertyType.Vector: return $"{k}={m.GetVector(k)}"; default: return $"{k}={m.GetFloat(k)}"; } }))}");
            }
        }
        public static void Sky(Action<string> log)
        {
            foreach (var g in Resources.FindObjectsOfTypeAll<Renderer>().Where(r => r.gameObject.layer == 28).GroupBy(r => $"{(r.sharedMaterial == null ? "-" : r.sharedMaterial.shader.name)}, {(r.gameObject.scene.IsValid() ? "in the level" : "PREFAB")}, {(r.enabled && r.gameObject.activeInHierarchy ? "on" : "off")}")) log($"sky thing: {g.Count()}x {g.Key}: {string.Join(", ", g.Take(3).Select(r => r.name))}");
            var t = Shader.GetGlobalTexture("_SkyboxCameraColor") as RenderTexture; if (t == null) { log("sky picture: none"); return; }
            var old = RenderTexture.active; RenderTexture.active = t; var c = new Texture2D(t.width, t.height, TextureFormat.RGBAFloat, false); c.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0); RenderTexture.active = old; var p = c.GetPixels(); UnityEngine.Object.Destroy(c);
            log($"sky picture: {t.width}x{t.height} {t.graphicsFormat}, brightest {p.Max(x => x.maxColorComponent):0.000}, darkest {p.Min(x => Mathf.Min(x.r, x.g, x.b)):0.000}, over 1: {p.Count(x => x.maxColorComponent > 1.001f)}, alpha 0: {p.Count(x => x.a <= 0)}, between: {p.Count(x => x.a > 0 && x.a < .999f)}, over 1: {p.Count(x => x.a > 1.001f)} of {p.Length}");
        }
    }
}
