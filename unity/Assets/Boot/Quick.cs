using System; using System.Collections; using System.Threading; using UnityEngine;

namespace EnaPort
{
    // The short check (launcher, "Help"): one place in Uncanny Streets Bright, under three minutes. The music as it is, whether the frame rate limit holds, how the game goes on after the player was in another app, and whether the sound
    // survives a game that stops for a moment. The sound's own clock is held against the real one: what it is short of was silence, a loop or crackling. Locked, with saves of its own, ended by a long touch (Tour.cs). GPL-3.0-or-later.
    public static class Quick
    {
        public const string First = "USBright"; public static float Seconds = 12; public static int Left;      // Left: how often the player went to another app and came back
        static Action<string> s_Log; static int s_Step; const int Of = 7;

        static (double at, double real) Clock()      // seconds of sound made so far
        {
            try
            {
                var core = Type.GetType("FMODUnity.RuntimeManager, FMODUnity", true).GetProperty("CoreSystem").GetValue(null); double rate = Convert.ToDouble(Probe.Out(core, "getSoftwareFormat", 0)); var all = Probe.Out(core, "getMasterChannelGroup", 0);
                return (Convert.ToDouble(Probe.Out(all, "getDSPClock", 0)) / rate, Time.realtimeSinceStartupAsDouble);
            }
            catch (Exception e) { s_Log("short check: no clock of the sound: " + (e.InnerException ?? e).Message); return (-1, Time.realtimeSinceStartupAsDouble); }
        }
        static string Heard((double at, double real) a, (double at, double real) b) => a.at < 0 || b.at < 0 ? "sound ?" : $"sound {(b.at - a.at) * 1000:0} ms in {(b.real - a.real) * 1000:0} ms, short of {Math.Max(0, b.real - a.real - (b.at - a.at)) * 1000:0}";
        static void Tell(string what) => Check.Say($"Short check, step {s_Step} of {Of}: {what}\nTo stop, hold a finger on the screen.");

        // stall: the game stands still for so many ms, three times, as it does on a phone that is too busy
        static IEnumerator Watch(string name, string say, float seconds, int limit = 0, int stall = 0)
        {
            if (Tour.Stopped) yield break; s_Step++; Tell(say); if (limit > 0) Speed.SetLimit(limit); yield return new WaitForSecondsRealtime(Mathf.Min(2, seconds)); Diary.Stretch(", between two steps");
            var s = new Stutter.Sum(); int stalls = 0; float t0 = Time.realtimeSinceStartup; double busy = Timer.Busy(); var from = Clock();
            while (Time.realtimeSinceStartup - t0 < seconds && !Tour.Stopped)
            {
                yield return null; s.Add(Time.unscaledDeltaTime); if (stall > 0 && stalls < 3 && Time.realtimeSinceStartup - t0 > seconds * (stalls + 1) / 4) { stalls++; Thread.Sleep(stall); }
            }
            var to = Clock(); s.Busy = (float)(Timer.Busy() - busy); s_Log($"short check {s_Step}, {name}: {Stutter.Tell(s)}; limit {Speed.Limit()}, Unity aims at {Application.targetFrameRate}, screen {Speed.Rated:0} Hz; {Heard(from, to)}; {Speed.Warm:0.0} C"); Probe.Sounds(s_Log); Diary.Stretch(", " + name);
        }

        public static IEnumerator Run(Action<string> log)
        {
            s_Log = log; log($"short check: {Of} steps, {Speed.Look()}, small cores {(Cores.On ? "on" : "off")}, warmth {Speed.HeatName}"); yield return Tour.Arrive(log, First, 1); if (Camera.main == null || Tour.Stopped) { yield return Tour.End(log, "Short check"); yield break; }
            int own = Speed.Limit(); Tour.Stand(new Vector3(-20.5f, .2f, -14.5f), -4, 60); Check.Behind(false); yield return Watch("music", "listen to the music", Seconds * 2, own);
            yield return Watch("limit 60", "please wait", Seconds, 60); yield return Watch("limit 30", "please wait", Seconds, 30); if (!Tour.Stopped) Speed.SetLimit(own);
            if (!Tour.Stopped)
            {
                s_Step++; int was = Left; float t = Time.realtimeSinceStartup; while (Left == was && Time.realtimeSinceStartup - t < Seconds * 5 && !Tour.Stopped) { Tell($"your turn!\nGo to the home screen, wait five seconds, then come back to the game.\n{Mathf.Max(0, Seconds * 5 - (Time.realtimeSinceStartup - t)):0}"); yield return null; }
                log($"short check {s_Step}, another app: {(Left == was ? "the player stayed" : "went and came back")}");
            }
            yield return Watch("after another app", "please wait", Seconds, own); yield return Watch("a little later", "please wait", Seconds, own);
            yield return Watch("three stalls of 0.4 s", "the game stops three times on purpose. Does the sound get stuck?", Seconds, own, 400); yield return Tour.End(log, "Short check");
        }
    }
}
