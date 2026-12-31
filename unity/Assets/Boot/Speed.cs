using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace EnaPort
{
    // Our own graphics options and the performance overlay, both set in the launcher ("Graphics": <files>/config/performance.ini), read at the start and when the game comes back to the front.
    // The frame rate limit is the game's own option (preferences.json); this only makes it work on a phone, and sets it to 60 once: the game's 120 leaves the graphics chip no rest
    // (8 to 9 W on a Galaxy S24 Ultra, which grew hot and slowed down within minutes).
    // The overlay is a text in the game's own frame, rewritten twice a second. Which numbers, and what they mean, after the author's Ori port. GPL-3.0-or-later.
    public static class Speed
    {
        // ---- settings ----
        static readonly string[] s_Stats = { "fps", "slowest", "low", "cpu", "gpu", "res", "memory", "temp", "power" }, s_Usual = { "fps", "slowest", "temp" };      // the launcher has the same names (LauncherActivity.graphicsPage)
        static readonly HashSet<string> s_Show = new HashSet<string>(); static bool s_On; static DateTime s_Read; static string Settings => Path.Combine(Application.persistentDataPath, "config", "performance.ini");
        static int s_Game = 60, s_Set, s_Asks = -1; static float s_Hz = 60, s_Scale = 1, s_Far = 1; static int s_Smooth = 1; static bool s_Glow = true, s_Sixty;
        public static Func<int> Limit; public static Action<int> SetLimit; public static Action Reload;      // the game's own frame rate limit, its change (kept in its file), and "read your file again"

        static DateTime Stamp() => File.Exists(Settings) ? File.GetLastWriteTimeUtc(Settings) : default;
        public static void Load()
        {
            var ini = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); s_Read = Stamp();
            try { if (File.Exists(Settings)) foreach (var l in File.ReadAllLines(Settings)) { int i = l.IndexOf('='); if (i > 0 && l[0] != ';' && l[0] != '#') ini[l.Substring(0, i).Trim()] = l.Substring(i + 1).Trim(); } } catch (IOException) { }
            float N(string key, float usual, float min, float max) => ini.TryGetValue(key, out var v) && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float n) ? Mathf.Clamp(n, min, max) : usual;
            bool On(string key, bool usual) => ini.TryGetValue(key, out var t) ? t.Equals("on", StringComparison.OrdinalIgnoreCase) : usual;
            s_Scale = N("scale", 1, .4f, 1); s_Far = N("shadows", 1, 0, 1); s_Smooth = Mathf.RoundToInt(N("smooth", 1, 1, 4)); s_Glow = On("glow", true); s_Sixty = On("fps_60", false); bool spread = On("cores", false); Cores.Set(spread); Outlines.On = On("outlines", true);
            s_On = On("overlay", false); s_Show.Clear(); foreach (var s in s_Stats) if (On("show_" + s, s_Usual.Contains(s))) s_Show.Add(s);
            Diary.Stretch(", then other settings"); Picture(); Diary.Write($"graphics: 3D at {s_Scale * 100:0} %, shadows {s_Far * 100:0} %, edge smoothing {s_Smooth}, glow {(s_Glow ? "on" : "off")}, outlines {(Outlines.On ? "on" : "off")}, small cores {(spread ? "used" : "left alone")}, overlay {(s_On ? string.Join(" ", s_Show) : "off")}"); Drop();
        }
        static DateTime s_Prefs; static string Prefs => Path.Combine(Application.persistentDataPath, "preferences.json"); static DateTime PrefsStamp() => File.Exists(Prefs) ? File.GetLastWriteTimeUtc(Prefs) : default;
        public static void Left() => s_Prefs = PrefsStamp();
        public static void Again() { if (s_Read != Stamp()) Load(); if (s_Prefs != default && s_Prefs != PrefsStamp()) { Reload?.Invoke(); Diary.Write("the game's settings were changed outside, read again"); } s_Prefs = default; }

        // ("fps_set" was the mark until build 7: build 1 could write it without the 60 reaching the game's file, which then stayed at 120.)
        // The game's scripts are ready: its limit goes to 60 once, unless the launcher has done that or the player chose already.
        public static void Ready()
        {
            if (Keep.Apart) { if (!s_Sixty && Limit() > 60) SetLimit(60); return; }      // the picture test's tour: only in its own copy
            try { if (!s_Sixty && Limit() > 60) SetLimit(60); if (!s_Sixty) { Directory.CreateDirectory(Path.GetDirectoryName(Settings)); File.AppendAllText(Settings, "fps_60 = on\r\n"); s_Read = Stamp(); s_Sixty = true; } } catch (IOException e) { Diary.Write("the 60 fps mark can't be written: " + e.Message); }
        }

        // ---- the picture ----
        static readonly Dictionary<UniversalRenderPipelineAsset, float> s_FullShadows = new Dictionary<UniversalRenderPipelineAsset, float>(); static Volume s_Calm;
        // Menus and texts are drawn at full size over the 3D picture, so only the 3D gets softer. Called again once the game's renderers are in use.
        public static void Picture()
        {
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset rp)) return; if (!s_FullShadows.TryGetValue(rp, out float far)) s_FullShadows[rp] = far = rp.shadowDistance;
            rp.renderScale = s_Scale; rp.shadowDistance = far * s_Far; rp.msaaSampleCount = s_Smooth;
            if (s_Calm == null && !s_Glow)      // a volume above all others that says "no glow"; the level's own ones stay as they are
            {
                var g = new GameObject("EnaPort no glow"); UnityEngine.Object.DontDestroyOnLoad(g); s_Calm = g.AddComponent<Volume>(); s_Calm.isGlobal = true; s_Calm.priority = 100000; var p = ScriptableObject.CreateInstance<VolumeProfile>(); p.Add<Bloom>().intensity.Override(0); s_Calm.sharedProfile = p;
            }
            if (s_Calm != null) s_Calm.enabled = !s_Glow;
        }

        // The game sets its limit at the start and with every change of its options; before that, 60. Never vertical sync: on a phone that would mean the screen's full rate.
        // Unity shows only every n-th refresh (Swappy): on a screen that stays at 90 or 144 Hz a limit of 60 would become 45 or 48. There Unity gets the next step above, and Wait() keeps the limit.
        static int s_Logged; static float s_LoggedHz, s_Pretend; static bool s_Mode; static float s_Since60; static double s_Next; static readonly System.Diagnostics.Stopwatch s_Watch = System.Diagnostics.Stopwatch.StartNew(); static bool s_Waits;
        public static float Rated => s_Hz;      // the screen, as last read
        public static void Pretend(float hz) => s_Pretend = hz;      // for tests: as if the screen had this rate
        static bool Phone => Application.platform == RuntimePlatform.Android || s_Pretend > 0;
        static void Hold()
        {
            QualitySettings.vSyncCount = 0; int now = Application.targetFrameRate; if (now != s_Set) s_Game = now <= 0 ? 60 : now;
            int want = Mathf.Min(120, s_Game), n = Mathf.Max(1, Mathf.FloorToInt(s_Hz / want + .02f)); if (Phone && s_Hz > want + 1) want = Mathf.RoundToInt(s_Hz / n);
            if (now != want || s_Set != want) Application.targetFrameRate = s_Set = want; int hz = s_Game <= 60 ? 60 : 0; float t = Time.realtimeSinceStartup;
            if (hz != s_Asks) { s_Asks = hz; s_Mode = false; s_Since60 = t; Screens(hz, false); }
            else if (hz == 60 && !s_Mode && s_Hz > 61 && t - s_Since60 > 3) { s_Mode = true; Screens(hz, true); }      // some makers pass over the first way of asking
            if (s_Logged != s_Game || Mathf.Abs(s_LoggedHz - s_Hz) > 1) { s_Logged = s_Game; s_LoggedHz = s_Hz; Diary.Write($"at most {s_Game} fps, screen {s_Hz:0} Hz{(want > s_Game + 1 ? $", Unity aims at {want} and we wait" : "")}"); }
            if (!s_Waits) { s_Waits = true; var loop = UnityEngine.LowLevel.PlayerLoop.GetCurrentPlayerLoop(); var first = new UnityEngine.LowLevel.PlayerLoopSystem { type = typeof(Speed), updateDelegate = Wait }; loop.subSystemList = new[] { first }.Concat(loop.subSystemList).ToArray(); UnityEngine.LowLevel.PlayerLoop.SetPlayerLoop(loop); }
        }
        // Before a frame begins, so its clock already knows about the wait. Where the screen's rate fits the limit this never waits: it allows 3 % more, and leaves the beat to the screen.
        static void Wait()
        {
            if (!Phone || s_Game > 120) return; double now = s_Watch.Elapsed.TotalMilliseconds, step = 1000.0 / (s_Set > s_Game + 1 ? s_Game : s_Game * 1.03);
            if (s_Next - now > 1 && s_Next - now < 100) System.Threading.Thread.Sleep((int)(s_Next - now)); now = s_Watch.Elapsed.TotalMilliseconds; s_Next = Math.Max(s_Next, now - 2) + step;
        }

        // The screen itself needs no 120 Hz for 60 pictures, and no boost at every touch (Android 15 and up).
        static void Screens(float hz, bool mode)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                var a = Activity();
                a.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    try { using var w = a.Call<AndroidJavaObject>("getWindow"); using var p = w.Call<AndroidJavaObject>("getAttributes"); p.Set("preferredRefreshRate", hz); p.Set("preferredDisplayModeId", mode ? Mode(a, hz) : 0); w.Call("setAttributes", p); if (s_Sdk >= 35) w.Call("setFrameRateBoostOnTouchEnabled", hz == 0); }
                    catch (Exception e) { Diary.Write("the screen's rate can't be set: " + e.Message); }
                }));
            }
            catch (Exception e) { Diary.Write("the screen's rate can't be set: " + e.Message); }
#endif
        }

        // ---- battery and heat: asked at most every 5 s ----
        public static int Charge = -1, Heat = -1; public static float Warm, Watts; public static bool Plugged; static float s_Asked = -99; public static float Asked => s_Asked;      // Watts: 0 = not known, or on a cable
        public static readonly string[] Heats = { "none", "light", "moderate", "severe", "critical", "emergency", "shutdown" };
        public static string HeatName => Heat < 0 ? "?" : Heats[Mathf.Min(Heat, 6)];
#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject s_Activity, s_Power, s_Battery; static int s_Sdk;
        static AndroidJavaObject Activity()
        {
            if (s_Activity != null) return s_Activity; using (var v = new AndroidJavaClass("android.os.Build$VERSION")) s_Sdk = v.GetStatic<int>("SDK_INT");
            using var p = new AndroidJavaClass("com.unity3d.player.UnityPlayer"); s_Activity = p.GetStatic<AndroidJavaObject>("currentActivity"); s_Power = s_Activity.Call<AndroidJavaObject>("getSystemService", "power"); s_Battery = s_Activity.Call<AndroidJavaObject>("getSystemService", "batterymanager"); return s_Activity;
        }
        // the screen's own mode with this rate, at the size it has now; 0: none
        static int Mode(AndroidJavaObject a, float hz)
        {
            using var m = a.Call<AndroidJavaObject>("getWindowManager"); using var d = m.Call<AndroidJavaObject>("getDefaultDisplay"); using var now = d.Call<AndroidJavaObject>("getMode"); int w = now.Call<int>("getPhysicalWidth"), h = now.Call<int>("getPhysicalHeight"), id = 0; var all = d.Call<AndroidJavaObject[]>("getSupportedModes");
            foreach (var x in all) using (x) if (id == 0 && x.Call<int>("getPhysicalWidth") == w && x.Call<int>("getPhysicalHeight") == h && Mathf.Abs(x.Call<float>("getRefreshRate") - hz) < 1) id = x.Call<int>("getModeId");
            Diary.Write($"the screen stayed faster than {hz:0} Hz, asked for its mode {id} of {all.Length}"); return id;
        }
        static float Rate()
        {
            try { var a = Activity(); using var m = a.Call<AndroidJavaObject>("getWindowManager"); using var d = m.Call<AndroidJavaObject>("getDefaultDisplay"); return d.Call<float>("getRefreshRate"); } catch (Exception) { return Screen.currentResolution.refreshRate; }
        }
        public static void Ask()
        {
            if (Time.realtimeSinceStartup - s_Asked < 5) return; s_Asked = Time.realtimeSinceStartup;
            try
            {
                var a = Activity(); using var f = new AndroidJavaObject("android.content.IntentFilter", "android.intent.action.BATTERY_CHANGED"); using var b = a.Call<AndroidJavaObject>("registerReceiver", null, f);
                Charge = b.Call<int>("getIntExtra", "level", -1); Warm = b.Call<int>("getIntExtra", "temperature", 0) / 10f; Plugged = b.Call<int>("getIntExtra", "plugged", 0) != 0; int mv = b.Call<int>("getIntExtra", "voltage", 0); if (s_Sdk >= 29) Heat = s_Power.Call<int>("getCurrentThermalStatus");
                float now = Mathf.Abs((float)s_Battery.Call<int>("getIntProperty", 2)); if (now > 20000) now /= 1000; Watts = Plugged || now > 15000 ? 0 : now * mv / 1e6f;      // some makers give mA instead of microamperes
            }
            catch (Exception e) { if (Charge != -2) Diary.Write("battery and heat can't be read: " + e.Message); Charge = -2; }
        }
#else
        static float Rate() => Screen.currentResolution.refreshRate;
        public static void Ask() { }
#endif

        // ---- the overlay ----
        static GameObject s_Ui; static Text s_Text; static RectTransform s_Box; static Vector2 s_Size; static Rect s_Area; static readonly float[] s_Frames = new float[600], s_Sorted = new float[600]; static int s_At, s_Filled;
        static float s_Since, s_Slowest, s_Low; static int s_Count, s_Gpus, s_Main0; static double s_Gpu, s_Main; static float s_Slow; static string s_Cpu = "?", s_Memory = "?", s_Clock = ""; static long s_Ticks; static int s_Cores = 1; static readonly StringBuilder s_Out = new StringBuilder();
        public static string Shown => s_Text == null ? "" : s_Text.text;      // for tests

        static void Drop() { if (s_Ui != null) UnityEngine.Object.Destroy(s_Ui); s_Ui = null; s_Text = null; s_At = s_Filled = s_Count = s_Gpus = 0; s_Gpu = 0; s_Slowest = 0; s_Since = s_Slow = Time.realtimeSinceStartup; s_Ticks = 0; }
        public static void Tick()
        {
            if (Time.frameCount % 60 == 0) s_Hz = Mathf.Max(30, s_Pretend > 0 ? s_Pretend : Rate()); Hold(); if (!s_On) return;
            if (s_Ui == null || s_Size != new Vector2(Screen.width, Screen.height) || s_Area != Screen.safeArea) Build();
            float dt = Time.unscaledDeltaTime * 1000, now = Time.realtimeSinceStartup; s_Frames[s_At] = dt; s_At = (s_At + 1) % s_Frames.Length; s_Filled = Math.Min(s_Filled + 1, s_Frames.Length); s_Count++; if (dt > s_Slowest) s_Slowest = dt; if (Diary.Gpu > 0) { s_Gpu += Diary.Gpu; s_Gpus++; }
            if (now - s_Since < .5f) return; float fps = s_Count / (now - s_Since);
            if (now - s_Slow >= 2 || s_Ticks == 0) Rarely(now);
            s_Out.Clear(); void Add(string s) { if (s_Out.Length > 0) s_Out.Append('\n'); s_Out.Append(s); }
            if (s_Show.Contains("fps")) Add($"{fps:0} fps"); if (s_Show.Contains("slowest")) Add($"slowest {s_Slowest:0.0} ms"); if (s_Show.Contains("low")) Add($"1% low {s_Low:0} fps"); if (s_Show.Contains("cpu")) Add("processor " + s_Cpu);
            if (s_Show.Contains("gpu")) Add($"graphics {(s_Gpus > 0 ? (s_Gpu / s_Gpus).ToString("0.0") : "?")} ms{s_Clock}"); if (s_Show.Contains("res")) Add($"{Screen.width}x{Screen.height}{(s_Scale < 1 ? $", 3D {s_Scale * 100:0} %" : "")}, {s_Hz:0} Hz"); if (s_Show.Contains("memory")) Add("memory " + s_Memory);
            if (s_Show.Contains("temp")) Add(Warm > 0 ? $"battery {Warm:0.0} °C{(Heat > 0 ? ", slowed: " + HeatName : "")}" : "battery ? °C"); if (s_Show.Contains("power")) Add(Plugged ? "on a cable" : Watts > 0 ? $"{Watts:0.0} W, {Charge} %" : "? W");
            s_Text.text = s_Out.ToString(); s_Box.sizeDelta = new Vector2(s_Text.preferredWidth, s_Text.preferredHeight) + Vector2.one * 14 * Unit; s_Since = now; s_Count = s_Gpus = 0; s_Gpu = 0; s_Slowest = 0;
        }
        public static string Look() { var rp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; return rp == null ? "no pipeline" : $"picture: 3D at {rp.renderScale}, shadows to {rp.shadowDistance} m, edge smoothing {rp.msaaSampleCount}, glow {VolumeManager.instance.stack?.GetComponent<Bloom>()?.intensity.value}"; }
        static float Unit => Screen.height / 1080f;

        // every 2 s: what costs a file or a sort
        static void Rarely(float now)
        {
            Ask(); Array.Copy(s_Frames, s_Sorted, s_Filled); Array.Sort(s_Sorted, 0, s_Filled); int worst = Math.Max(1, s_Filled / 100); float sum = 0; for (int i = 1; i <= worst; i++) sum += s_Sorted[s_Filled - i]; s_Low = sum > 0 ? 1000 * worst / sum : 0;
            try
            {
                if (s_Show.Contains("cpu"))
                {
                    var l = File.ReadAllText("/proc/self/stat"); var w = l.Substring(l.LastIndexOf(')') + 2).Split(' '); long t = long.Parse(w[11]) + long.Parse(w[12]); double main = Timer.Busy(); int f = Time.frameCount;      // both in 1/100 s; the share is of all cores
                    if (s_Ticks > 0) s_Cpu = $"{(t - s_Ticks) / (now - s_Slow) / Math.Max(1, SystemInfo.processorCount):0} %, main {(main - s_Main) / Math.Max(1, f - s_Main0):0.0} ms"; s_Ticks = t; s_Main = main; s_Main0 = f;
                }
                else s_Ticks = 1;
                if (s_Show.Contains("memory")) s_Memory = $"{Mb("/proc/self/status", "VmRSS:")} MB, {Mb("/proc/meminfo", "MemAvailable:")} free";
            }
            catch (Exception) { s_Ticks = 1; }
            try { if (s_Show.Contains("gpu")) s_Clock = $" at {long.Parse(File.ReadAllText("/sys/class/kgsl/kgsl-3d0/devfreq/cur_freq")) / 1000000} MHz"; } catch (Exception) { s_Clock = ""; }      // Adreno only
            s_Slow = now;
        }
        static string Mb(string file, string name) { var l = File.ReadLines(file).FirstOrDefault(x => x.StartsWith(name, StringComparison.Ordinal)); return l == null ? "?" : (long.Parse(new string(l.Where(char.IsDigit).ToArray())) >> 10).ToString(); }

        static void Build()
        {
            if (s_Ui != null) UnityEngine.Object.Destroy(s_Ui); s_Size = new Vector2(Screen.width, Screen.height); s_Area = Screen.safeArea; Touch.StatsPlace(out var at, out float size);      // the corner of the screen it is nearest to is the corner it grows from
            s_Ui = new GameObject("EnaPort speed"); UnityEngine.Object.DontDestroyOnLoad(s_Ui); var c = s_Ui.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 32766;
            var pivot = new Vector2(at.x < Screen.width / 2f ? 0 : 1, at.y < Screen.height / 2f ? 0 : 1); var g = new GameObject("box"); g.transform.SetParent(s_Ui.transform, false); var i = g.AddComponent<Image>(); i.color = new Color(0, 0, 0, .5f); i.raycastTarget = false; s_Box = i.rectTransform; s_Box.pivot = pivot; s_Box.position = at; s_Box.sizeDelta = Vector2.zero;
            var o = new GameObject("text"); o.transform.SetParent(g.transform, false); s_Text = o.AddComponent<Text>(); s_Text.font = Resources.GetBuiltinResource<Font>("Arial.ttf"); s_Text.fontSize = Mathf.RoundToInt(28 * size * Unit); s_Text.color = Color.white; s_Text.raycastTarget = false; s_Text.horizontalOverflow = HorizontalWrapMode.Overflow; s_Text.verticalOverflow = VerticalWrapMode.Overflow;
            s_Text.alignment = pivot.x == 0 ? TextAnchor.UpperLeft : TextAnchor.UpperRight; var r = s_Text.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = Vector2.one * 7 * Unit; r.offsetMax = -Vector2.one * 7 * Unit;
        }
        public static void Moved() { if (s_Ui != null) Build(); }      // the layout was changed
    }
}
