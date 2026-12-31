using System; using System.Collections; using System.Collections.Generic; using System.Linq; using UnityEngine; using UnityEngine.SceneManagement;

namespace EnaPort
{
    // The stutter test (launcher, "Help"): one level that stutters on weak phones, looked at for long enough to catch it. It stands at three places of Outworld's market and goes through it twice each way, with the market in squares (Thin.cs) and
    // whole, one after the other and then again, so that a phone getting warmer doesn't pass for a difference. Ends in Uncanny Streets Bright with the sound's threads on the small cores and not. Every frame counts: long ones are named with their
    // moment. Locked, with saves of its own and ended by a long touch, like the picture test's tour (Tour.cs). GPL-3.0-or-later.
    public static class Stutter
    {
        public const string First = "Outworld"; public static float Seconds = 10; const float Pace = 4;      // metres a second
        static readonly (string name, Vector3 at, float round)[] s_Market = { ("stalls", new Vector3(32, -.2f, -44.5f), 180), ("street", new Vector3(18.6f, -.2f, -57.7f), -15), ("door", new Vector3(0, -.2f, 12), 0) };
        internal static readonly Vector3[] s_Way = { new Vector3(32, -.2f, -44.5f), new Vector3(32, -.2f, -50), new Vector3(17, -.2f, -50), new Vector3(17, -.2f, -34), new Vector3(0, -.2f, -34), new Vector3(0, -.2f, 8) };      // along the streets, never through a house
        internal sealed class Sum
        {
            public int Frames, Over50, Over100, Over200; public float Time, Most, Busy; public double Chip; public int Chips;
            public void Add(float d) { Frames++; Time += d; Most = Mathf.Max(Most, d); if (d > .05f) Over50++; if (d > .1f) Over100++; if (d > .2f) Over200++; if (Diary.Gpu > 0) { Chip += Diary.Gpu; Chips++; } }
        }
        static readonly Dictionary<string, Sum> s_Sums = new Dictionary<string, Sum>(); static int s_Step, s_Of; static Action<string> s_Log; static bool s_Spread;

        static void Set(string how) { Thin.On = how != "whole market"; Cores.Set(how == "other cores" ? !s_Spread : s_Spread); }
        // way: null = stands still; else goes along it once
        static IEnumerator Watch(string place, string how, Vector3[] way)
        {
            if (Tour.Stopped) yield break; s_Step++; Check.Say($"Stutter test, step {s_Step} of {s_Of}: please wait\nTo stop, hold a finger on the screen."); Set(how); if (way != null) Go(way, 0); yield return new WaitForSecondsRealtime(Mathf.Min(2.5f, Seconds)); Diary.Stretch(", between two steps");
            var s = new Sum(); var late = new List<string>(); double busy = Timer.Busy(); float t0 = Time.realtimeSinceStartup, length = way == null ? 0 : Enumerable.Range(1, way.Length - 1).Sum(i => (way[i] - way[i - 1]).magnitude), whole = way == null ? Seconds : Mathf.Min(length / Pace, Seconds * 3);
            while (Time.realtimeSinceStartup - t0 < whole && !Tour.Stopped)
            {
                yield return null; float d = Time.unscaledDeltaTime, now = Time.realtimeSinceStartup - t0; s.Add(d); if (d > .1f && late.Count < 15) late.Add($"{now:0.0} s {d * 1000:0}"); if (way != null) Go(way, now / whole * length);
            }
            s.Busy = (float)(Timer.Busy() - busy); s_Log($"stutter test {s_Step}, {place}, {how}: {Tell(s)}{(late.Count > 0 ? "; over 100 ms at " + string.Join(", ", late) : "")}; {Speed.Warm:0.0} C, {Thin.Loads()}"); Diary.Stretch($", {place}, {how}");
            string k = (place == "sound" ? "sound, " : place == "walk" ? "walk, " : "market, ") + how; if (!s_Sums.TryGetValue(k, out var a)) s_Sums[k] = a = new Sum(); a.Frames += s.Frames; a.Time += s.Time; a.Over50 += s.Over50; a.Over100 += s.Over100; a.Over200 += s.Over200; a.Most = Mathf.Max(a.Most, s.Most); a.Busy += s.Busy; a.Chip += s.Chip; a.Chips += s.Chips;
        }
        internal static string Tell(Sum s) => $"{s.Frames / Mathf.Max(.001f, s.Time):0.0} fps in {s.Time:0} s, over 50/100/200 ms: {s.Over50}/{s.Over100}/{s.Over200}, slowest {s.Most * 1000:0} ms, graphics {(s.Chips > 0 ? (s.Chip / s.Chips).ToString("0.0") : "?")} ms, processor {s.Busy / Mathf.Max(1, s.Frames):0.0} ms";
        internal static void Go(Vector3[] way, float far)
        {
            int i = 1; while (i < way.Length - 1 && far > (way[i] - way[i - 1]).magnitude) { far -= (way[i] - way[i - 1]).magnitude; i++; }
            Vector3 a = way[i - 1], b = way[i], to = b - a; float round = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg; if (i > 1) { var old = a - way[i - 2]; round = Mathf.LerpAngle(Mathf.Atan2(old.x, old.z) * Mathf.Rad2Deg, round, far / 3); } Tour.Stand(Vector3.MoveTowards(a, b, far), 0, round);      // turns over the first 3 m
        }

        public static IEnumerator Run(Action<string> log)
        {
            s_Log = log; Screen.sleepTimeout = SleepTimeout.NeverSleep; s_Spread = Cores.On; var back = s_Way.Reverse().ToArray(); string[] pair = { "as it is", "whole market" }; bool cores = Cores.Able; s_Of = 3 * (cores ? 4 : 3) + 4 + 3 + (cores ? 4 : 2); log($"stutter test: {s_Of} steps of {Seconds} s, {Speed.Look()}, other cores = {(cores ? s_Spread ? "as Unity has them" : "small ones used too" : "not on this phone")}, warmth {Speed.HeatName}");
            yield return Tour.Arrive(log, First, 1); if (Camera.main != null && !Tour.Stopped)
            {
                Check.Behind(false); foreach (var p in s_Market) { if (Tour.Stopped) break; Tour.Stand(p.at, 0, p.round); yield return Watch(p.name, "as it is", null); yield return Watch(p.name, "whole market", null); if (cores) yield return Watch(p.name, "other cores", null); yield return Watch(p.name, "as it is", null); }
                for (int i = 0; i < 4; i++) yield return Watch("walk", pair[i % 2], i < 2 ? s_Way : back);
                if (!Tour.Stopped) Tour.Stand(s_Market[0].at, 0, s_Market[0].round); foreach (var how in new[] { "as it is", "whole market", "as it is" }) yield return Watch("stalls, warm", how, null);
            }
            Set("as it is"); yield return Tour.Arrive(log, "USBright", 2); if (Camera.main != null && !Tour.Stopped) { Tour.Stand(new Vector3(-20.5f, .2f, -14.5f), -4, 60); Check.Behind(false); for (int i = 0; i < (cores ? 4 : 2); i++) yield return Watch("sound", cores && i % 2 == 1 ? "other cores" : "as it is", null); }
            Set("as it is"); foreach (var x in s_Sums) log($"stutter test, all together, {x.Key}: {Tell(x.Value)}"); yield return Tour.End(log, "Stutter test");
        }
    }
}
