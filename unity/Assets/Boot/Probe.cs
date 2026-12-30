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
            var names = new[] { "Draw Calls Count", "SetPass Calls Count", "Vertices Count", "Shadow Casters Count", "Render Textures Count", "Vertex Buffer Upload In Frame Bytes", "Index Buffer Upload In Frame Bytes" }; var r = names.Select(k => Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, k)).ToArray();
            var all = new System.Collections.Generic.List<double[]>(); float t0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t0 < sec) { yield return null; all.Add(new[] { Time.realtimeSinceStartup - t0, Time.unscaledDeltaTime * 1000.0, Diary.Gpu }.Concat(r.Select(x => x.Valid ? (double)x.LastValue : -1)).ToArray()); }
            string Row(double[] v) => $"{v[0]:0.00} s: frame {v[1]:0.0}, chip {v[2]:0.00} ms; draws {v[3]}, passes {v[4]}, points {v[5] / 1000:0}k, casters {v[6]}, pictures {v[7]}, sent {v[8] / 1024:0}+{v[9] / 1024:0} KB";
            foreach (var g in all.GroupBy(v => (int)v[0])) { var s = Enumerable.Range(0, 10).Select(i => g.Average(v => v[i])).ToArray(); log($"spikes, second {g.Key}: chip {s[2]:0.00} most {g.Max(v => v[2]):0.00} ms, draws {g.Min(v => v[3])}-{g.Max(v => v[3])}, points {g.Min(v => v[5]) / 1000:0}-{g.Max(v => v[5]) / 1000:0}k, sent {s[8] / 1024:0}+{s[9] / 1024:0} KB"); }
            foreach (var v in all.OrderByDescending(v => v[2]).Take(8)) log("spike at " + Row(v)); foreach (var x in r) x.Dispose();
        }
        // "cpu <s> <seconds>": what all threads of the program together work in a frame
        public static System.Collections.IEnumerator Cpu(float sec, Action<string> log)
        {
            var p = System.Diagnostics.Process.GetCurrentProcess(); double a = p.TotalProcessorTime.TotalMilliseconds; int f = Time.frameCount; yield return new WaitForSecondsRealtime(sec); p.Refresh(); f = Time.frameCount - f;
            log($"cpu: {(p.TotalProcessorTime.TotalMilliseconds - a) / f:0.00} ms a frame over {f} frames; {UnityEngine.Object.FindObjectsOfType<ParticleSystem>().Sum(x => x.particleCount)} grains; {Sparks.Report()}; {Rest.Report().Split(',')[0]}");
        }
        // "heavy <s>": what is drawn now with the most points; a joined or shared mesh counts with the part this thing draws
        public static void Heavy(Action<string> log)
        {
            var hid = new System.Collections.Generic.HashSet<Renderer>(Hide.Now()); var all = new System.Collections.Generic.List<(long p, long t, Renderer r, Mesh m)>();
            foreach (var r in UnityEngine.Object.FindObjectsOfType<Renderer>())
            {
                if (!r.isVisible || !r.enabled || hid.Contains(r) || r.forceRenderingOff || r.renderingLayerMask == 0) continue; Mesh m = r is SkinnedMeshRenderer s ? s.sharedMesh : r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null; if (m == null) continue; long p = 0, tr = 0; int at = r is MeshRenderer q && r.isPartOfStaticBatch ? q.subMeshStartIndex : 0;
                int parts = r.isPartOfStaticBatch ? r.sharedMaterials.Length : m.subMeshCount; for (int i = at; i < Math.Min(m.subMeshCount, at + parts); i++) { var d = m.GetSubMesh(i); p += d.vertexCount; tr += d.indexCount / 3; } all.Add((p, tr, r, m));
            }
            log($"heavy: {all.Count} things drawn, {all.Sum(x => x.p) / 1000}k points, {all.Sum(x => x.t) / 1000}k triangles");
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
