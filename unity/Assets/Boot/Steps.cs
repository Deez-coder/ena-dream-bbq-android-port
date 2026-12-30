using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine;
using UnityEngine.LowLevel;

namespace EnaPort
{
    // Where the main thread's time goes: a time stamp after every step of the engine's loop, summed over many frames. In the app itself, so it is compiled and costs next to nothing.
    // From an earlier port by the author. GPL-3.0-or-later.
    public static class Steps
    {
        static readonly List<string> s_Names = new List<string>(); static readonly long[] s_Sum = new long[256]; static readonly double[] s_Busy = new double[256]; static double s_LastBusy; static long s_Last; static int s_Frame;
        public static void Start()
        {
            if (s_Names.Count > 0) return; var loop = PlayerLoop.GetCurrentPlayerLoop(); var top = loop.subSystemList; if (top == null) return;
            for (int i = 0; i < top.Length; i++)
            {
                var subs = top[i].subSystemList; if (subs == null) continue; var list = new List<PlayerLoopSystem>();
                foreach (var s in subs) { list.Add(s); int n = s_Names.Count; if (n >= 256) continue; s_Names.Add(top[i].type.Name + "." + (s.type == null ? "?" : s.type.Name)); list.Add(new PlayerLoopSystem { type = typeof(Steps), updateDelegate = () => Mark(n) }); }
                top[i].subSystemList = list.ToArray();
            }
            loop.subSystemList = top; PlayerLoop.SetPlayerLoop(loop); Clear();
        }
        static void Mark(int n) { long t = Stopwatch.GetTimestamp(); s_Sum[n] += t - s_Last; s_Last = t; double b = Timer.Busy(); s_Busy[n] += b - s_LastBusy; s_LastBusy = b; }
        public static void Clear() { Array.Clear(s_Sum, 0, s_Sum.Length); Array.Clear(s_Busy, 0, s_Busy.Length); s_LastBusy = Timer.Busy(); s_Last = Stopwatch.GetTimestamp(); s_Frame = Time.frameCount; }
        // milliseconds per frame since Clear. "wait" is time spent waiting for the display or the graphics thread; "scripts" are the steps that call scripts directly.
        public static string Report()
        {
            float f = 1000f / Stopwatch.Frequency / Mathf.Max(1, Time.frameCount - s_Frame); float Sum(Func<string, bool> which) => s_Names.Select((n, i) => which(n) ? s_Sum[i] * f : 0).Sum();
            bool Wait(string n) => n.Contains("WaitFor") || n.Contains("PresentAfterDraw");
            float all = Sum(n => true), wait = Sum(Wait), scripts = Sum(n => n.Contains("ScriptRun"));
            return $"main thread {all:0.00} ms a frame, wait {wait:0.00}, work {all - wait:0.00}, of that scripts {scripts:0.00}, really busy {s_Busy.Sum() / Mathf.Max(1, Time.frameCount - s_Frame):0.00} (drawing step {s_Names.Select((n, i) => n.EndsWith("FinishFrameRendering") ? s_Busy[i] : 0).Sum() / Mathf.Max(1, Time.frameCount - s_Frame):0.00}); most: " + string.Join(", ", s_Names.Select((n, i) => (n, ms: s_Sum[i] * f)).OrderByDescending(x => x.ms).Take(9).Select(x => $"{x.n} {x.ms:0.00}"));
        }
    }
}
