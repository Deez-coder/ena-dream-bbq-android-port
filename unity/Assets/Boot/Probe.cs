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
        static object Out(object on, string what, int nth, params object[] more) { var m = on.GetType().GetMethods().Where(x => x.Name == what && x.GetParameters().Count(q => !q.IsOut) == more.Length).OrderBy(x => -x.GetParameters().Length).First(); int k = 0; var a = m.GetParameters().Select(q => q.IsOut ? null : more[k++]).ToArray(); m.Invoke(on, a); return a[nth]; }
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
