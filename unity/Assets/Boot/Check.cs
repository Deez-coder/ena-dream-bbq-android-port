using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace EnaPort
{
    // The picture test (launcher, "Help"): in a level it leaves out one step of the picture after another and writes for each how fast that is and how the picture looks, about a minute in all. For phones we don't have:
    // it shows which step costs the most there, and which one spoils the colours. The small pictures lie together in logs/test-<date>.jpg, in the order of the log's lines, left to right, and go into the report. GPL-3.0-or-later.
    public static class Check
    {
        static string Asked => Application.platform == RuntimePlatform.WindowsPlayer ? Path.Combine(GameStart.Dir, "picture-test.txt") : Path.Combine(Application.persistentDataPath, "config", "picture-test.txt"); public static bool Running; public static float Step = 3;      // seconds per step; "tour <first place> <seconds>" is for quick tests
        // "tour": by itself through all places (Tour.cs), the usual one; "stutter": Stutter.cs; "quick": Quick.cs; "here": where the player stands, in their own game; "" = not asked for
        public static string Wanted() { try { if (!File.Exists(Asked)) return ""; var s = File.ReadAllText(Asked).Trim(); File.Delete(Asked); if (s == "here") return s; var w = s.Split(' '); if (w[0] == "quick") { Tour.Quickly = true; if (w.Length > 1) Quick.Seconds = float.Parse(w[1], System.Globalization.CultureInfo.InvariantCulture); if (w.Length > 2) Quick.Start = w[2]; if (w.Length > 3) Tour.Dice = int.Parse(w[3]); return "quick"; } if (w[0] == "stutter") { Tour.Stuttering = true; if (w.Length == 2) Stutter.Seconds = float.Parse(w[1], System.Globalization.CultureInfo.InvariantCulture); return "stutter"; } if (w.Length == 3) { Tour.From = int.Parse(w[1]); Step = float.Parse(w[2], System.Globalization.CultureInfo.InvariantCulture); } return "tour"; } catch (Exception) { return ""; } }

        static Text s_Text; static GameObject s_Ui; static Image s_Back;
        public static void Behind(bool black) { if (s_Back != null) s_Back.color = black ? Color.black : Color.clear; }      // black between two places; always there while testing, so that no touch reaches the game's menus
        public static void Say(string s)
        {
            if (s_Ui == null)
            {
                s_Ui = new GameObject("EnaPort test"); UnityEngine.Object.DontDestroyOnLoad(s_Ui); var c = s_Ui.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 32767; s_Ui.AddComponent<GraphicRaycaster>(); var b = new GameObject("back"); b.transform.SetParent(s_Ui.transform, false); s_Back = b.AddComponent<Image>(); s_Back.color = Color.clear; s_Back.canvasRenderer.cullTransparentMesh = true; var q = s_Back.rectTransform; q.anchorMin = Vector2.zero; q.anchorMax = Vector2.one; q.offsetMin = q.offsetMax = Vector2.zero; var g = new GameObject("text"); g.transform.SetParent(s_Ui.transform, false); s_Text = g.AddComponent<Text>();
                s_Text.font = Resources.GetBuiltinResource<Font>("Arial.ttf"); s_Text.fontSize = Screen.height / 24; s_Text.alignment = TextAnchor.UpperCenter; s_Text.raycastTarget = false; g.AddComponent<Outline>().effectDistance = Vector2.one * Screen.height / 360f; var r = s_Text.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = Vector2.zero; r.offsetMax = -Vector2.up * Screen.height / 30f;
            }
            s_Text.text = s; s_Back.raycastTarget = Touch.Locked;
        }

        // Looks into the 3D picture just before the last step (glow, colours), and into the table the colours come from.
        sealed class Look : ScriptableRenderPass
        {
            public RenderTexture Scene, Table; public bool Done; public Look() { renderPassEvent = (RenderPassEvent)549; }
            public override void Execute(ScriptableRenderContext context, ref RenderingData data)
            {
                if (Done) return; Done = true; var cmd = CommandBufferPool.Get("EnaPort look"); cmd.Blit(data.cameraData.renderer.cameraColorTarget, Scene); cmd.Blit(new RenderTargetIdentifier("_InternalGradingLut"), Table); cmd.SetRenderTarget(data.cameraData.renderer.cameraColorTarget, data.cameraData.renderer.cameraDepthTarget); context.ExecuteCommandBuffer(cmd); CommandBufferPool.Release(cmd);
            }
        }
        static Color[] Read(RenderTexture t)
        {
            var old = RenderTexture.active; RenderTexture.active = t; var c = new Texture2D(t.width, t.height, TextureFormat.RGBAFloat, false); c.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0); RenderTexture.active = old; var p = c.GetPixels(); UnityEngine.Object.Destroy(c); return p;
        }
        static string Numbers(Color[] p)
        {
            var v = p.SelectMany(c => new[] { c.r, c.g, c.b }).ToArray(); var ok = v.Where(x => !float.IsNaN(x) && !float.IsInfinity(x)).DefaultIfEmpty(0).OrderBy(x => x).ToArray(); return $"lowest {ok[0]:0.###}, middle {ok[ok.Length / 2]:0.###}, highest {ok[ok.Length - 1]:0.###}, no number {v.Count(float.IsNaN)}, endless {v.Count(float.IsInfinity)} of {v.Length}";
        }

        // where the player stands: waits until they stand still, then nothing they touch counts until it is done
        public static IEnumerator Run(Action<string> log)
        {
            Running = true; Say("Picture test: go on until you can walk around"); float walks = 0; var place = Vector3.zero; var turn = Quaternion.identity; while (walks < 5) { yield return null; var me = Camera.main; bool still = me != null && (me.transform.position - place).sqrMagnitude < .01f && Quaternion.Angle(me.transform.rotation, turn) < 4; if (me != null && !still) { place = me.transform.position; turn = me.transform.rotation; } if (Touch.Mode == "walk" && me != null) Say("Picture test: stand still where the game is slow or looks wrong"); walks = Touch.Mode == "walk" && still ? walks + Time.unscaledDeltaTime : 0; }
            Touch.Locked = Touch.Hidden = true; yield return Place(log, DateTime.Now.ToString("yyyyMMdd-HHmmss"), "Picture test", true); Touch.Locked = Touch.Hidden = false; Running = false;
            Say("Picture test finished.\nNow open the launcher, \"Help\", and share a report."); yield return new WaitForSecondsRealtime(10); UnityEngine.Object.Destroy(s_Ui);
        }

        // One place, camera as it stands now. all: every step; else the few that tell most, and every step after them if the picture looks wrong. file: logs/test-<file>.jpg
        public static IEnumerator Place(Action<string> log, string file, string title, bool all)
        {
            Diary.Stretch(", then the picture test"); var rp = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline; var cam = Camera.main; var more = cam.GetUniversalAdditionalCameraData(); bool hdr = rp.supportsHDR, post = more.renderPostProcessing; var grade = rp.colorGradingMode; int lut = rp.colorGradingLutSize;
            Volume calm = null; void Glow(bool on) { if (calm == null) { calm = new GameObject("EnaPort test volume").AddComponent<Volume>(); calm.isGlobal = true; calm.priority = 200000; var p = ScriptableObject.CreateInstance<VolumeProfile>(); p.Add<Bloom>().intensity.Override(0); calm.sharedProfile = p; } calm.enabled = !on; }
            var steps = new List<(string name, Action off, Action on)>
            {
                ("as it is", () => { }, () => { }), ("without glow", () => Glow(false), () => Glow(true)), ("simple colour table", () => rp.colorGradingMode = ColorGradingMode.LowDynamicRange, () => rp.colorGradingMode = grade),
                ("without HDR", () => rp.supportsHDR = false, () => rp.supportsHDR = hdr), ("without glow and colours", () => more.renderPostProcessing = false, () => more.renderPostProcessing = post), ("without the far sky", () => FarSky.Off = true, () => FarSky.Off = false),
                ("without copies", () => Screens.NoCopies = true, () => Screens.NoCopies = false), ("without extra passes", () => Renderers.Off(""), () => Renderers.Off("-")), ("without shadows", () => rp.shadowDistance = 0, Speed.Picture), ("3D at 50 %", () => rp.renderScale = .5f, Speed.Picture),
                ("all the old way", () => Screens.On = false, () => Screens.On = true), ("depth kept", () => Screens.Back = "store", () => Screens.Back = ""), ("sky and depth in the old order", () => Screens.Back = "order", () => Screens.Back = ""), ("far sky the old way", () => Screens.Back = "far", () => Screens.Back = ""), ("every pass the old way", () => Screens.Back = "even", () => Screens.Back = ""), ("as it is, again", () => { }, () => { })
            };
            if (Cores.Able) { bool spread = Cores.On; steps.Insert(steps.Count - 1, (spread ? "cores as Unity has them" : "small cores used too", () => Cores.Set(!spread), () => Cores.Set(spread))); }      // the other way than the player has it
            if (!all) { var few = new HashSet<string> { "as it is", "all the old way", "depth kept", "3D at 50 %", "cores as Unity has them", "small cores used too", "as it is, again" }; steps.RemoveAll(s => !few.Contains(s.name)); } Color[] first = null; bool odd = false; float most = 0, moving = 0;
            const int Across = 4, W = 480; int H = W * Screen.height / Screen.width, rows = (steps.Count + Across - 1) / Across; var sheet = new Texture2D(W * Across, H * rows, TextureFormat.RGB24, false); RenderTexture small = null; var timing = new FrameTiming[1];
            var look = new Look { Scene = new RenderTexture(64, 32, 0, RenderTextureFormat.ARGBFloat), Table = new RenderTexture(lut * lut, lut, 0, RenderTextureFormat.ARGBFloat) { filterMode = FilterMode.Point } }; Action<ScriptableRenderContext, Camera> add = (c, m) => { if (m == cam && !look.Done) m.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(look); };
            log($"picture test: {steps.Count} steps, test-{file}.jpg, {Speed.Look()}, warmth {Speed.HeatName}, {Diary.Where()}");
            for (int i = 0; i < steps.Count; i++)
            {
                var (name, off, on) = steps[i]; if (cam == null) { log("picture test: stopped, the level changed"); break; } if (Tour.Stopped) break; Say($"{title}, step {i + 1} of {steps.Count}: please wait"); string bad = null; try { off(); } catch (Exception e) { bad = e.Message; }
                yield return new WaitForSecondsRealtime(Mathf.Min(.8f, Step)); float t0 = Time.realtimeSinceStartup; int f0 = Time.frameCount, n = 0; double busy = Timer.Busy(), chip = 0; while (Time.realtimeSinceStartup - t0 < Step) { yield return null; if (Diary.Gpu > 0) { chip += Diary.Gpu; n++; } }
                int f = Mathf.Max(1, Time.frameCount - f0); string speed = $"{f / (Time.realtimeSinceStartup - t0):0.0} fps, graphics {(n > 0 ? (chip / n).ToString("0.0") : "?")} ms, processor {(Timer.Busy() - busy) / f:0.0} ms", inside = "";
                if (i == 0) { look.Done = false; RenderPipelineManager.beginCameraRendering += add; }
                Say(""); yield return null; yield return new WaitForEndOfFrame();
                try
                {
                    if (i == 0) { RenderPipelineManager.beginCameraRendering -= add; var table = Read(look.Table); var seen = Read(look.Scene); odd |= seen.Any(c => float.IsNaN(c.r + c.g + c.b)); inside = $"; 3D picture before colours: {Numbers(seen)}; colour table: {Numbers(table)}, greys {string.Join(" ", Enumerable.Range(0, lut).Where(k => k % 3 == 0).Select(k => { var c = table[k * lut * lut + k * lut + k]; return $"{c.r:0.##}/{c.g:0.##}/{c.b:0.##}"; }))}"; }
                    var shot = ScreenCapture.CaptureScreenshotAsTexture(); if (small == null) small = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32, UnityEngine.Experimental.Rendering.GraphicsFormatUtility.IsSRGBFormat(shot.graphicsFormat) ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear);      // the bytes as they are
                    Graphics.Blit(shot, small); UnityEngine.Object.Destroy(shot); var old = RenderTexture.active; RenderTexture.active = small; int x = i % Across * W, y = (rows - 1 - i / Across) * H; sheet.ReadPixels(new Rect(0, 0, W, H), x, y); RenderTexture.active = old;
                    var p = sheet.GetPixels(x + W / 4, y + H / 4, W / 2, H / 2); int ends = p.Count(c => (c.r < .02f || c.r > .98f) && (c.g < .02f || c.g > .98f) && (c.b < .02f || c.b > .98f)), white = p.Count(c => Mathf.Min(c.r, c.g, c.b) > .98f); if (i == 0) odd |= white > p.Length / 2;
                    var now = sheet.GetPixels(x, y, W, H); if (first == null) first = now; float apart = 0; for (int k = 0; k < now.Length; k++) apart += Mathf.Abs(now[k].r - first[k].r) + Mathf.Abs(now[k].g - first[k].g) + Mathf.Abs(now[k].b - first[k].b); apart *= 85f / now.Length; if (name == "as it is, again") moving = apart; else if (name == "all the old way" || name == "depth kept") most = Mathf.Max(most, apart); log($"picture test {i + 1}, {name}: {speed}; brightness {p.Average(c => c.grayscale) * 100:0} %, white {100 * white / p.Length} %, only full or none {100 * ends / p.Length} %, differs by {apart:0.0} of 255{inside}{(bad == null ? "" : "; FAIL " + bad)}");
                }
                catch (Exception e) { log($"picture test {i + 1}, {name}: {speed}; FAIL picture: {e.Message}"); }
                try { on(); } catch (Exception e) { log("FAIL picture test, back from " + name + ": " + e.Message); }
            }
            try { sheet.Apply(false); var dir = Path.Combine(Application.persistentDataPath, "logs"); foreach (var o in Directory.GetFiles(dir, "test-*.jpg").OrderByDescending(o => o, StringComparer.Ordinal).Skip(29)) File.Delete(o); File.WriteAllBytes(Path.Combine(dir, $"test-{file}.jpg"), sheet.EncodeToJPG(85)); log("picture test: done"); } catch (Exception e) { log("FAIL picture test's pictures: " + e.Message); }
            if (calm != null) UnityEngine.Object.Destroy(calm.gameObject); foreach (var o in new UnityEngine.Object[] { sheet, small, look.Scene, look.Table }) UnityEngine.Object.Destroy(o); Speed.Picture(); Diary.Stretch(", the picture test");
            if (!all && !Tour.Stopped && (odd || most > moving + 10)) { log($"picture test: looks wrong here ({(odd ? "white or no numbers" : $"{most:0.0} apart, moving {moving:0.0}")}), all steps follow"); yield return Place(log, file + "-all", title, true); }
        }
    }
}
