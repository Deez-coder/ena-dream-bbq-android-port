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
