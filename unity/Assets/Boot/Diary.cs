using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.SceneManagement;

namespace EnaPort
{
    // The log a player can send (launcher, "Help"): <files>/logs/game-<date>.txt, one per start, the newest eight are kept. What the phone is, every "ENA" line, each error once with where it came from,
    // what the player did, a line about speed and memory every 30 s, and freezes, which a thread of its own notices. A log without "closed" at its end means that the game crashed or Android ended it.
    // Written by that thread, so the game never waits for the storage. Nothing about the owner goes in: no names, no accounts. GPL-3.0-or-later.
    public static class Diary
    {
        const int Keep = 8, MaxBytes = 4 << 20, Every = 30;
        static readonly ConcurrentQueue<string> s_Lines = new ConcurrentQueue<string>(); static readonly AutoResetEvent s_New = new AutoResetEvent(false); static readonly System.Diagnostics.Stopwatch s_Clock = System.Diagnostics.Stopwatch.StartNew();
        static string s_File, s_Last = "", s_Scene = "", s_Mode = ""; static long s_Frame; static volatile bool s_Away, s_Closed;      // s_Frame: when the last frame was, in ms
        public static Func<string> Where = () => "";      // the player's place and what they aim at, set by GameStart

        public static void Start()
        {
            if (s_File != null) return;
            try
            {
                var dir = Path.Combine(Application.persistentDataPath, "logs"); Directory.CreateDirectory(dir);
                foreach (var f in Directory.GetFiles(dir, "game-*.txt").OrderByDescending(f => f, StringComparer.Ordinal).Skip(Keep - 1)) File.Delete(f);
                s_File = Path.Combine(dir, "game-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".txt");
            }
            catch (Exception e) { Debug.Log("ENA log: no file, " + e.Message); return; }
            Application.logMessageReceivedThreaded += Heard; Application.lowMemory += () => Write("Android says memory is running low; " + Memory()); Application.quitting += () => { Stretch(", the end"); Write("closed"); s_Closed = true; s_New.Set(); };
            SceneManager.sceneLoaded += (s, m) => { if (m == LoadSceneMode.Single) { Stretch(", then the next level"); s_Wait = Time.realtimeSinceStartup + 3; s_Since = -1; } s_Scene = s.name; Write($"level {s.name} is there ({m}); {Memory()}"); }; SceneManager.sceneUnloaded += s => Write("level left: " + s.name);
            Volatile.Write(ref s_Frame, s_Clock.ElapsedMilliseconds); Head(); new Thread(Work) { IsBackground = true, Name = "EnaDiary", Priority = System.Threading.ThreadPriority.BelowNormal }.Start();
        }

        public static void Write(string s)
        {
            if (s_File == null) return; s_Last = s; s_Lines.Enqueue($"{DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)} {s}"); s_New.Set();
        }

        static void Head()
        {
            string app = Application.version;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var p = new AndroidJavaClass("com.unity3d.player.UnityPlayer"); var a = p.GetStatic<AndroidJavaObject>("currentActivity"); using var info = a.Call<AndroidJavaObject>("getPackageManager").Call<AndroidJavaObject>("getPackageInfo", a.Call<string>("getPackageName"), 0);
                app += $" (build {info.Get<int>("versionCode")})";
            }
            catch (Exception e) { Write("no app details: " + e.Message); }
#endif
            Write($"BBQ Port {app}, {DateTime.Now.ToString("yyyy-MM-dd zzz", CultureInfo.InvariantCulture)}");
            Write($"phone: {SystemInfo.deviceModel}, {SystemInfo.operatingSystem}, {SystemInfo.processorType} x{SystemInfo.processorCount}, {SystemInfo.systemMemorySize} MB");
            Write($"graphics: {SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceVersion}, {SystemInfo.graphicsMemorySize} MB; ASTC {SystemInfo.SupportsTextureFormat(TextureFormat.ASTC_6x6)}, biggest picture {SystemInfo.maxTextureSize}");
            Write("formats (R draw, B mix, L smooth, S read): " + string.Join(", ", new[] { GraphicsFormat.B10G11R11_UFloatPack32, GraphicsFormat.R16G16B16A16_SFloat, GraphicsFormat.R16_SFloat, GraphicsFormat.R32_SFloat, GraphicsFormat.R8G8B8A8_SRGB, GraphicsFormat.D32_SFloat_S8_UInt, GraphicsFormat.D24_UNorm_S8_UInt }.Select(f => $"{f} {(SystemInfo.IsFormatSupported(f, FormatUsage.Render) ? "R" : "")}{(SystemInfo.IsFormatSupported(f, FormatUsage.Blend) ? "B" : "")}{(SystemInfo.IsFormatSupported(f, FormatUsage.Linear) ? "L" : "")}{(SystemInfo.IsFormatSupported(f, FormatUsage.Sample) ? "S" : "")}")));
            Write($"screen: {Screen.width}x{Screen.height} at {Screen.currentResolution.refreshRate} Hz, {Screen.dpi:0} dpi, usable {Screen.safeArea}, {Screen.orientation}"); Write("at the start: " + Memory() + Heat());
        }

        // ---- what the engine and the game say ----
        static readonly Dictionary<string, int> s_Heard = new Dictionary<string, int>(); static int s_Again;
        static void Heard(string m, string at, LogType t)
        {
            m ??= ""; if (m.StartsWith("ENA", StringComparison.Ordinal)) { Write(Short(m.Substring(4), 1200)); return; }
            bool bad = t == LogType.Error || t == LogType.Exception || t == LogType.Assert; string key = Short(m, 160); int n;
            lock (s_Heard) { if (!s_Heard.TryGetValue(key, out n) && s_Heard.Count >= 1500) return; s_Heard[key] = n + 1; if (n > 0) { if (bad) s_Again++; return; } }
            Write($"{(bad ? "ERROR " + t : t == LogType.Warning ? "warning" : "game")}: {Short(m, bad ? 600 : 240)}{(bad && !string.IsNullOrEmpty(at) ? "\n    " + Short(at.Trim().Replace("\n", "\n    "), 1600, true) : "")}");
        }
        static string Short(string s, int n, bool lines = false) { if (!lines) s = s.Replace('\n', ' ').Replace("\r", ""); return s.Length > n ? s.Substring(0, n) + " ..." : s; }

        // ---- what the player does (Touch) ----
        static readonly Dictionary<string, int> s_Pressed = new Dictionary<string, int>(); static int s_Taps;
        public static void Press(string what, Vector2 at)
        {
            if (s_File == null) return; s_Pressed[what] = s_Pressed.TryGetValue(what, out int n) ? n + 1 : 1;
            if (what == "interact") Write("TALK pressed, " + Safe(Where)); else if (what == "tap" && s_Taps++ < 40) Write($"tap at {at.x:0},{Screen.height - at.y:0} ({s_Mode})");
        }
        public static void Mode(string mode) { if (s_File == null || mode == s_Mode) return; Write($"now {mode} (was {s_Mode}){(mode == "talk" || s_Mode == "talk" ? ", " + Safe(Where) : "")}"); s_Mode = mode; }
        static string Safe(Func<string> f) { try { return f(); } catch (Exception e) { return "? " + e.Message; } }

        // ---- speed: called every frame ----
        static float s_Since = -1, s_Most, s_Wait;      // s_Wait: the first 3 s of a level are loading, not playing
        static int s_Count, s_Over33, s_Over50, s_Over100, s_Gpus; static double s_Busy, s_Gpu; static readonly FrameTiming[] s_Timing = new FrameTiming[1]; static int s_Told;
        public static float Gpu;      // the graphics chip's time for the last picture it reported, ms; 0 = none
        public static void Tick()
        {
            if (s_File == null) return; Volatile.Write(ref s_Frame, s_Clock.ElapsedMilliseconds); float now = Time.realtimeSinceStartup, dt = Time.unscaledDeltaTime; if (dt > .5f && s_Told++ < 200) Write($"hitch: one frame took {dt * 1000:0} ms"); if (now < s_Wait) return; if (s_Since < 0) { Clear(now); return; }
            s_Count++; if (dt > s_Most) s_Most = dt; if (dt > .0334f) s_Over33++; if (dt > .05f) s_Over50++; if (dt > .1f) s_Over100++;
            FrameTimingManager.CaptureFrameTimings(); if (FrameTimingManager.GetLatestTimings(1, s_Timing) == 1 && s_Timing[0].gpuFrameTime > 0) { Gpu = (float)s_Timing[0].gpuFrameTime; s_Gpu += Gpu; s_Gpus++; } else Gpu = 0;
            if (now - s_Since < Every) return; Stretch("");
        }
        // One line about the time since the last one: every 30 s, and also when a level or a setting changes, the player leaves, or the game ends, so that short tries count too.
        public static void Stretch(string why)
        {
            float now = Time.realtimeSinceStartup; if (s_File == null || s_Since < 0 || s_Count == 0 || now - s_Since < 2) { if (s_Since >= 0) Clear(now); return; } int again; lock (s_Heard) { again = s_Again; s_Again = 0; }
            Write($"{s_Scene}, {s_Mode}, {now - s_Since:0} s{why}: {s_Count / (now - s_Since):0} fps, slowest {s_Most * 1000:0} ms, over 33/50/100 ms: {s_Over33}/{s_Over50}/{s_Over100}; processor {(Timer.Busy() - s_Busy) / s_Count:0.0} ms, graphics {(s_Gpus > 0 ? (s_Gpu / s_Gpus).ToString("0.0") : "?")} ms a frame; copies: {(Screens.Copies == "" ? "none" : Screens.Copies)}, far sky: {FarSky.Last}; {Memory()}{Heat()}; {Safe(Videos.Playing)}{Safe(Where)}; pressed: {(s_Pressed.Count == 0 ? "nothing" : string.Join(", ", s_Pressed.Select(p => p.Key + " " + p.Value)))}{(again > 0 ? $"; {again} errors again" : "")}");
            s_Cost = (s_Scene, s_Count); s_New.Set(); Clear(now);
        }
        static void Clear(float now) { s_Since = now; s_Most = 0; s_Count = s_Over33 = s_Over50 = s_Over100 = s_Gpus = s_Taps = 0; s_Gpu = 0; s_Busy = Timer.Busy(); s_Pressed.Clear(); }
        static long s_Left;
        public static void Away(bool away)
        {
            if (s_File == null || away == s_Away) return; if (away) { Stretch(", then left"); s_Left = s_Clock.ElapsedMilliseconds; Write("left for another app"); } else { Volatile.Write(ref s_Frame, s_Clock.ElapsedMilliseconds); Write($"back after {(s_Clock.ElapsedMilliseconds - s_Left) / 1000} s; {Memory()}"); s_Since = -1; } s_Away = away;
        }

        // ---- memory and heat ----
        static string Memory()
        {
            string Kb(string file, string name) { try { var l = File.ReadLines(file).FirstOrDefault(x => x.StartsWith(name, StringComparison.Ordinal)); return l == null ? "?" : (long.Parse(new string(l.Where(char.IsDigit).ToArray())) >> 10).ToString(); } catch (Exception) { return "?"; } }
            return $"memory {Kb("/proc/self/status", "VmRSS:")} MB + {Kb("/proc/self/status", "VmSwap:")} swapped, {Kb("/proc/meminfo", "MemAvailable:")} free on the phone";
        }
        static string Heat() { Speed.Ask(); return Speed.Charge < 0 ? "" : $", battery {Speed.Charge} % at {Speed.Warm:0.0} C{(Speed.Plugged ? " on a cable" : Speed.Watts > 0 ? $", {Speed.Watts:0.0} W" : "")}, slowed by heat: {Speed.HeatName}"; }

        // ---- what each thread costs, from Linux's own books: worked, and ready to work while all cores were taken. Read by the log's own thread, from one speed line to the next ----
        static (string scene, int frames)? s_Told2; static (string scene, int frames)? s_Cost { get { lock (s_Heard) return s_Told2; } set { lock (s_Heard) s_Told2 = value; } }
        static Dictionary<string, (string name, long ran, long stood)> s_Books = new Dictionary<string, (string, long, long)>();
        static string Costs(int frames)
        {
            try
            {
                if (!Directory.Exists("/proc/self/task")) return ""; var now = new Dictionary<string, (string name, long ran, long stood)>(); var sums = new Dictionary<string, (double ran, double stood)>(); double all = 0, stood = 0;
                foreach (var d in Directory.GetDirectories("/proc/self/task"))
                {
                    try { var w = File.ReadAllText(d + "/schedstat").Split(' '); now[d] = (s_Books.TryGetValue(d, out var b) ? b.name : File.ReadAllText(d + "/comm").Trim(), long.Parse(w[0]), long.Parse(w[1])); } catch (IOException) { continue; }      // it has just ended
                    var n = now[d]; s_Books.TryGetValue(d, out var o); double x = (n.ran - o.ran) / 1e6 / frames, y = (n.stood - o.stood) / 1e6 / frames; all += x; stood += y; sums.TryGetValue(n.name, out var k); sums[n.name] = (k.ran + x, k.stood + y);
                }
                bool first = s_Books.Count == 0; s_Books = now; return first ? "" : string.Join(", ", sums.OrderByDescending(k => k.Value.ran + k.Value.stood).Take(9).Select(k => $"{k.Key} {k.Value.ran:0.0}+{k.Value.stood:0.0}")) + $"; all {all:0.0}+{stood:0.0}";
            }
            catch (Exception e) { return "? " + e.Message; }
        }

        // How fast the cores run, looked at every 2.5 s: a warm phone holds them down long before Android calls it "slowed by heat", and then every thread takes longer for the same work.
        static string[] s_Policies; static long[] s_Now, s_May, s_Can; static readonly Dictionary<int, int> s_On = new Dictionary<int, int>(); static int s_Looks; static string s_Cores = "/sys/devices/system/cpu/cpufreq";
        static void Clocks()
        {
            try
            {
                if (s_Policies == null) { s_Policies = Directory.Exists(s_Cores) ? Directory.GetDirectories(s_Cores, "policy*").OrderBy(p => int.Parse(Path.GetFileName(p).Substring(6))).ToArray() : new string[0]; s_Now = new long[s_Policies.Length]; s_May = new long[s_Policies.Length]; s_Can = new long[s_Policies.Length]; }
                if (s_Policies.Length == 0) return; for (int i = 0; i < s_Policies.Length; i++) { long Get(string n) => long.Parse(File.ReadAllText(s_Policies[i] + "/" + n)); s_Now[i] += Get("scaling_cur_freq"); s_May[i] += Get("scaling_max_freq"); s_Can[i] = Get("cpuinfo_max_freq"); }
                s_Looks++; foreach (var b in s_Books) if (b.Value.name == "UnityMain") { string s = File.ReadAllText(b.Key + "/stat"); int cpu = int.Parse(s.Substring(s.LastIndexOf(')') + 2).Split(' ')[36]); s_On.TryGetValue(cpu, out int k); s_On[cpu] = k + 1; break; }
            }
            catch (Exception) { s_Policies = new string[0]; }      // not every phone lets an app read this
        }
        static string ClockReport()
        {
            if (s_Looks == 0) return ""; int n = s_Looks; string o = string.Join(", ", s_Policies.Select((p, i) => $"from core {Path.GetFileName(p).Substring(6)} {s_Now[i] / n / 1e6:0.00} (allowed {s_May[i] / n / 1e6:0.00} of {s_Can[i] / 1e6:0.00})")) + "; main thread seen on core " + string.Join(", ", s_On.OrderByDescending(x => x.Value).Take(5).Select(x => $"{x.Key} {x.Value}x"));
            Array.Clear(s_Now, 0, s_Now.Length); Array.Clear(s_May, 0, s_May.Length); s_On.Clear(); s_Looks = 0; return o;
        }

        // ---- the thread ----
        static readonly Regex s_Account = new Regex(@"7656119\d{10}");      // a Steam account's number, should the game ever print one
        static void Work()
        {
            long size = 0; bool frozen = false; long told = 0, looked = -9999;
            while (true)
            {
                s_New.WaitOne(s_Away ? 60000 : 2500); if (!s_Away) Clocks(); if (!s_Away && s_Clock.ElapsedMilliseconds - looked > 2400) { looked = s_Clock.ElapsedMilliseconds; Cores.Look(); } var cost = s_Cost; if (cost != null) { s_Cost = null; var l = Costs(cost.Value.frames); if (l != "") s_Lines.Enqueue($"{DateTime.Now:HH:mm:ss.fff} {cost.Value.scene}, threads, ms a frame worked + waited for a free core: {l}"); string g = ClockReport(); if (g != "") s_Lines.Enqueue($"{DateTime.Now:HH:mm:ss.fff} {cost.Value.scene}, clocks in GHz: {g}"); string c = Cores.Report(); if (c != "") s_Lines.Enqueue($"{DateTime.Now:HH:mm:ss.fff} cores: {c}"); }
                long still = s_Clock.ElapsedMilliseconds - Volatile.Read(ref s_Frame);
                if (!s_Away && !s_Closed && still > 5000 && (!frozen || still - told > 30000)) { var last = s_Last; frozen = true; told = still; s_Lines.Enqueue($"{DateTime.Now:HH:mm:ss.fff} FROZEN: no new frame for {still / 1000} s in {s_Scene}, {s_Mode}. Last line: {Short(last, 200)}. Threads: {Threads()}"); }
                else if (frozen && still < 1000) { frozen = false; told = 0; s_Lines.Enqueue($"{DateTime.Now:HH:mm:ss.fff} goes on"); }
                if (s_Lines.IsEmpty || size > MaxBytes) { while (size > MaxBytes && s_Lines.TryDequeue(out _)) { } if (s_Closed) return; continue; }
                var b = new StringBuilder(); while (s_Lines.TryDequeue(out var l)) b.Append(s_Account.Replace(l, "(account)")).Append('\n');
                if (size + b.Length > MaxBytes) b.Append("the log is full\n");
                try { File.AppendAllText(s_File, b.ToString()); } catch (Exception) { }      // no room, for one: the game goes on
                size += b.Length; if (s_Closed && s_Lines.IsEmpty) return;
            }
        }
        // which threads work (R) or wait for storage (D), and what the main thread does
        static string Threads()
        {
            try
            {
                var all = new List<string>(); int n = 0;
                foreach (var d in Directory.GetDirectories("/proc/self/task")) { string s; try { s = File.ReadAllText(d + "/stat"); } catch (IOException) { continue; } n++; int i = s.IndexOf('('), j = s.LastIndexOf(')'); string name = s.Substring(i + 1, j - i - 1), state = s.Substring(j + 2, 1); if (state != "S" || name.StartsWith("UnityMain", StringComparison.Ordinal) || name.StartsWith("UnityGfx", StringComparison.Ordinal)) all.Add(name + " " + state); }
                return $"{n}, of them {string.Join(", ", all.Take(25))}";
            }
            catch (Exception e) { return "? " + e.Message; }
        }
    }
}
