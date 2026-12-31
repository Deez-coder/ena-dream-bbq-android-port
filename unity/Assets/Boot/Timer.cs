using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace EnaPort
{
    // Measuring only: what each script method costs (its own time, without the timed methods it calls), each camera, and on/off pairs of one thing at a time.
    // "stage --time" puts the In and Out calls around the game's Unity methods, coroutine steps and render passes; the numbers' names are in timed.txt beside those DLLs. GPL-3.0-or-later.
    public static class Timer
    {
        const int Max = 4096; static readonly long[] s_Own = new long[Max], s_Most = new long[Max]; static readonly int[] s_Calls = new int[Max];
        static readonly int[] s_Id = new int[256]; static readonly long[] s_Start = new long[256], s_Inner = new long[256]; static int s_Deep;
        public static void In(int id) { if (s_Deep >= 256) return; s_Id[s_Deep] = id; s_Inner[s_Deep] = 0; s_Start[s_Deep++] = Stopwatch.GetTimestamp(); }
        public static void Out(int id)
        {
            long now = Stopwatch.GetTimestamp();
            while (s_Deep > 0)      // a method that threw never came out: drop it
            {
                s_Deep--; if (s_Id[s_Deep] != id) continue; long all = now - s_Start[s_Deep], own = all - s_Inner[s_Deep]; s_Own[id] += own; s_Calls[id]++; if (own > s_Most[id]) s_Most[id] = own; if (s_Deep > 0) s_Inner[s_Deep - 1] += all; return;
            }
        }
        public static void Clear() { Array.Clear(s_Own, 0, Max); Array.Clear(s_Calls, 0, Max); Array.Clear(s_Most, 0, Max); s_Cams.Clear(); s_Draw = 0; }
        // "#number milliseconds-per-frame calls-per-frame most-in-one-call", the most expensive first
        public static string Report(int frames)
        {
            float f = 1000f / Stopwatch.Frequency; var s = string.Join(" ", Enumerable.Range(0, Max).Where(i => s_Calls[i] > 0).OrderByDescending(i => s_Own[i]).Take(45).Select(i => $"#{i} {s_Own[i] * f / frames:0.000} {(float)s_Calls[i] / frames:0.0} {s_Most[i] * f:0.0}"));
            s = $"all {s_Own.Sum() * f / frames:0.00} ms: {s}"; Array.Clear(s_Own, 0, Max); Array.Clear(s_Calls, 0, Max); Array.Clear(s_Most, 0, Max); return s;
        }

        struct Spec { public long s, ns; }
#if UNITY_ANDROID && !UNITY_EDITOR
        [DllImport("c")] static extern int clock_gettime(int which, out Spec t);
        // time this thread really worked, in ms: waiting for the display or the graphics thread does not count
        public static double Busy() { clock_gettime(3, out var t); return t.s * 1000.0 + t.ns / 1e6; }
#elif UNITY_STANDALONE_WIN
        [DllImport("kernel32")] static extern bool QueryThreadCycleTime(IntPtr thread, out ulong cycles); [DllImport("kernel32")] static extern IntPtr GetCurrentThread(); static double s_PerMs;
        // the same on the PC: the processor's cycles spent in this thread, in ms by the time a busy loop takes
        public static double Busy()
        {
            if (s_PerMs == 0) { QueryThreadCycleTime(GetCurrentThread(), out var a); long t = Stopwatch.GetTimestamp(), end = t + Stopwatch.Frequency / 50; while (Stopwatch.GetTimestamp() < end) { } QueryThreadCycleTime(GetCurrentThread(), out var b); s_PerMs = (b - a) / 20.0; }
            QueryThreadCycleTime(GetCurrentThread(), out var c); return c / s_PerMs;
        }
#else
        public static double Busy() => 0;
#endif

        // time per camera inside URP, and the busy part of a frame's drawing step
        static readonly Dictionary<string, double> s_Cams = new Dictionary<string, double>(); static long s_Cam, s_All; static double s_Draw; static bool s_On;
        public static void Cameras()
        {
            if (s_On) return; s_On = true;
            RenderPipelineManager.beginContextRendering += (c, l) => s_All = Stopwatch.GetTimestamp(); RenderPipelineManager.endContextRendering += (c, l) => s_Draw += Stopwatch.GetTimestamp() - s_All;
            RenderPipelineManager.beginCameraRendering += (c, m) => s_Cam = Stopwatch.GetTimestamp(); RenderPipelineManager.endCameraRendering += (c, m) => { s_Cams.TryGetValue(m.name, out var x); s_Cams[m.name] = x + Stopwatch.GetTimestamp() - s_Cam; };
        }
        public static string CamReport(int frames) { double f = 1000.0 / Stopwatch.Frequency / frames; var s = $"drawing set up {s_Draw * f:0.00} ms: " + string.Join(", ", s_Cams.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value * f:0.00}")); s_Cams.Clear(); s_Draw = 0; return s; }

        // "pair <s> <what>": flips one thing off and on, eight pairs in the order ab ba, and gives the middle difference (off minus on). "none" changes nothing: how far the numbers wander by themselves.
        // what = type:<class, all enabled ones>, pass:<part of an extra pass's name>, cam:<part of a camera's name>, scale:<render scale>, cull:animators, shadows:0
        static readonly Dictionary<string, List<UnityEngine.Object>> s_Offed = new Dictionary<string, List<UnityEngine.Object>>();
        static string Set(string what, bool off)
        {
            var p = what.Split(':'); if (p[0] == "none") return "";
            if (p[0] == "pass") { Renderers.Off(off ? p[1] : "-"); return ""; }
            var rp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (p[0] == "cam") { if (off) { var l = Camera.allCameras.Where(x => x.name.Replace(" ", "_").Contains(p[1])).ToList(); s_Offed[what] = l.Cast<UnityEngine.Object>().ToList(); foreach (var x in l) x.enabled = false; return l.Count + " of them"; } foreach (Camera x in s_Offed[what]) if (x != null) x.enabled = true; return ""; }
            if (p[0] == "scale") { rp.renderScale = off ? float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture) : 1; return ""; }
            if (p[0] == "cores") { Cores.Set(!off); return Cores.Able ? "" : "nothing to do on this phone"; }      // "without it": as Unity has them
            if (p[0] == "extra") return Probe.Extra(off);
            if (p[0] == "screens") { Screens.On = !off; return ""; }
            if (p[0] == "back") { Screens.Back = off ? p[1] : ""; return ""; }      // "back:lines": without our outlines
            if (p[0] == "videos") { Videos.Off = off; return ""; }      // "without it": unseen videos play on
            if (p[0] == "buttons") { Touch.Hidden = off; return ""; }
            if (p[0] == "wiggle") { Touch.Wiggle = !off; return ""; }      // "without it": the knob stands still
            if (p[0] == "opaque") { rp.supportsCameraOpaqueTexture = !off; return ""; }
            if (p[0] == "depth") { rp.supportsCameraDepthTexture = !off; return ""; }
            if (p[0] == "shadows") { rp.shadowDistance = off ? 0 : 50; return ""; }
            if (p[0] == "cull")
            {
                if (off) { var l = UnityEngine.Object.FindObjectsOfType<Animator>().Where(x => x.cullingMode == AnimatorCullingMode.AlwaysAnimate).ToList(); s_Offed[what] = l.Cast<UnityEngine.Object>().ToList(); foreach (var x in l) x.cullingMode = AnimatorCullingMode.CullCompletely; return l.Count + " of them"; }
                foreach (Animator x in s_Offed[what]) if (x != null) x.cullingMode = AnimatorCullingMode.AlwaysAnimate; return "";
            }
            var t = AppDomain.CurrentDomain.GetAssemblies().SelectMany(a => { try { return a.GetTypes(); } catch { return Type.EmptyTypes; } }).FirstOrDefault(x => x.Name == p[1] && typeof(Component).IsAssignableFrom(x)); if (t == null) return "no such type";
            if (off) { var l = UnityEngine.Object.FindObjectsOfType(t).Where(On).ToList(); s_Offed[what] = l; foreach (var x in l) Turn(x, false); return l.Count + " of them"; }
            foreach (var x in s_Offed[what]) if (x != null) Turn(x, true); return "";
        }
        // "passes <s>": what each camera does in one frame, in order, and how much is drawn in all
        sealed class Spy : ScriptableRenderPass
        {
            public Action<string> log; public Spy() { renderPassEvent = (RenderPassEvent)2000; }
            public override void Execute(ScriptableRenderContext context, ref RenderingData data)
            {
                var c = data.cameraData; var q = (List<ScriptableRenderPass>)typeof(ScriptableRenderer).GetProperty("activeRenderPassQueue", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(c.renderer);
                log($"passes of {c.camera.name}: {c.cameraTargetDescriptor.width}x{c.cameraTargetDescriptor.height} {c.cameraTargetDescriptor.graphicsFormat}, hdr {c.isHdrEnabled}, depth copy {c.requiresDepthTexture}, picture copy {c.requiresOpaqueTexture}, effects {c.postProcessEnabled}, layers {c.camera.cullingMask:X}, into {(c.targetTexture == null ? "screen" : c.targetTexture.name + " " + c.targetTexture.graphicsFormat + " depth " + c.targetTexture.depth)}: {string.Join(", ", q.Where(x => x != this).Select(x => x.GetType().Name + "@" + (int)x.renderPassEvent))}");
            }
        }
        public static IEnumerator Passes(Action<string> log)
        {
            var spy = new Spy { log = log }; Action<ScriptableRenderContext, Camera> add = (c, m) => m.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(spy);
            var names = new[] { "Draw Calls Count", "SetPass Calls Count", "Triangles Count", "Vertices Count", "Shadow Casters Count", "Render Textures Count", "Render Textures Bytes" }; var r = names.Select(n => Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, n)).ToArray();
            yield return null; RenderPipelineManager.beginCameraRendering += add; yield return null; RenderPipelineManager.beginCameraRendering -= add; yield return null; yield return null;
            log($"behind the black bars: {Bars.Hidden:0.00} of the picture left out; {Bars.Say()}"); log("drawn in one frame: " + string.Join(", ", names.Select((n, i) => n + " " + (r[i].Valid ? r[i].LastValue.ToString() : "?")))); foreach (var x in r) x.Dispose();
        }
        static bool On(UnityEngine.Object x) => x is Behaviour b ? b.isActiveAndEnabled : x is Renderer r && r.enabled;
        static void Turn(UnityEngine.Object x, bool on) { if (x is Behaviour b) b.enabled = on; else if (x is Renderer r) r.enabled = on; }

        public static IEnumerator Pair(string what, Action<string> log)
        {
            var draws = new double[2]; var counted = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Draw Calls Count"); var work = new double[16]; var frame = new double[16]; var chip = new double[16]; var tm = new FrameTiming[1]; string said = ""; bool now = false;
            for (int i = 0; i < 16; i++)
            {
                bool off = i % 4 == 0 || i % 4 == 3; if (off != now) { var x = Set(what, off); if (x != "") said = x; now = off; } yield return new WaitForSecondsRealtime(.4f);
                double b = Busy(), t = Time.realtimeSinceStartupAsDouble, g = 0; int n = Time.frameCount, gn = 0;
                while (Time.realtimeSinceStartupAsDouble - t < .9) { yield return null; if (FrameTimingManager.GetLatestTimings(1, tm) == 1 && tm[0].gpuFrameTime > 0) { g += tm[0].gpuFrameTime; gn++; } }
                draws[off ? 0 : 1] = counted.LastValue; n = Time.frameCount - n; work[i] = (Busy() - b) / n; frame[i] = (Time.realtimeSinceStartupAsDouble - t) * 1000 / n; chip[i] = g / Math.Max(1, gn);
            }
            counted.Dispose(); if (now) Set(what, false); string Diff(double[] v) { var d = Enumerable.Range(0, 8).Select(k => k % 2 == 0 ? v[2 * k] - v[2 * k + 1] : v[2 * k + 1] - v[2 * k]).OrderBy(z => z).ToArray(); return $"{(d[3] + d[4]) / 2:+0.00;-0.00} ({d[1]:+0.00;-0.00} to {d[6]:+0.00;-0.00})"; }
            log($"pair {what}: {said}; draws {draws[1]:0} with, {draws[0]:0} without; without it: main thread works {Diff(work)} of {work.Average():0.00} ms, frame {Diff(frame)} of {frame.Average():0.00}, graphics chip {Diff(chip)} of {chip.Average():0.00}");
        }
    }
}
