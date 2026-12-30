using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace EnaPort
{
    // Test line "cost <s> <3D scale, 1 = full> <fps limit>": hides one kind of visible thing after another (all that share a shader) and says how much of the graphics chip's time that saves here.
    // Each kind is timed between two pictures with everything, twice over, because phones change their clocks. A scale over 1 keeps a fast chip busy, so that it stays at its highest clock. GPL-3.0-or-later.
    public static class Cost
    {
        static double s_Sum; static int s_Count;
        static IEnumerator Time_(float settle, float sec)
        {
            yield return new WaitForSecondsRealtime(settle); s_Sum = 0; s_Count = 0; float t0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t0 < sec) { yield return null; double g = Diary.Gpu > 0 ? Diary.Gpu : Application.isMobilePlatform ? 0 : Time.unscaledDeltaTime * 1000; if (g > 0) { s_Sum += g; s_Count++; } }      // the PC player has no chip times: whole frames there, which mean the same once the chip is the limit (big window, high scale)
        }
        static float Got => s_Count > 0 ? (float)(s_Sum / s_Count) : 0;
        static float Middle(List<float> l) { l.Sort(); return l.Count == 0 ? 0 : l.Count % 2 == 1 ? l[l.Count / 2] : (l[l.Count / 2 - 1] + l[l.Count / 2]) / 2; }
        static string Kind(Renderer r) { var m = r.sharedMaterial; return m == null ? "no material" : m.shader.name; }

        // the same view with parts of our savings switched off, in turns
        public static IEnumerator OldNew(float scale, int fps, Action<string> log)
        {
            var rp = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline; float was = rp.renderScale, clock = Time.timeScale; int limit = Application.targetFrameRate; rp.renderScale = scale; Application.targetFrameRate = fps; Time.timeScale = 0; yield return new WaitForSecondsRealtime(1);
            string[] names = { "as in build 3", "with the mist as before", "all new" }, backs = { "domes", "mist", "" }; var got = names.Select(_ => new List<float>()).ToArray();
            for (int round = 0; round < 6; round++) for (int k = 0; k < 3; k++) { int w = round % 2 == 0 ? k : 2 - k; Screens.Back = backs[w]; yield return Time_(.4f, .8f); got[w].Add(Got); }
            for (int w = 0; w < 3; w++) { var all = string.Join(" ", got[w].Select(x => x.ToString("0.0"))); log($"ab: {names[w]}: {Middle(got[w]):0.00} ms ({all}), 3D at {scale}, {Diary.Where()}"); }
            rp.renderScale = was; Application.targetFrameRate = limit; Time.timeScale = clock; Speed.Picture(); log("ab: done"); Screens.Back = "";
        }

        // Test line "parts <s> <3D scale> <fps limit>": what the full-screen steps cost, one at a time. First with all things of the level hidden (the steps alone), then our newest savings with everything shown.
        // Like Run: each between two pictures with all steps, twice over, the second time backwards. "one stop more" and "one picture more" are the measure: what a full-size store and load, and a full-size picture, cost on this chip.
        sealed class Stop : ScriptableRenderPass      // changes the target in mid-frame, between the solid things and the sky (nothing else stops there while the depth copy comes later), to a tiny picture or a full-size one, and draws nothing there but its clear
        {
            public bool Big; static readonly int s_At = Shader.PropertyToID("_EnaStop"); public Stop() { renderPassEvent = (RenderPassEvent)310; }
            public override void Configure(CommandBuffer cmd, RenderTextureDescriptor size) { cmd.GetTemporaryRT(s_At, Big ? size.width : 16, Big ? size.height : 16, 0, FilterMode.Point, UnityEngine.Experimental.Rendering.GraphicsFormat.B10G11R11_UFloatPack32); ConfigureTarget(s_At); ConfigureClear(ClearFlag.Color, Color.black); }
            public override void Execute(ScriptableRenderContext context, ref RenderingData data) { }
            public override void OnCameraCleanup(CommandBuffer cmd) => cmd.ReleaseTemporaryRT(s_At);
        }
        public static IEnumerator Parts(float scale, int fps, Action<string> log)
        {
            var rp = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline; float was = rp.renderScale, clock = Time.timeScale; int limit = Application.targetFrameRate; string back = Screens.Back; rp.renderScale = scale; Application.targetFrameRate = fps; Time.timeScale = 0; var cam = Camera.main; var more = cam.GetUniversalAdditionalCameraData();
            var gone = new HashSet<string>(); Action<ScriptableRenderContext, List<Camera>> leave = (c, l) => { if (gone.Count > 0) l.RemoveAll(m => gone.Contains(m.name)); };      // URP 12 draws the cameras of this very list; the game itself switches the hands' camera on again every frame
            Stop stop = null; Action<ScriptableRenderContext, Camera> add = (c, m) => { if (m == cam && stop != null) more.scriptableRenderer.EnqueuePass(stop); }; RenderPipelineManager.beginContextRendering += leave; RenderPipelineManager.beginCameraRendering += add;
            var calm = new GameObject("EnaPort cost volume").AddComponent<Volume>(); calm.isGlobal = true; calm.priority = 200000; calm.enabled = false; var p = ScriptableObject.CreateInstance<VolumeProfile>(); p.Add<Bloom>().intensity.Override(0); calm.sharedProfile = p; yield return new WaitForSecondsRealtime(1);
            var shows = UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.RawImage>().Where(i => i.name.EndsWith(" Output") && i.isActiveAndEnabled).ToArray(); void Show(string name, bool on) { foreach (var i in shows) if (i != null && i.name.StartsWith(name)) i.canvasRenderer.cull = !on; }
            void Camera_(string camera, string image, bool on) { if (on) gone.Remove(camera); else gone.Add(camera); Show(image, on); }
            var bare = new List<(string name, Action off, Action on)>
            {
                ("nothing changed", () => { }, () => { }),
                ("glow", () => calm.enabled = true, () => calm.enabled = false), ("glow and colours, against a plain copy", () => more.renderPostProcessing = false, () => more.renderPostProcessing = true),
                ("far sky", () => FarSky.Off = true, () => FarSky.Off = false), ("depth copy", () => Screens.NoCopies = true, () => Screens.NoCopies = false),
                ("hands: camera and laying over", () => Camera_("View Model Camera", "ViewModel", false), () => Camera_("View Model Camera", "ViewModel", true)), ("hands: laying over", () => Show("ViewModel", false), () => Show("ViewModel", true)),
                ("menu layer: camera and laying over", () => Camera_("Interface Camera", "UserInterface", false), () => Camera_("Interface Camera", "UserInterface", true)), ("menu layer: laying over", () => Show("UserInterface", false), () => Show("UserInterface", true)),
                ("touch buttons", () => Touch.Hidden = true, () => Touch.Hidden = false), ("the whole 3D camera", () => gone.Add(cam.name), () => gone.Remove(cam.name)),
                ("one stop more", () => stop = new Stop(), () => stop = null), ("one picture more", () => stop = new Stop { Big = true }, () => stop = null)
            };
            var full = new List<(string name, Action off, Action on)> { ("far sky straight in", () => Screens.Back = "far", () => Screens.Back = ""), ("depth copy after the sky", () => Screens.Back = "order", () => Screens.Back = ""), ("depth thrown away", () => Screens.Back = "store", () => Screens.Back = ""), ("depth thrown away, target set once", () => Screens.Back = "even", () => Screens.Back = "") };
            var stack = VolumeManager.instance.stack; var b = stack.GetComponent<Bloom>(); var v = stack.GetComponent<Vignette>();
            log($"parts: 3D at {scale}, {Screen.width}x{Screen.height}, limit {fps}, {SystemInfo.graphicsDeviceType}, {Diary.Where()}, copies: {Screens.Copies}, hiding: {Hide.Report()}, far sky: {FarSky.Last}, mist: {Mist.Last}, depth: {Screens.Depths}; glow {b.intensity.value} from {b.threshold.value}, fine {b.highQualityFiltering.value}, left out {b.skipIterations.value}; edge darkening {v.intensity.value}, grain {stack.GetComponent<FilmGrain>().intensity.value}, colour fringes {stack.GetComponent<ChromaticAberration>().intensity.value}, tone {stack.GetComponent<Tonemapping>().mode.value}; laid over: {string.Join(", ", shows.Select(i => i.name))}; things on the hands' layer: {UnityEngine.Object.FindObjectsOfType<Renderer>().Count(r => r.gameObject.layer == 31 && r.enabled)}, seen {UnityEngine.Object.FindObjectsOfType<Renderer>().Count(r => r.gameObject.layer == 31 && r.isVisible)}");
            var seen = UnityEngine.Object.FindObjectsOfType<Renderer>().Where(r => r.enabled && !r.forceRenderingOff).ToArray(); yield return Time_(.35f, .7f); log($"parts: everything {Got:0.00} ms");
            for (int part = 0; part < 2; part++)
            {
                if (part == 0) foreach (var r in seen) if (r != null) r.forceRenderingOff = true;
                var steps = part == 0 ? bare : full; var saved = steps.ToDictionary(s => s.name, s => new List<float>()); var whole = new List<float>();
                for (int round = 0; round < 2; round++)
                {
                    yield return Time_(.35f, .7f); float before = Got; whole.Add(before);
                    foreach (var s in round == 0 ? steps : steps.AsEnumerable().Reverse()) { s.off(); yield return Time_(.25f, .7f); float without = Got; s.on(); yield return Time_(.25f, .5f); float after = Got; saved[s.name].Add(without - (before + after) / 2); whole.Add(after); before = after; }
                }
                if (part == 0) foreach (var r in seen) if (r != null) r.forceRenderingOff = false;
                log($"parts: {(part == 0 ? "the steps alone" : "with everything")} {Middle(whole):0.00} ms (between {whole.Min():0.00} and {whole.Max():0.00})"); foreach (var s in steps) log($"parts: {(part == 0 ? "without " : "the old way of ")}{s.name}: {saved[s.name].Average():+0.00;-0.00;0.00} ms ({string.Join(" and ", saved[s.name].Select(x => x.ToString("+0.00;-0.00;0.00")))})");
            }
            RenderPipelineManager.beginContextRendering -= leave; RenderPipelineManager.beginCameraRendering -= add; UnityEngine.Object.Destroy(calm.gameObject); Screens.Back = back; rp.renderScale = was; Application.targetFrameRate = limit; Time.timeScale = clock; Speed.Picture(); log("parts: done");
        }

        public static IEnumerator Run(float scale, int fps, Action<string> log)
        {
            var rp = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline; float was = rp.renderScale, clock = Time.timeScale; int limit = Application.targetFrameRate; rp.renderScale = scale; Application.targetFrameRate = fps; Time.timeScale = 0; yield return new WaitForSecondsRealtime(1);
            // what is really in front of the main camera, not only "visible" to some camera
            var cam = Camera.main; var planes = GeometryUtility.CalculateFrustumPlanes(cam);
            var seen = UnityEngine.Object.FindObjectsOfType<Renderer>().Where(r => r.enabled && !r.forceRenderingOff && r.isVisible && (r.gameObject.layer == 28 || GeometryUtility.TestPlanesAABB(planes, r.bounds))).ToArray();
            var kinds = seen.GroupBy(Kind).OrderBy(g => g.Key, StringComparer.Ordinal).ToList(); var saved = kinds.ToDictionary(g => g.Key, g => new List<float>()); var whole = new List<float>(); var bare = new List<float>();
            log($"cost: {seen.Length} things of {kinds.Count} kinds, 3D at {rp.renderScale}, {Screen.width}x{Screen.height}, {SystemInfo.graphicsDeviceType}, {Diary.Where()}, looks {cam.transform.eulerAngles}");
            foreach (var r in seen) { var m = r.sharedMaterial; if (m != null) log($"cost thing: {r.name} [{m.name}] {m.shader.name}, queue {m.renderQueue}, layer {r.gameObject.layer}, box {r.bounds.size}, {string.Join(" ", new[] { "_AltBlend", "_Opacity", "_SkySrc" }.Where(m.HasProperty).Select(p => p + "=" + m.GetFloat(p)))}{(m.IsKeywordEnabled("_ALPHACLIP") ? " clip" : "")}"); }
            for (int round = 0; round < 2; round++)
            {
                yield return Time_(.35f, .7f); float before = Got; whole.Add(before);
                foreach (var g in round == 0 ? kinds : kinds.AsEnumerable().Reverse())
                {
                    foreach (var r in g) if (r != null) r.forceRenderingOff = true; yield return Time_(.25f, .7f); float without = Got; foreach (var r in g) if (r != null) r.forceRenderingOff = false;
                    yield return Time_(.25f, .5f); float after = Got; saved[g.Key].Add((before + after) / 2 - without); whole.Add(after); before = after;
                }
                foreach (var r in seen) if (r != null) r.forceRenderingOff = true; yield return Time_(.35f, .7f); bare.Add(Got); foreach (var r in seen) if (r != null) r.forceRenderingOff = false;
            }
            float all = Middle(whole); log($"cost: everything {all:0.00} ms (between {whole.Min():0.00} and {whole.Max():0.00}), nothing of it {Middle(bare):0.00} ms");
            foreach (var g in kinds.OrderByDescending(g => saved[g.Key].Average())) { var s = saved[g.Key]; log($"cost: {s.Average():0.00} ms = {(all > 0 ? 100 * s.Average() / all : 0):0} % ({string.Join(" and ", s.Select(x => x.ToString("0.00")))}): {g.Count()}x {g.Key}: {string.Join(", ", g.Select(r => r.name).Distinct().Take(5))}"); }
            rp.renderScale = was; Application.targetFrameRate = limit; Time.timeScale = clock; Speed.Picture(); log("cost: done");
        }
    }
}
