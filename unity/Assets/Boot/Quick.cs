using System; using System.Collections; using System.Threading; using UnityEngine;

namespace EnaPort
{
    // The full check (launcher, "Help"): everything we want to hear about from a phone we don't have, about eight minutes. First one place in Uncanny Streets Bright: the music as it is, whether the frame rate limit holds, how the game goes on after the player was in another app, and whether the sound
    // survives a game that stops for a moment. The sound's own clock is held against the real one: what it is short of was silence, a loop or crackling.
    // Then the first town: standing, walking, turning, and six views with things left out held against the same with everything drawn. Last the outlines of the tiny people, on and off, in both levels that have many of them.
    // The small pictures go to logs/test-<date>-check.jpg. Locked, with saves of its own, ended by a long touch (Tour.cs). GPL-3.0-or-later.
    public static class Quick
    {
        public static string First => Start; public static string Start = "USBright";      // tests can begin at a later level
        public static float Seconds = 12; public static int Left;      // Left: how often the player went to another app and came back
        static Action<string> s_Log; static int s_Step; const int Of = 18;

        static (double at, double real) Clock()      // seconds of sound made so far
        {
            try
            {
                var core = Type.GetType("FMODUnity.RuntimeManager, FMODUnity", true).GetProperty("CoreSystem").GetValue(null); double rate = Convert.ToDouble(Probe.Out(core, "getSoftwareFormat", 0)); var all = Probe.Out(core, "getMasterChannelGroup", 0);
                return (Convert.ToDouble(Probe.Out(all, "getDSPClock", 0)) / rate, Time.realtimeSinceStartupAsDouble);
            }
            catch (Exception e) { s_Log("full check: no clock of the sound: " + (e.InnerException ?? e).Message); return (-1, Time.realtimeSinceStartupAsDouble); }
        }
        static string Heard((double at, double real) a, (double at, double real) b) => a.at < 0 || b.at < 0 ? "sound ?" : $"sound {(b.at - a.at) * 1000:0} ms in {(b.real - a.real) * 1000:0} ms, short of {Math.Max(0, b.real - a.real - (b.at - a.at)) * 1000:0}";
        static void Tell(string what) => Check.Say($"Full check, step {s_Step} of {Of}: {what}\nTo stop, hold a finger on the screen.");

        // stall: the game stands still for so many ms, three times, as it does on a phone that is too busy
        static IEnumerator Watch(string name, string say, float seconds, int limit = 0, int stall = 0, Action<float> each = null)
        {
            if (Tour.Stopped) yield break; s_Step++; Tell(say); if (limit > 0) Speed.SetLimit(limit); yield return new WaitForSecondsRealtime(Mathf.Min(2, seconds)); Diary.Stretch(", between two steps");
            var s = new Stutter.Sum(); int stalls = 0; float t0 = Time.realtimeSinceStartup; double busy = Timer.Busy(); var from = Clock();
            while (Time.realtimeSinceStartup - t0 < seconds && !Tour.Stopped)
            {
                yield return null; s.Add(Time.unscaledDeltaTime); each?.Invoke((Time.realtimeSinceStartup - t0) / seconds); if (stall > 0 && stalls < 3 && Time.realtimeSinceStartup - t0 > seconds * (stalls + 1) / 4) { stalls++; Thread.Sleep(stall); }
            }
            var to = Clock(); s.Busy = (float)(Timer.Busy() - busy); s_Log($"full check {s_Step}, {name}: {Stutter.Tell(s)}; limit {Speed.Limit()}, Unity aims at {Application.targetFrameRate}, screen {Speed.Rated:0} Hz; outlines {(Outlines.On ? Outlines.Last : "off")}; {Heard(from, to)}; {Speed.Warm:0.0} C"); Probe.Sounds(s_Log); Diary.Stretch(", " + name);
        }

        public static IEnumerator Run(Action<string> log)
        {
            s_Log = log; log($"full check: {Of} steps, {Speed.Look()}, small cores {(Cores.On ? "on" : "off")}, warmth {Speed.HeatName}"); if (Start != "USBright") { s_Step = 7; yield return Rest_(log); yield break; } yield return Tour.Arrive(log, First, 1); if (Camera.main == null || Tour.Stopped) { yield return Tour.End(log, "Full check"); yield break; }
            int own = Speed.Limit(); Tour.Stand(new Vector3(-20.5f, .2f, -14.5f), -4, 60); Check.Behind(false); yield return Watch("music", "listen to the music", Seconds * 2, own);
            yield return Watch("limit 60", "please wait", Seconds, 60); yield return Watch("limit 30", "please wait", Seconds, 30); if (!Tour.Stopped) Speed.SetLimit(own);
            if (!Tour.Stopped)
            {
                s_Step++; int was = Left; float t = Time.realtimeSinceStartup; while (Left == was && Time.realtimeSinceStartup - t < Seconds * 5 && !Tour.Stopped) { Tell($"your turn!\nGo to the home screen, wait five seconds, then come back to the game.\n{Mathf.Max(0, Seconds * 5 - (Time.realtimeSinceStartup - t)):0}"); yield return null; }
                log($"full check {s_Step}, another app: {(Left == was ? "the player stayed" : "went and came back")}");
            }
            yield return Watch("after another app", "please wait", Seconds, own); yield return Watch("a little later", "please wait", Seconds, own);
            yield return Watch("three stalls of 0.4 s", "the game stops three times on purpose. Does the sound get stuck?", Seconds, own, 400);
            yield return Rest_(log);
        }
        static IEnumerator Rest_(Action<string> log)
        {
            s_Stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss"); yield return Town(log); yield return Lines(log, "LostVillage", 3, new Vector3(.6f, 1.2f, -10.4f), 12, 180); yield return Lines(log, "RainbowRoad", 4, null, 4, 40); Save(log); yield return Tour.End(log, "Full check");
        }

        // The first town. Build 21 lost whole streets there when the player turned and looked up
        static readonly (float down, float round)[] s_Views = { (0, 328), (-45, 328), (5, 100), (-20, 200), (-35, 300), (-25, 60) };
        static IEnumerator Town(Action<string> log)
        {
            if (Tour.Stopped) yield break; yield return Tour.Arrive(log, "Outworld", 2); if (!Here("Outworld")) yield break; var at = new Vector3(29.9f, -.2f, -47); Tour.Stand(at, 0, 200); Check.Behind(false);
            yield return Watch("town, standing", "please wait", Seconds); yield return Watch("town, turning", "please wait", Seconds, 0, 0, k => Tour.Stand(at, -37 + 52 * Mathf.Sin(k * 19), 200 + k * 360));
            float whole = 0; for (int i = 1; i < Stutter.s_Way.Length; i++) whole += (Stutter.s_Way[i] - Stutter.s_Way[i - 1]).magnitude; yield return Watch("town, walking", "please wait", Seconds * 1.5f, 0, 0, k => Stutter.Go(Stutter.s_Way, Mathf.Min(k, 1) * whole));
            if (Tour.Stopped) yield break; s_Step++; Tell("pictures, please wait"); yield return new WaitForSecondsRealtime(.5f); float clock = Time.timeScale; Time.timeScale = 0; var mine = new Color32[s_Views.Length][];
            for (int pass = 0; pass < 2; pass++)
            {
                Screens.Back = pass == 0 ? "" : "all"; for (int i = 0; i < s_Views.Length && !Tour.Stopped; i++)
                {
                    Tour.Stand(at, s_Views[i].down, s_Views[i].round); yield return Shot(.5f); if (pass == 0) { mine[i] = s_Now; continue; } if (mine[i] == null || s_Now == null) continue;
                    int n = 0; for (int k = 0; k < s_Now.Length; k++) { Color32 a = mine[i][k], b = s_Now[k]; if (Math.Abs(a.r - b.r) > 24 || Math.Abs(a.g - b.g) > 24 || Math.Abs(a.b - b.b) > 24) n++; }
                    float share = 100f * n / s_Now.Length; log($"full check {s_Step}, town, view {i + 1} ({s_Views[i].down} down, {s_Views[i].round} round): {share:0.0} % differ from everything drawn{(share > 6 ? ", LOOKS WRONG" : "")}");
                }
            }
            Screens.Back = ""; Time.timeScale = clock;
        }
        // The tiny people's outlines, on, off, on, off: a phone that gets warmer must not pass for a difference
        static IEnumerator Lines(Action<string> log, string scene, int n, Vector3? at, float down, float round)
        {
            if (Tour.Stopped) yield break; bool own = Outlines.On; yield return Tour.Arrive(log, scene, n); if (!Here(scene)) yield break;
            var place = at ?? Feet(); Tour.Stand(place, down, round); Check.Behind(false); Outlines.On = true; Tell("waiting for the tiny people");
            float t = Time.realtimeSinceStartup, near = 0; while (near < 1 && Time.realtimeSinceStartup - t < 10 && !Tour.Stopped) { yield return null; near = Outlines.Last != "none" ? near + Time.unscaledDeltaTime : 0; } log($"full check, {scene}: {(near < 1 ? "nobody came into view" : Outlines.Last)} after {Time.realtimeSinceStartup - t:0} s, {Touch.Mode}, camera {Camera.main?.transform.position}; time runs at {Time.timeScale}; {Unseen.Who()}");
            for (int i = 0; i < 4 - (n == 4 ? 1 : 0) && !Tour.Stopped; i++) { Outlines.On = i % 2 == 0; yield return Watch($"{scene}, outlines {(Outlines.On ? "on" : "off")}", "please wait", Seconds); if (i < 2) { yield return Shot(.1f); if (scene == "LostVillage" || i == 0) log($"full check {s_Step}: picture {s_Shots.Count}, outlines {(Outlines.On ? Outlines.Last : "off")}"); } }
            Outlines.On = own;
        }
        static bool Here(string scene) => !Tour.Stopped && Camera.main != null && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == scene;
        static Vector3 Feet() { var me = UnityEngine.Object.FindObjectOfType(Type.GetType("JoelG.ENA4.PlayerCore, JoelG.ENA4", true)) as Component; return me.transform.position; }

        // Small pictures of the screen, in the order they were taken
        const int Wide = 480; static readonly System.Collections.Generic.List<Color32[]> s_Shots = new System.Collections.Generic.List<Color32[]>(); static Color32[] s_Now; static int s_High; static string s_Stamp;
        static IEnumerator Shot(float wait)
        {
            s_Now = null; Check.Say(""); yield return new WaitForSecondsRealtime(wait); yield return new WaitForEndOfFrame();
            try
            {
                s_High = Wide * Screen.height / Screen.width; var shot = ScreenCapture.CaptureScreenshotAsTexture(); var small = RenderTexture.GetTemporary(Wide, s_High, 0, RenderTextureFormat.ARGB32, UnityEngine.Experimental.Rendering.GraphicsFormatUtility.IsSRGBFormat(shot.graphicsFormat) ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear);
                Graphics.Blit(shot, small); UnityEngine.Object.Destroy(shot); var old = RenderTexture.active; RenderTexture.active = small; var t = new Texture2D(Wide, s_High, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, Wide, s_High), 0, 0); RenderTexture.active = old; RenderTexture.ReleaseTemporary(small); s_Now = t.GetPixels32(); UnityEngine.Object.Destroy(t); s_Shots.Add(s_Now);
            }
            catch (Exception e) { s_Log("FAIL full check, picture: " + e.Message); }
        }
        static void Save(Action<string> log)
        {
            if (s_Shots.Count == 0) return; const int across = 3; int rows = (s_Shots.Count + across - 1) / across; var sheet = new Texture2D(Wide * across, s_High * rows, TextureFormat.RGB24, false); sheet.SetPixels32(new Color32[Wide * across * s_High * rows]);
            try
            {
                for (int i = 0; i < s_Shots.Count; i++) if (s_Shots[i].Length == Wide * s_High) sheet.SetPixels32(i % across * Wide, (rows - 1 - i / across) * s_High, Wide, s_High, s_Shots[i]);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(Application.persistentDataPath, "logs", $"test-{s_Stamp}-check.jpg"), sheet.EncodeToJPG(85)); log($"full check: {s_Shots.Count} pictures in test-{s_Stamp}-check.jpg, {across} in a row: the town's {s_Views.Length} views, the same with everything drawn, then the outlines");
            }
            catch (Exception e) { log("FAIL full check's pictures: " + e.Message); }
            UnityEngine.Object.Destroy(sheet);
        }
    }
}
