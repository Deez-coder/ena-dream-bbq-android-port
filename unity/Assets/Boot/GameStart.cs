using UnityEngine.Experimental.Rendering;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace EnaPort
{
    // Starts the game the way its PC player does: shared data, start-up methods, first scene. <files>/play holds the converter's bundles, start.txt (the first scene's name),
    // the game's RuntimeInitializeOnLoads.json and list.txt (its DLLs). Log lines start with "ENA play". Method from an earlier port by the author. GPL-3.0-or-later.
    public sealed class GameStart : MonoBehaviour
    {
        static string Arg(string n) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        internal static string Dir => Arg("-play") ?? Path.Combine(Application.persistentDataPath, "play");
        public static bool Wanted => File.Exists(Path.Combine(Dir, "start.txt"));
        static void Log(string s) => Debug.Log("ENA play: " + s);
        // where memory grows during the start (Heap: script memory held / in use; engine: Unity's own)
        static void Mark(string at) { if (File.Exists(Path.Combine(Dir, "measure.txt")) || Application.platform == RuntimePlatform.WindowsPlayer) Log($"memory at {at}: script heap {UnityEngine.Profiling.Profiler.GetMonoHeapSizeLong() >> 20} in use {UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() >> 20}, engine {UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() >> 20} in use {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() >> 20} MB"); }

        // Resources.Load and Shader.Find look in the converted data first.
        sealed class Data : ResourcesAPI
        {
            public AssetBundle Res; public readonly Dictionary<string, Shader> Shaders = new Dictionary<string, Shader>(); readonly HashSet<string> m_Told = new HashSet<string>();
            void Tell(string s) { if (m_Told.Add(s)) Log(s); }
            protected override UnityEngine.Object Load(string path, Type type)
            {
                var o = Res != null ? Res.LoadAsset("res/" + path.ToLowerInvariant(), type) : null; if (o == null) o = base.Load(path, type);
                if (o == null) Tell($"not in Resources: {path} ({type.Name})"); return o;
            }
            protected override ResourceRequest LoadAsync(string path, Type type) => Res != null && Res.Contains("res/" + path.ToLowerInvariant()) ? Res.LoadAssetAsync("res/" + path.ToLowerInvariant(), type) : base.LoadAsync(path, type);
            protected override UnityEngine.Object[] LoadAll(string path, Type type)
            {
                string p = ("res/" + path.ToLowerInvariant()).TrimEnd('/');
                return Res.GetAllAssetNames().Where(n => n == p || n.StartsWith(p + "/", StringComparison.Ordinal)).Distinct().SelectMany(n => Res.LoadAssetWithSubAssets(n, type)).Distinct().Concat(base.LoadAll(path, type)).ToArray();
            }
            protected override Shader FindShaderByName(string name)
            {
                if (Shaders.TryGetValue(name, out var s)) return s;
                s = base.FindShaderByName(name); if (s != null) return s;
                Tell("shader not here: " + name); return Shaders.TryGetValue("EnaPort/Nothing", out s) ? s : null;      // a material without a shader throws
            }
        }

#pragma warning disable 0649
        [Serializable] class Method { public string assemblyName, nameSpace, className, methodName; public int loadTypes; }
        [Serializable] class Methods { public Method[] root; }
#pragma warning restore 0649
        Method[] m_Methods = new Method[0];
        void Run(int when)
        {
            int ok = 0;
            foreach (var m in m_Methods.Where(m => m.loadTypes == when))
                try
                {
                    var t = Type.GetType((string.IsNullOrEmpty(m.nameSpace) ? "" : m.nameSpace + ".") + m.className + ", " + m.assemblyName, true);
                    t.GetMethod(m.methodName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Invoke(null, null); ok++; Mark("  " + m.className + "." + m.methodName);
                }
                catch (Exception e) { var x = e.InnerException ?? e; Log($"FAIL start-up method {m.className}.{m.methodName}: {x}"); }
            Log($"start-up methods (type {when}): {ok} run");
        }

        readonly Dictionary<string, int> m_Errors = new Dictionary<string, int>(), m_Told = new Dictionary<string, int>();
        void OnLog(string m, string at, LogType t)
        {
            if (m.StartsWith("ENA", StringComparison.Ordinal) || t == LogType.Log || t == LogType.Warning && !m.Contains("script")) return;
            var from = string.Join(" < ", (at ?? "").Split('\n').Where(l => l.Length > 1 && !l.StartsWith("UnityEngine.Debug", StringComparison.Ordinal)).Take(4).Select(l => l.Split('(')[0].Trim()));
            var k = (m.Length > 260 ? m.Substring(0, 260) : m).Replace('\n', ' ') + " @ " + from; lock (m_Errors) m_Errors[k] = m_Errors.TryGetValue(k, out int n) ? n + 1 : 1;
        }
        void Errors()
        {
            lock (m_Errors) foreach (var e in m_Errors.Where(e => !m_Told.ContainsKey(e.Key)).OrderByDescending(e => e.Value).Take(50)) { m_Told[e.Key] = 1; Log($"error {e.Value}x {e.Key}"); }
        }

        static AssetBundleCreateRequest Open(string file)      // the DLLs and the data come from the same copy of the game, so Unity's check of script fields isn't needed
        {
            var r = AssetBundle.LoadFromFileAsync(file);
            typeof(AssetBundleCreateRequest).GetMethod("DisableCompatibilityChecks", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(r, null); return r;
        }

        // Test runs on the PC make no sound (a file sound.txt in the play folder: they do). The sound itself is worked out as always, only the last mixer is muted
        static void Quiet()
        {
            try
            {
                var run = AppDomain.CurrentDomain.GetAssemblies().Select(x => x.GetType("FMODUnity.RuntimeManager")).First(t => t != null); var core = run.GetProperty("CoreSystem").GetValue(null); var a = new object[] { null };
                var r1 = core.GetType().GetMethod("getMasterChannelGroup").Invoke(core, a); var r2 = a[0].GetType().GetMethod("setMute").Invoke(a[0], new object[] { true }); Log($"test run without sound: {r1}, {r2}");
            }
            catch (Exception e) { Log("FAIL muting: " + (e.InnerException ?? e).Message); }
        }

        IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject); Diary.Start(); string test = Check.Wanted(); Keep.Start(Tour.Is(test)); Supporter.Start(Dir, Log); if (Tour.Is(test)) Tour.Begin();      // locked from the first moment, not only once the level is there
             Application.targetFrameRate = 60; Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None); Application.SetStackTraceLogType(LogType.Warning, StackTraceLogType.None); Speed.Load(); Screen.sleepTimeout = SleepTimeout.NeverSleep; Application.logMessageReceivedThreaded += OnLog;
            bool pc = Application.platform == RuntimePlatform.WindowsPlayer; float t0 = Time.realtimeSinceStartup; var api = new Data();
            Log($"{SystemInfo.graphicsDeviceType}, {SystemInfo.graphicsDeviceName}, {Screen.width}x{Screen.height}, files in {Application.persistentDataPath}");
            Mark("start"); if (!pc) Boot.LoadDlls();      // in the Windows player they are in its own folder (tools/viewer-pc.sh)
            Mark("game code loaded");
            string shaders = Path.Combine(Dir, "shaders");
            if (File.Exists(shaders))
            {
                foreach (var s in AssetBundle.LoadFromFile(shaders).LoadAllAssets<Material>().Select(m => m.shader).Distinct()) api.Shaders[s.name] = s;
                foreach (var l in File.ReadAllLines(Path.Combine(Dir, "shaders.txt")).Select(l => l.Split('\t')).Where(l => l.Length == 2)) if (api.Shaders.TryGetValue(l[1], out var to)) api.Shaders[l[0]] = to;
            }
            Mark("shaders"); string first = File.ReadAllText(Path.Combine(Dir, "start.txt")).Trim(); var open = new List<AssetBundle>();
            foreach (var f in File.ReadAllLines(Path.Combine(Dir, "data.txt")).Concat(File.ReadAllLines(Path.Combine(Dir, "scenes.txt"))).Where(l => l != ""))
            {
                // the switch in Open is set just after Unity started reading: a fast disk can be quicker, then Unity refuses the file. Trying again helps.
                AssetBundle b = null; for (int i = 0; i < 20 && b == null; i++) { var r = Open(Path.Combine(Dir, f)); yield return r; b = r.assetBundle; if (b == null) Log($"refused, trying again: {f}"); }
                if (b == null) { Log("FAIL bundle " + f); yield break; } open.Add(b); if (f == "data-resources-assets") api.Res = b;
            }
            if (api.Res == null) { Log("FAIL no Resources"); yield break; }
            foreach (var b in open.Where(b => !b.isStreamedSceneAssetBundle)) foreach (var n in b.GetAllAssetNames().Where(n => n.StartsWith("shader/", StringComparison.Ordinal))) { var s = b.LoadAsset<Shader>(n); if (s != null) api.Shaders[s.name] = s; }
            Mark("bundles open"); ResourcesAPI.overrideAPI = api; Log($"{open.Count} bundles, {api.Shaders.Count} shaders, {api.Res.GetAllAssetNames().Length} names, {Time.realtimeSinceStartup - t0:0.00} s");

            if (pc) QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1, true);      // the game runs on High; the Windows player would start on Low, without HDR and shadows
            Log($"quality level: {QualitySettings.names[QualitySettings.GetQualityLevel()]}");
            if (pc && api.Shaders.Count > 0 && !File.Exists(shaders))      // the game's own rendering set-up needs its own shaders
            {
                int now = QualitySettings.GetQualityLevel();
                for (int i = 0; i < QualitySettings.names.Length; i++) { var rp = open.Where(b => !b.isStreamedSceneAssetBundle).Select(b => b.LoadAsset("pipeline/" + QualitySettings.names[i].ToLowerInvariant())).OfType<RenderPipelineAsset>().FirstOrDefault(); QualitySettings.SetQualityLevel(i, false); if (rp != null) QualitySettings.renderPipeline = rp; Log($"quality {QualitySettings.names[i]}: {(rp != null ? rp.name : "no pipeline")}"); }
                QualitySettings.SetQualityLevel(now, false);
            }
            else if (File.Exists(shaders)) { Log("renderers: " + Renderers.Use(n => open.Where(b => !b.isStreamedSceneAssetBundle).Select(b => b.LoadAsset(n)).FirstOrDefault(o => o != null))); Screens.Start(Log); Rest.Start(Log); Sparks.Start(Log); Hide.Start(Path.Combine(Dir, "walls"), Log); Thin.Start(Path.Combine(Dir, "thin"), Log); Layers.Start(); Speed.Picture(); Log(Speed.Look()); }

            var ours = new HashSet<string>(File.ReadAllLines(Path.Combine(Dir, "list.txt")).Select(l => l.Trim()));
            m_Methods = JsonUtility.FromJson<Methods>(File.ReadAllText(Path.Combine(Dir, "RuntimeInitializeOnLoads.json"))).root.Where(m => ours.Contains(m.assemblyName)).ToArray();
            SceneManager.sceneLoaded += (s, m) => { Targets(); Sprites(); Log($"scene {s.name} loaded at {Time.realtimeSinceStartup - t0:0.00} s"); };
            Levels.Read(Path.Combine(Dir, "levels.txt")); Dialogue(); Mark("dialogue asked"); Controls(); Mark("controls");
            foreach (int when in new[] { 4, 2, 3, 1 }) { Run(when); Mark("start-up methods " + when); }
            if (pc && !File.Exists(Path.Combine(Dir, "sound.txt"))) Quiet();
            Errors(); Videos.Start(Log); Cutscene.Log = Log; SceneManager.LoadScene(Tour.Is(test) && Application.CanStreamedLevelBeLoaded(Tour.First) ? Tour.First : first); yield return null; StartCoroutine(Settle()); Mark("first scene, frame 1"); Run(0); Settings(); Mark("start-up methods 0"); for (int i = 0; i < 8; i++) { yield return new WaitForSecondsRealtime(.25f); Mark($"{(i + 1) * .25f} s"); } if (File.Exists(Path.Combine(Dir, "fingers.txt"))) { var lines = File.ReadAllLines(Path.Combine(Dir, "fingers.txt")); Touch.Script(lines); StartCoroutine(Tests(lines)); }
            if (pc || File.Exists(Path.Combine(Dir, "measure.txt"))) { m_Measure = true; StartCoroutine(Commands()); }
            if (test != "") StartCoroutine(Tour.Is(test) ? Tour.Run(Log) : Check.Run(Log));
            yield return new WaitForSecondsRealtime(4); Steps.Start();
            if (!pc && !File.Exists(Path.Combine(Dir, "measure.txt"))) { while (true) { yield return new WaitForSecondsRealtime(20); Errors(); } }      // played by a person: no pictures, no measuring
            for (int shot = 0; ; shot++)
            {
                Steps.Clear(); Timer.Clear(); Frames(); int f0 = Time.frameCount, gc = GC.CollectionCount(0); float s = Time.realtimeSinceStartup; yield return new WaitForSecondsRealtime(5); int fn = Mathf.Max(1, Time.frameCount - f0); string steps = Steps.Report() + "; " + Frames(); if (m_Measure) { Timer.Cameras(); Log("cameras: " + Timer.CamReport(fn) + $"; longest step of looking for full-screen work {Screens.Longest:0.00} ms"); Screens.Longest = 0; Log("timed: " + Timer.Report(fn)); } float sec = Time.realtimeSinceStartup - s;
                var cams = string.Join(", ", Camera.allCameras.Select(c => $"{c.name} {c.transform.position}"));
                Log($"{SceneManager.GetActiveScene().name}: {(Time.frameCount - f0) / sec:0} fps, {FindObjectsOfType<MonoBehaviour>().Length} script components, time scale {Time.timeScale}, clean-ups {GC.CollectionCount(0) - gc}, cameras: {cams}"); Log(steps); Errors();
                if (shot < 6) { ScreenCapture.CaptureScreenshot(pc ? Path.Combine(Dir, $"shot{shot}.png") : $"shot{shot}.png"); yield return new WaitForSecondsRealtime(1); if (shot == 5) { Log("done"); if (pc && !File.Exists(Path.Combine(Dir, "fingers.txt"))) Application.Quit(); } }
            }
        }

        // Dialogue and sound banks come through Addressables, which looks inside the app; tell it about <files>/play/aa before the game asks.
        static void Dialogue()
        {
            string aa = Path.Combine(Dir, "aa").Replace('\\', '/'); if (!File.Exists(aa + "/settings.json")) { Log("no dialogue files"); return; }
            try
            {
                const string N = "UnityEngine.AddressableAssets."; const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic; Type T(string n) => Type.GetType(N + n + ", Unity.Addressables", true);
                T("Initialization.AddressablesRuntimeProperties").GetMethod("SetPropertyValue", Any).Invoke(null, new object[] { N + "Addressables.RuntimePath", aa });
                var it = T("Addressables").GetProperty("m_Addressables", Any).GetValue(null); it.GetType().GetMethod("InitializeAsync", Any, null, new[] { typeof(string), typeof(string), typeof(bool) }, null).Invoke(it, new object[] { aa + "/settings.json", null, true });
            }
            catch (Exception e) { Log("FAIL dialogue files: " + (e.InnerException ?? e)); }
        }

        static Action s_Settings;
        static void Settings() { try { s_Settings?.Invoke(); Speed.Ready(); } catch (Exception e) { Log("FAIL the game's settings: " + e); } }

        // The menu's two videos are drawn into pictures with a depth format many Mali chips don't have (Unity then makes no picture at all: black). Others are changed before their first use, too.
        static readonly bool s_NoD32 = Environment.GetEnvironmentVariable("ENA_NO_D32S8") == "1";      // tests on the PC, which has it
        static void Targets()
        {
            const FormatUsage To = FormatUsage.Render; bool Has(GraphicsFormat f) => !(s_NoD32 && f == GraphicsFormat.D32_SFloat_S8_UInt) && SystemInfo.IsFormatSupported(f, To);
            foreach (var t in Resources.FindObjectsOfTypeAll<RenderTexture>())
            {
                var was = t.depthStencilFormat; if (was == GraphicsFormat.None || Has(was)) continue;
                var to = new[] { GraphicsFormat.D24_UNorm_S8_UInt, GraphicsFormat.D32_SFloat_S8_UInt, GraphicsFormat.D16_UNorm }.FirstOrDefault(Has); t.Release(); t.depthStencilFormat = to; Log($"picture {t.name}: depth {was} -> {to}, {(t.Create() ? "works" : "FAIL still not possible")}");
                var old = RenderTexture.active; RenderTexture.active = t; GL.Clear(true, true, Color.clear); RenderTexture.active = old;
            }
        }

        static Type s_Core, s_Skipper;
        static void Controls()
        {
            Func<bool> Ask(string type, string name) => (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), Type.GetType("JoelG.ENA4." + type + ", JoelG.ENA4", true).GetProperty(name).GetGetMethod());
            try { s_Core = Type.GetType("JoelG.ENA4.PlayerCore, JoelG.ENA4", true); Touch.Talking = Ask("GameContext", "InActiveDialogue"); Touch.Cutscene = Ask("GameContext", "InCutscene"); Touch.Overlay = Ask("UI.GameOverlays", "OverlayActive"); Touch.CanSkip = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), Type.GetType("JoelG.ENA4.UI.DialogueSkipperOverlay, JoelG.ENA4", true).GetMethod("GetCanOpenSkipOverlay")); var over = Type.GetType("JoelG.ENA4.UI.GameOverlays, JoelG.ENA4", true); var it0 = over.GetProperty("Instance"); var active = it0.PropertyType.GetProperty("ActiveInterface"); var bag = Type.GetType("JoelG.ENA4.UI.InventoryOverlay, JoelG.ENA4", true); var extras = Type.GetType("JoelG.ENA4.UI.SupporterContentWindow, JoelG.ENA4", true); var full = extras.GetField("focusTarget", BindingFlags.Instance | BindingFlags.NonPublic); Component shown = null; float looked = -1; Touch.Trapped = () => { if (shown == null && Time.unscaledTime - looked > .5f) { looked = Time.unscaledTime; shown = FindObjectOfType(extras) as Component; } return shown != null && shown.gameObject.activeInHierarchy && full.GetValue(shown).ToString() == "Output"; }; Touch.InBag = () => { var o = it0.GetValue(null); var w = o == null ? null : active.GetValue(o) as Component; return w != null && w.GetComponentInChildren(bag) != null; }; var crane = Type.GetType("JoelG.ENA4.UI.WitchQuestPuzzleOverlay, JoelG.ENA4", true); Touch.Steered = () => { var o = it0.GetValue(null); var w = o == null ? null : active.GetValue(o) as Component; return w != null && w.GetComponentInChildren(crane) != null; }; Touch.Skipping = () => { var o = it0.GetValue(null); var w = o == null ? null : active.GetValue(o) as Component; return w != null && w.GetComponentInChildren(s_Skipper) != null; };
                s_Skipper = Type.GetType("JoelG.ENA4.UI.DialogueSkipperOverlay, JoelG.ENA4", true); Touch.Ready = true;
                // is the player running (the button stays lit), and does the run button stay on? Asked every frame, so without looking anything up again until the player changes
                var me = (Func<Component>)Delegate.CreateDelegate(typeof(Func<Component>), s_Core.GetProperty("Instance").GetGetMethod()); var mover = s_Core.GetProperty("Mover"); Component mine = null; Func<bool> running = null;
                Touch.Running = () => { var c = me(); if (c == null) return false; if (c != mine || running == null) { var m = mover.GetValue(c); if (m == null) return false; running = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), m, m.GetType().GetProperty("Sprinting").GetGetMethod()); mine = c; } return running(); };
                // phone numbers: the game reads the number keys of a keyboard, so our pad does what its own Update does with a key
                const BindingFlags In = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic; var phone = Type.GetType("JoelG.ENA4.PlayerPhoneDial, JoelG.ENA4", true); var allowed = phone.GetField("allowDialing", In); var book = phone.GetField("phonebook", In); var begun = phone.GetField("hasInitialized", In); var may = Ask("GameContext", "CanDialNumbers");
                Component Dialer() { var c = me(); var d = c == null ? null : c.GetComponent(phone); return d != null && (bool)allowed.GetValue(d) && book.GetValue(d) as UnityEngine.Object != null ? d : null; }
                Touch.CanCall = () => may() && Dialer() != null;
                Touch.Dial = n => { var d = Dialer(); if (d == null) return; phone.GetMethod("InputNumber", In).Invoke(d, new object[] { n }); if ((bool)begun.GetValue(d)) phone.GetMethod("PlayDialAudio", In).Invoke(null, new object[] { n }); phone.GetMethod("SubmitInput", In).Invoke(d, new object[] { true }); };
                phone.GetEvent("PlayerDialedEvent").AddEventHandler(null, new Action<string>(id => Diary.Write("called " + id)));
                var interactor = Type.GetType("JoelG.ENA4.PlayerInteractor, JoelG.ENA4", true); var target = interactor.GetProperty("Target"); Diary.Where = () => { var c = me(); if (c == null) return "no player"; var i = c.GetComponent(interactor); var o = i == null ? null : target.GetValue(i) as Component; return $"player at {c.transform.position}, aims at {(o == null ? "nothing" : o.name)}"; };
                var prefs = Type.GetType("JoelG.ENA4.Preferences, JoelG.ENA4", true).GetProperty("Current"); Touch.RunStays = () => { if (Speed.Limit == null) return false; var d = prefs.GetValue(null); var p = d.GetType().GetField("player").GetValue(d); return (bool)p.GetType().GetField("toggleSprint").GetValue(p); };
                var prefsType = prefs.DeclaringType; object LimitField() { var v = prefs.GetValue(null); v = v.GetType().GetField("video").GetValue(v); return v.GetType().GetProperty("FrameRateLimit").GetValue(v); }
                // Not before the game's own start-up methods: the first look at its settings asks the sound for its volume groups. Without the sound banks that fails, and then
                // the settings stay broken until the app is started again (build 1, every new player; with "fps_set = on" (now fps_60) nothing looked that early).
                s_Settings = () => { Speed.Limit = () => { var c = LimitField(); return (int)c.GetType().GetProperty("Value").GetValue(c); }; Speed.SetLimit = n => { var c = LimitField(); c.GetType().GetProperty("Value").SetValue(c, n); prefsType.GetMethod("WriteToDisk").Invoke(null, null); }; Speed.Reload = () => prefsType.GetMethod("LoadFromDisk").Invoke(null, null); };
                var status = Type.GetType("JoelG.ENA4.PlayerStatus, JoelG.ENA4", true); Action look = () => { var it = FindObjectOfType(status); Touch.Hurry = it != null && (bool)status.GetProperty("InQuickTimeEvent").GetValue(it); }; status.GetEvent("QuickTimeStateChange").AddEventHandler(null, look); SceneManager.sceneLoaded += (s, m) => Touch.Hurry = false; }
            catch (Exception e) { Log("FAIL touch controls: " + e); }
        }
        // measuring only: the graphics chip's own time for a frame, and commands sent while running (play/do.txt, same lines as fingers.txt without Touch's)
        bool m_Measure; double m_Gpu, m_GpuMost; int m_GpuFrames; float m_Slow; int m_SlowFrames; readonly FrameTiming[] m_Timing = new FrameTiming[1];
        void Update()
        {
            Touch.Tick(); Tour.Tick(); Diary.Tick(); Speed.Tick(); if (!m_Measure) return;
            FrameTimingManager.CaptureFrameTimings(); if (FrameTimingManager.GetLatestTimings(1, m_Timing) == 1 && m_Timing[0].gpuFrameTime > 0) { m_Gpu += m_Timing[0].gpuFrameTime; m_GpuMost = Math.Max(m_GpuMost, m_Timing[0].gpuFrameTime); m_GpuFrames++; }
            m_Slow = Mathf.Max(m_Slow, Time.unscaledDeltaTime); if (Time.unscaledDeltaTime > .025f) m_SlowFrames++;
        }
        // Before a fresh start with Vulkan the launcher leaves config/starting.txt. Still there when the game is gone: the start failed, and it offers OpenGL (LauncherActivity).
        static void Started()
        {
            if (Application.platform != RuntimePlatform.Android) return;
            try { var f = Path.Combine(Application.persistentDataPath, "config", "starting.txt"); if (File.Exists(f)) { File.Delete(f); Log("start mark taken away"); } } catch (Exception e) { Log("start mark: " + e.Message); }
        }
        IEnumerator Settle() { for (float s = 0; s < 8; s += Mathf.Min(Time.unscaledDeltaTime, .1f)) yield return null; Started(); }      // 8 s of pictures; one long one counts little
        void OnApplicationFocus(bool on) { if (!on) Started(); if (on) { Touch.Again(); Speed.Again(); if (s_Skipper != null && !Check.Running) { var ask = Check.Wanted(); if (ask == "here") StartCoroutine(Check.Run(Log)); else if (ask != "") Log("the tour needs a fresh start of the game"); } } else Speed.Left(); }
        void OnApplicationPause(bool away) { if (away) Started(); else Quick.Left++; Diary.Away(away); }      // a player who just goes away is not a crash
        void OnApplicationQuit() => Started();
        void LateUpdate() { Screens.Tick(); Videos.Tick(); Cutscene.Tick(); Sparks.Tick(); Thin.Tick(); }
        string Frames() { var s = $"graphics chip {(m_GpuFrames > 0 ? $"{m_Gpu / m_GpuFrames:0.00} ms, most {m_GpuMost:0.00}, {m_GpuFrames} frames" : "no times")}; slowest frame {m_Slow * 1000:0.0} ms, {m_SlowFrames} over 25 ms"; m_Gpu = m_GpuMost = m_Slow = 0; m_GpuFrames = m_SlowFrames = 0; return s; }
        IEnumerator Commands()
        {
            var f = Path.Combine(Dir, "do.txt"); while (true) { yield return new WaitForSecondsRealtime(.4f); string[] lines = null; try { if (File.Exists(f)) { lines = File.ReadAllLines(f); File.Delete(f); } } catch (IOException) { } if (lines != null) yield return Tests(lines); }
        }

        // fingers.txt, besides Touch's lines: "look <s> <part of a name>" turns to the nearest thing the player can use, "to <s> <name> <metres>" stands that far in front of it, "shot <s> <file>", "state <s>", "click <s> <menu button>", "tap <s> <text>"
        IEnumerator Tests(string[] lines)
        {
            const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic; float zero = Time.realtimeSinceStartup; m_Clock = Time.time;
            foreach (var l in lines.Select(l => l.Split(' ')).Where(l => l[0] == "dead" || l[0] == "bent" || l[0] == "alike" || l[0] == "moving" || l[0] == "look" || l[0] == "to" || l[0] == "shot" || l[0] == "state" || l[0] == "list" || l[0] == "click" || l[0] == "tap" || l[0] == "texts" || l[0] == "mem" || l[0] == "away" || l[0] == "limit" || l[0] == "hz" || l[0] == "heads" || l[0] == "still" || l[0] == "rest" || l[0] == "specks" || l[0] == "faces" || l[0] == "watts" || l[0] == "far" || l[0] == "open" || l[0] == "off" || l[0] == "pair" || l[0] == "passes" || l[0] == "readers" || l[0] == "sky" || l[0] == "unseen" || l[0] == "spikes" || l[0] == "census" || l[0] == "heavy" || l[0] == "sounds" || l[0] == "cores" || l[0] == "thin" || l[0] == "sparks" || l[0] == "noise" || l[0] == "cpu" || l[0] == "grains" || l[0] == "wrong" || l[0] == "layers" || l[0] == "nowalls" || l[0] == "turn" || l[0] == "people" || l[0] == "check" || l[0] == "cost" || l[0] == "clouds" || l[0] == "hide" || l[0] == "ab" || l[0] == "parts" || l[0] == "stand" || l[0] == "glyphs" || l[0] == "controller" || l[0] == "see" || l[0] == "screens" || l[0] == "freeze" || l[0] == "sync" || l[0] == "farthings" || l[0] == "timeline" || l[0] == "mute" || l[0] == "cutscene" || l[0] == "show" || l[0] == "paths" || l[0] == "wiggle" || l[0] == "give" || l[0] == "window" || l[0] == "bars" || l[0] == "hang" || l[0] == "fail" || l[0] == "videos" || l[0] == "video-rest" || l[0] == "video-shot" || l[0] == "video-watch" || l[0] == "video-files" || l[0] == "video-clips").OrderBy(l => float.Parse(l[1], System.Globalization.CultureInfo.InvariantCulture)))
            {
                while (Time.realtimeSinceStartup - zero < float.Parse(l[1], System.Globalization.CultureInfo.InvariantCulture)) yield return null;
                if (l[0] == "shot") { ScreenCapture.CaptureScreenshot(Application.platform == RuntimePlatform.WindowsPlayer ? Path.Combine(Dir, l[2] + ".png") : l[2] + ".png"); continue; }
                if (l[0] == "mem") { Memory(l[2]); continue; }
                if (l[0] == "hz") { Speed.Pretend(float.Parse(l[2])); continue; }      // "hz <s> <rate>": as if the screen had this rate; 0 = the real one
                if (l[0] == "limit") { Speed.SetLimit(int.Parse(l[2])); continue; }      // "limit <s> <fps>": the game's own frame rate limit
                if (l[0] == "watts")      // "watts <s> <sec> <name>": power, heat, frame rate and the chips' times over that long; only without a cable
                {
                    float w0 = Time.realtimeSinceStartup, sum = 0; int f0 = Time.frameCount, got = 0, gn = 0; double b0 = Timer.Busy(), g = 0; float warm = Speed.Warm; var last = Speed.Asked;
                    while (Time.realtimeSinceStartup - w0 < float.Parse(l[2])) { Speed.Ask(); if (Speed.Asked != last) { last = Speed.Asked; if (Speed.Watts > 0) { sum += Speed.Watts; got++; } } if (Diary.Gpu > 0) { g += Diary.Gpu; gn++; } yield return null; }
                    int f = Time.frameCount - f0; Log($"watts {l[3]}: {(got == 0 ? "no reading (cable?)" : $"{sum / got:0.00} W from {got} readings")}, {f / (Time.realtimeSinceStartup - w0):0.0} fps, main thread {(Timer.Busy() - b0) / f:0.00} ms, graphics {(gn == 0 ? "?" : $"{g / gn:0.00}")} ms, battery {Speed.Charge} % {warm:0.0} to {Speed.Warm:0.0} C, slowed by heat: {Speed.HeatName}, {Speed.Look()}"); continue;
                }
                if (l[0] == "away") { Speed.Left(); yield return new WaitForSecondsRealtime(float.Parse(l[2])); Speed.Again(); continue; }      // "away <s> <sec>": as if the player went to the launcher for that long
                if (l[0] == "show")      // "show <s> <layer>": switches on everything in the level on that layer, with what it hangs on, and says how much of it the cameras see
                {
                    if (l.Length > 3)      // "show <s> <layer> here": two blocks through each other on that layer, right in front of the camera
                    {
                        Mesh Block() { var m = new Mesh(); var v = Enumerable.Range(0, 8).Select(k => new Vector3((k & 1) - .5f, (k >> 1 & 1) - .5f, (k >> 2) - .5f)).ToArray(); m.vertices = v; m.uv = v.Select(x => new Vector2(x.x + x.z, x.y + x.z)).ToArray(); m.colors = Enumerable.Repeat(Color.white, 8).ToArray(); m.triangles = new[] { 0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5 }; m.RecalculateNormals(); m.RecalculateBounds(); return m; }
                        var eye = Camera.allCameras.First(c => c.name == "Main Camera").transform; var skins = FindObjectsOfType<MeshRenderer>().Where(q => q.isVisible && q.sharedMaterial != null && q.sharedMaterial.renderQueue < 2450).GroupBy(q => q.sharedMaterial).OrderByDescending(g => g.Count()).Select(g => g.Key).Take(2).ToArray();
                        for (int i = 0; i < 2; i++) { var b = new GameObject("", typeof(MeshFilter), typeof(MeshRenderer)); b.GetComponent<MeshFilter>().sharedMesh = Block(); b.name = "test block " + i; b.layer = int.Parse(l[2]); b.GetComponent<MeshRenderer>().sharedMaterial = skins[i % skins.Length]; b.transform.SetParent(eye, false); b.transform.localPosition = new Vector3(-.5f + .15f * i, .1f, 1.4f); b.transform.localRotation = Quaternion.Euler(30 + 50 * i, 20 + 70 * i, 0); b.transform.localScale = new Vector3(.25f, .5f, .25f); }
                        Screens.Again(); yield return new WaitForSecondsRealtime(.3f); Log($"show: blocks on layer {l[2]} in {string.Join(" and ", skins.Select(m => m.name))}; cameras: {string.Join(", ", Camera.allCameras.Select(c => c.name))}"); continue;
                    }
                    int layer = int.Parse(l[2]), n = 0; var some = new List<string>(); foreach (var thing in Resources.FindObjectsOfTypeAll<Renderer>().Where(q => q.gameObject.layer == layer && q.gameObject.scene.IsValid()))
                    { thing.enabled = true; for (var x = thing.transform; x != null; x = x.parent) x.gameObject.SetActive(true); n++; if (some.Count < 6) some.Add(thing.name); }
                    yield return null; yield return null; yield return null; Log($"show: layer {layer}: {n} things ({string.Join(", ", some)}), seen by a camera: {FindObjectsOfType<Renderer>().Count(q => q.gameObject.layer == layer && q.isVisible)}, cameras: {string.Join(", ", Camera.allCameras.Select(c => c.name))}"); continue;
                }
                if (l[0] == "video-rest") { Videos.Off = l[2] == "0"; continue; }
                if (l[0] == "video-shot") { StartCoroutine(Videos.Shot(l[2], long.Parse(l[3]), Path.Combine(Application.platform == RuntimePlatform.WindowsPlayer ? Dir : Application.persistentDataPath, l[4] + ".png"))); continue; }      // "video-shot <s> <clip> <picture> <file>"
                if (l[0] == "video-clips") { StartCoroutine(Videos.Clips(l[2], long.Parse(l[3]), Path.Combine(Application.platform == RuntimePlatform.WindowsPlayer ? Dir : Application.persistentDataPath, "clips"))); continue; }      // "video-clips <s> <name part or *> <picture>"
                if (l[0] == "video-files") { StartCoroutine(Videos.Files(Path.Combine(Dir, l[2]), long.Parse(l[3]))); continue; }      // "video-files <s> <folder> <picture>"
                if (l[0] == "video-watch") { StartCoroutine(Videos.Watch(l[2], float.Parse(l[3], System.Globalization.CultureInfo.InvariantCulture))); continue; }      // "video-watch <s> <clip> <seconds>": does it run evenly, also where it starts again?
                if (l[0] == "videos") { foreach (var x in Videos.List().Split('\n')) Log(x); continue; }
                if (l[0] == "faces") { Hide.Most = int.Parse(l[2]); continue; }      // how many triangles of walls count in a picture
                if (l[0] == "specks") { Hide.Specks = float.Parse(l[2], System.Globalization.CultureInfo.InvariantCulture); continue; }
                if (l[0] == "rest") { string how = l.Length > 2 ? l[2] : ""; if (how == "on" || how == "off") Rest.On = how == "on"; if (how == "check") Log(Rest.Check()); if (how == "watch") Rest.Watching = true; Log(Rest.Report()); Steps.Clear(); continue; }
                if (l[0] == "still")      // the most that resting could bring: every animator nobody sees is switched off
                {
                    int all = 0, off = 0; var kinds = new SortedDictionary<string, int>(); var bound = new HashSet<UnityEngine.Object>(UnityEngine.Object.FindObjectsOfType<UnityEngine.Playables.PlayableDirector>(true).Where(d => d.playableAsset != null).SelectMany(d => d.playableAsset.outputs.Select(o => d.GetGenericBinding(o.sourceObject))).Select(o => o is GameObject g ? g.GetComponent<Animator>() : o).Where(o => o != null));
                    foreach (var x in UnityEngine.Object.FindObjectsOfType<Animator>()) { if (!x.isActiveAndEnabled) continue; { var clips = x.runtimeAnimatorController == null ? new AnimationClip[0] : x.runtimeAnimatorController.animationClips; string kind = $"{(x.runtimeAnimatorController == null ? "no controller " : "")}{(bound.Contains(x) ? "timeline " : "")}{(x.parameterCount > 0 ? "parameters " : "")}{(clips.Any(c => c.events.Length > 0) ? "events " : "")}{(clips.All(c => c.isLooping) ? "" : "one-shot ")}{(x.applyRootMotion ? "root " : "")}{(clips.Length > 1 ? "clips" : "one clip")}"; kinds.TryGetValue(kind, out int kn); kinds[kind] = kn + 1; } if (!x.isActiveAndEnabled) continue; all++; if (x.GetComponentsInChildren<Renderer>().Any(r => r.isVisible)) continue; x.enabled = false; off++; }
                    Log($"still: {off} of {all} animators switched off; {string.Join(", ", kinds.Select(k => $"{k.Value} {k.Key}"))}"); Steps.Clear(); continue;
                }
                if (l[0] == "paths") { Log(Paths.Check()); continue; } if (l[0] == "heads") { Log(Paths.Heads()); continue; }
                if (l[0] == "window")      // "window <s> inventory": opens one of the game's windows without asking whether it may
                {
                    var over = Type.GetType("JoelG.ENA4.UI.GameOverlays, JoelG.ENA4", true); var o = over.GetProperty("Instance").GetValue(null); var set = o.GetType().GetMethods().First(m => m.Name == "SetActiveInterface" && m.GetParameters()[0].ParameterType == typeof(string)); set.Invoke(o, set.GetParameters().Select((q, i) => i == 0 ? l[2] : q.DefaultValue).ToArray()); Log("window: " + Touch.Overlay()); continue;
                }
                if (l[0] == "give")      // "give <s> <number>": so many different items in the bag (the bag doesn't open empty)
                {
                    var items = Type.GetType("JoelG.ENA4.Items, JoelG.ENA4"); var all = (System.Collections.IDictionary)(items.GetProperty("Lookup", Any)?.GetValue(null) ?? items.GetField("Lookup", Any).GetValue(null)); var file = Type.GetType("JoelG.ENA4.SaveFile, JoelG.ENA4", true);
                    var save = file.GetProperty("CurrentSave", Any).GetValue(null); var inv = save.GetType().GetProperty("Inventory", Any)?.GetValue(save) ?? save.GetType().GetField("Inventory", Any).GetValue(save); var names = new List<string>();
                    foreach (var it in all.Values.Cast<UnityEngine.Object>().Take(int.Parse(l[2])).ToList()) { inv.GetType().GetMethod("GrantItem").Invoke(inv, new object[] { it, 1 }); names.Add(it.name); }
                    Log("given: " + string.Join(", ", names)); continue;
                }
                if (l[0] == "bars")      // "bars <s> <1 or 0>": the game's black bars, and which canvas lies on which
                {
                    var t = Type.GetType("JoelG.ENA4.UI.LetterboxFilter, JoelG.ENA4", true); var set = t.GetMethod("SetFit"); var fit = set.GetParameters()[0].ParameterType; 
                    if (l[2] == "1") set.Invoke(null, new[] { fit.GetConstructors().First(c => c.GetParameters().Length > 5).Invoke(new object[] { 16, 9, Enum.ToObject(fit.GetField("fitMode").FieldType, (int)Enum.Parse(fit.GetField("fitMode").FieldType, "UseEither")), Color.black, .2f, .2f, "test", 0f, .3f }) }); else t.GetMethod("ClearFit").Invoke(null, new object[] { "test" });
                    yield return new WaitForSecondsRealtime(.5f); Log("canvases: " + string.Join(", ", FindObjectsOfType<Canvas>().Where(c => c.isRootCanvas || c.overrideSorting).OrderByDescending(c => c.sortingOrder).Take(8).Select(c => $"{c.name} {c.sortingLayerName} {c.sortingOrder} {c.renderMode}{(c.enabled ? "" : " off")}"))); continue;
                }
                if (l[0] == "hang") { System.Threading.Thread.Sleep((int)(float.Parse(l[2], System.Globalization.CultureInfo.InvariantCulture) * 1000)); continue; }      // "hang <s> <seconds>": the game stands still, for the log's own test
                if (l[0] == "fail") { Log("test: an error on purpose"); Debug.LogException(new InvalidOperationException("on purpose, account 76561190000000000")); Debug.LogException(new InvalidOperationException("on purpose, account 76561190000000000")); continue; }
                if (l[0] == "wiggle") { Touch.Wiggle = l[2] == "1"; continue; }      // the stick's knob keeps moving
                if (l[0] == "timeline") { Cutscene.Timeline(l.Length > 2 ? string.Join(" ", l.Skip(2)) : "", Log); continue; }      // "timeline <s> [name]": lists the level's timelines with videos, or plays one
                if (l[0] == "sync") { StartCoroutine(Cutscene.Watch(float.Parse(l[2], System.Globalization.CultureInfo.InvariantCulture), l.Length > 3 ? int.Parse(l[3]) : 0, Log)); continue; }      // "sync <s> <seconds> [fps]": video and sound side by side
                if (l[0] == "cutscene") { Cutscene.Off = l[2] == "0"; continue; }      // "cutscene <s> 0|1": without or with our care for cutscene sound
                if (l[0] == "mute") { AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("FMODUnity.RuntimeManager")).First(t => t != null).GetMethod("MuteAllEvents").Invoke(null, new object[] { true }); continue; }      // for tests with the real sound library
                if (l[0] == "freeze") { Time.timeScale = l[2] == "1" ? 0 : 1; continue; }
                if (l[0] == "screens") { Screens.On = l[2] != "0"; Screens.Back = l[2].Length > 1 ? l[2] : ""; Rest.On = Screens.Back != "all"; continue; }      // all full-screen work as before (0) or only what somebody sees (1)
                if (l[0] == "see")      // "see <s> <part of an object's or material's name> <metres> <degrees round it> <metres up>": the player hangs in the air there and looks at it; freeze right after
                {
                    var r0 = FindObjectsOfType<Renderer>().FirstOrDefault(q => q.name.Contains(l[2]) || q.sharedMaterial != null && q.sharedMaterial.name.Contains(l[2])); if (r0 == null) { Log("test: nothing to see called " + l[2]); continue; }
                    float F(int i) => float.Parse(l[i], System.Globalization.CultureInfo.InvariantCulture); var me = FindObjectOfType(Type.GetType("JoelG.ENA4.PlayerCore, JoelG.ENA4")) as Component; var mid = r0.bounds.center; var goal0 = mid + Quaternion.Euler(0, F(4), 0) * Vector3.forward * F(3) + Vector3.up * F(5);
                    var mv = me.GetComponent(Type.GetType("JoelG.ENA4.PlayerMover, JoelG.ENA4")); mv.GetType().GetMethod("Teleport", new[] { typeof(Vector3), typeof(bool), typeof(bool) }).Invoke(mv, new object[] { goal0, false, true }); yield return null;
                    var vw = me.GetComponentInChildren(Type.GetType("JoelG.ENA4.PlayerViewer, JoelG.ENA4")); var ro = Quaternion.LookRotation(mid - Camera.main.transform.position).eulerAngles; vw.GetType().GetMethod("ImmediatelySetRotation", new[] { typeof(float), typeof(float) }).Invoke(vw, new object[] { Mathf.DeltaAngle(0, ro.x), ro.y });
                    Log($"test: sees {r0.name} at {mid} from {goal0}"); continue;
                }
                if (l[0] == "check") { StartCoroutine(Check.Run(Log)); continue; }      // the picture test
                if (l[0] == "cost") { yield return Cost.Run(float.Parse(l[2], System.Globalization.CultureInfo.InvariantCulture), int.Parse(l[3]), Log); continue; }      // "cost <s> <3D scale> <fps>": what each kind of thing costs the graphics chip from here
                if (l[0] == "ab") { yield return Cost.OldNew(float.Parse(l[2], System.Globalization.CultureInfo.InvariantCulture), int.Parse(l[3]), Log); continue; }      // "ab <s> <3D scale> <fps>": the chip's time with and without the latest savings, in turns
                if (l[0] == "parts") { yield return Cost.Parts(float.Parse(l[2], System.Globalization.CultureInfo.InvariantCulture), int.Parse(l[3]), Log); continue; }      // "parts <s> <3D scale> <fps>": what each full-screen step costs the graphics chip
                if (l[0] == "stand")      // "stand <s> <x> <y> <z> <degrees down> <degrees round>": the player stands there and looks that way
                {
                    float F(int i) => float.Parse(l[i], System.Globalization.CultureInfo.InvariantCulture); var me = FindObjectOfType(Type.GetType("JoelG.ENA4.PlayerCore, JoelG.ENA4")) as Component; var mv = me.GetComponent(Type.GetType("JoelG.ENA4.PlayerMover, JoelG.ENA4")); mv.GetType().GetMethod("Teleport", new[] { typeof(Vector3), typeof(bool), typeof(bool) }).Invoke(mv, new object[] { new Vector3(F(2), F(3), F(4)), false, true }); yield return null;
                    var vw = me.GetComponentInChildren(Type.GetType("JoelG.ENA4.PlayerViewer, JoelG.ENA4")); vw.GetType().GetMethod("ImmediatelySetRotation", new[] { typeof(float), typeof(float) }).Invoke(vw, new object[] { F(5), F(6) }); Log($"test: stands at {F(2)}, {F(3)}, {F(4)}"); continue;
                }
                if (l[0] == "controller") { Touch.Pad(l[2] == "1"); continue; }      // "controller <s> 1|0": as if a controller was used
                if (l[0] == "glyphs") { Prompts.List(Log); continue; }
                if (l[0] == "clouds") { Probe.Clouds(l[2], Log); continue; }
                if (l[0] == "hide") { foreach (var gone in FindObjectsOfType<Renderer>()) if (gone.name.Contains(l[2])) gone.forceRenderingOff = l[3] == "1"; continue; }      // "hide <s> <part of a name> <1 or 0>"
                if (l[0] == "readers") { Probe.Readers(Log); continue; }
                if (l[0] == "unseen") { yield return Unseen.Run(Log); continue; }
                if (l[0] == "thin") { if (l.Length > 2) Thin.On = l[2] == "on"; if (l.Length > 3) Thin.Most = float.Parse(l[3], System.Globalization.CultureInfo.InvariantCulture); Log(Thin.Report()); continue; }      // "thin <s> [on|off] [points it may be off]"
                if (l[0] == "cores") { if (l[2] == "force") Cores.Force(); else Cores.Set(l[2] == "on"); var said = Cores.Report(); Log("cores: " + (said == "" ? "nothing new" : said)); continue; } if (l[0] == "heavy") { Probe.Heavy(Log); continue; }
                if (l[0] == "grains") { Probe.Grains(Log); continue; } if (l[0] == "sounds") { Probe.Sounds(Log, l.Length > 2 && l[2] == "all", l.Length > 3 && l[2] == "quiet" ? float.Parse(l[3], System.Globalization.CultureInfo.InvariantCulture) : -1); continue; }
                if (l[0] == "sparks") { if (l.Length > 2 && l[2].StartsWith("far")) { Log(Sparks.Picture(l[2] == "far")); continue; } if (l.Length > 2 && l[2] != "each") Sparks.On = l[2] == "on"; Log(l.Length > 2 && l[2] == "each" ? Sparks.Each() : Sparks.Report()); continue; }      // "sparks <s> on|off"
                if (l[0] == "noise") { foreach (var ps in FindObjectsOfType<ParticleSystem>()) { var no = ps.noise; if (no.enabled) { if (l[2] == "say") Log($"noise: {ps.name} {no.quality}, octaves {no.octaveCount}"); else no.quality = (ParticleSystemNoiseQuality)int.Parse(l[2]); } } continue; }      // "noise <s> say|0|1|2"
                if (l[0] == "cpu") { yield return Probe.Cpu(float.Parse(l[2], System.Globalization.CultureInfo.InvariantCulture), Log); continue; }
                if (l[0] == "moving") { yield return Probe.Moving(l.Length > 2 ? l[2] : "", Log); continue; }
                if (l[0] == "dead") { yield return Probe.Dead(Log); continue; }
                if (l[0] == "bent") { Probe.Bent(Log); continue; }
                if (l[0] == "alike") { Probe.Alike(Log); continue; }
                if (l[0] == "census") { Log(Probe.Census()); continue; }
                if (l[0] == "spikes") { yield return Probe.Spikes(l.Length > 2 ? float.Parse(l[2], System.Globalization.CultureInfo.InvariantCulture) : 30, Log); continue; }
                if (l[0] == "people") { yield return Unseen.People(float.Parse(l[2], System.Globalization.CultureInfo.InvariantCulture), Log); continue; }
                if (l[0] == "turn") { yield return Unseen.Turn(float.Parse(l[2], System.Globalization.CultureInfo.InvariantCulture), Log, l.Length > 3); continue; }
                if (l[0] == "layers") { if (l.Length > 2 && l[2] != "dizzy") Layers.Hold(l[2] == "hold"); Layers.Report(Log, l.Length > 2 && l[2] == "dizzy"); continue; }
                if (l[0] == "nowalls") { Hide.NoWalls(Log); continue; }
                if (l[0] == "wrong") { yield return Unseen.Wrong(Log); continue; }
                if (l[0] == "sky") { yield return new WaitForEndOfFrame(); Probe.Sky(Log); continue; }
                if (l[0] == "passes") { Log("hiding: " + Hide.Report()); yield return Timer.Passes(Log); continue; }
                if (l[0] == "pair") { yield return Timer.Pair(l[2], Log); continue; }
                if (l[0] == "farthings") { foreach (var x in FindObjectsOfType<Renderer>().Where(x => (1 << x.gameObject.layer & EnaPort.FarSky.Layers) != 0 && x.enabled)) Log($"far: {x.name} at {x.bounds.center} size {x.bounds.size}, " + string.Join(", ", x.sharedMaterials.Where(m => m != null).Select(m => $"{m.name} {m.shader.name} queue {m.renderQueue} depth {(m.HasProperty("_ZWrite") ? m.GetFloat("_ZWrite") : -1)}"))); continue; }
                if (l[0] == "off") { Log($"passes: {Renderers.Off(l[2])}"); continue; }
                if (l[0] == "far") { yield return new WaitForEndOfFrame(); FarSky(l[2]); continue; }
                if (l[0] == "texts") { Log($"texts {l[2]}: {(Speed.Shown == "" ? "" : "overlay {" + Speed.Shown.Replace("\n", " | ") + "}, ")}limit {Application.targetFrameRate}, {Speed.Look()}, scene {SceneManager.GetActiveScene().name}, {Touch.Mode}, {Touch.Buttons()} {Line()}"); continue; }
                if (l[0] == "click")      // a menu button by its name or text, "_" for a space, "#2" after it for the second one
                {
                    var want = l[2].Split('#'); int nr = want.Length > 1 ? int.Parse(want[1]) : 1; string Text(Component c) => string.Join(" ", c.GetComponentsInChildren<TMPro.TMP_Text>().Select(t => t.text)); bool Is(string t) => t.Replace(' ', '_').IndexOf(want[0], StringComparison.OrdinalIgnoreCase) >= 0;
                    var all = UnityEngine.UI.Selectable.allSelectablesArray.Where(b => b.IsInteractable()).OrderBy(b => b.transform.position.x).ToList(); var hit = all.Where(b => Is(b.name) || Is(Text(b))).Skip(nr - 1).FirstOrDefault();
                    Log($"test: click {l[2]}: {(hit != null ? hit.name + " [" + Text(hit) + "] " + Place(hit) : "not found among " + string.Join(", ", all.Select(b => b.name + " [" + Text(b) + "]")))}".Replace('\n', ' '));
                    if (hit != null) { hit.Select(); UnityEngine.EventSystems.ExecuteEvents.Execute(hit.gameObject, new UnityEngine.EventSystems.BaseEventData(UnityEngine.EventSystems.EventSystem.current), UnityEngine.EventSystems.ExecuteEvents.submitHandler); } continue;
                }
                if (l[0] == "tap")      // what a finger on the thing with this text would do: only things that take pointer clicks and lie on top count
                {
                    var on = Resources.FindObjectsOfTypeAll<TMPro.TMP_Text>().OrderBy(t => t.text.Length).FirstOrDefault(t => t.isActiveAndEnabled && t.canvas != null && t.text.Replace(' ', '_').IndexOf(l[2], StringComparison.OrdinalIgnoreCase) >= 0); bool point = l.Length > 3; if (on == null && !point) { Log("test: no text " + l[2]); continue; }      // "tap <s> <x> <y>", 0 to 1 from the top left: that point instead of a text
                    var place = point ? $"{float.Parse(l[2]) * Screen.width:0},{float.Parse(l[3]) * Screen.height:0}" : Place(on); var xy = place.Split(','); var ev = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { position = new Vector2(float.Parse(xy[0]), Screen.height - float.Parse(xy[1])), button = UnityEngine.EventSystems.PointerEventData.InputButton.Left };
                    var under = new List<UnityEngine.EventSystems.RaycastResult>(); UnityEngine.EventSystems.EventSystem.current.RaycastAll(ev, under); var taker = under.Count > 0 ? UnityEngine.EventSystems.ExecuteEvents.GetEventHandler<UnityEngine.EventSystems.IPointerClickHandler>(under[0].gameObject) : null;
                    Log($"test: tap {l[2]} at {place}: on top {(under.Count > 0 ? under[0].gameObject.name : "nothing")}, taken by {(taker != null ? taker.name : "nobody")}{(under.Count > 0 && taker == null && UnityEngine.EventSystems.ExecuteEvents.GetEventHandler<UnityEngine.EventSystems.IPointerDownHandler>(under[0].gameObject) is GameObject at1 && at1 != null ? ", pressed: " + at1.name + UnityEngine.EventSystems.ExecuteEvents.Execute(at1, ev, UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler) : "")}");
                    if (taker != null) { ev.pointerPress = taker; ev.pointerCurrentRaycast = ev.pointerPressRaycast = under[0]; UnityEngine.EventSystems.ExecuteEvents.Execute(taker, ev, UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler); UnityEngine.EventSystems.ExecuteEvents.Execute(taker, ev, UnityEngine.EventSystems.ExecuteEvents.pointerUpHandler); UnityEngine.EventSystems.ExecuteEvents.Execute(taker, ev, UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler); } continue;
                }
                var core = s_Core.GetProperty("Instance", Any).GetValue(null) as Component; if (core == null) { Log("test: no player"); continue; }
                var things = FindObjectsOfType(Type.GetType("JoelG.ENA4.Interactable, JoelG.ENA4", true)).Cast<Component>().Where(c => c.gameObject.activeInHierarchy).OrderBy(c => (c.transform.position - core.transform.position).sqrMagnitude).ToList();
                if (l[0] == "list") { foreach (var c in things) Log($"thing {c.GetType().Name} '{c.name}' {c.transform.position}"); continue; }
                var cam = Camera.main; if (l[0] == "state") { Log($"state at {l[1]} s: game clock {Time.time - m_Clock:0.00}, running {Touch.Running()}, speed {(core.GetComponent<CharacterController>() is CharacterController cc && cc != null ? cc.velocity.magnitude : -1):0.0}, frame {Time.deltaTime * 1000:0.0} ms, scale {Time.timeScale}, vsync {QualitySettings.vSyncCount}, {Touch.Mode}, {Touch.lockState}, window {Window()}, {(Application.isFocused ? "in front" : "NOT IN FRONT, so the game ignores looking")}, aims at {(core.GetComponent(Type.GetType("JoelG.ENA4.PlayerInteractor, JoelG.ENA4")) is Component pi && pi.GetType().GetProperty("Target").GetValue(pi) is Component target && target != null ? target.name : "nothing")}, player {core.transform.position}, dialled {Dialled(core)}, looks {(cam != null ? cam.transform.eulerAngles.ToString() : "-")}, texts {Line()}"); continue; }
                var to = things.FirstOrDefault(c => c.name.Replace(' ', '_').IndexOf(l[2], StringComparison.OrdinalIgnoreCase) >= 0); if (to == null) { Log("test: nothing called " + l[2]); continue; }
                if (l[0] == "open") { to.GetType().GetMethod("OpenDoor", Any).Invoke(to, null); Log("test: opened " + to.name + " past its story condition"); continue; }
                var box = to.GetComponentInChildren<Collider>(); var at = box != null ? box.bounds.center : to.transform.position;
                if (l[0] == "to")
                {
                    // a place on the floor, about that far away, from where nothing is in between
                    float far = float.Parse(l[3], System.Globalization.CultureInfo.InvariantCulture); var goal = core.transform.position; bool found = false;
                    for (int i = 0; i < 72 && !found; i++)
                    {
                        var from = at + Quaternion.Euler(0, i * 45, 0) * to.transform.forward * far * (1 - i / 8 * .08f); if (!Physics.Raycast(from + Vector3.up * .5f, Vector3.down, out var floor, 6, -5, QueryTriggerInteraction.Ignore) || floor.normal.y < .7f) continue;
                        var eye = floor.point + Vector3.up * 1.3f; if (Physics.CheckSphere(floor.point + Vector3.up * .9f, .3f, -5, QueryTriggerInteraction.Ignore)) continue;
                        if (!Physics.Raycast(eye, at - eye, out var hit, 20, -5, QueryTriggerInteraction.Ignore) || hit.collider == box || hit.transform == to.transform || hit.distance > (at - eye).magnitude - .15f) { goal = floor.point; found = true; }
                    }
                    if (!found) Log("test: no free place at " + l[2]); var mover = core.GetComponent(Type.GetType("JoelG.ENA4.PlayerMover, JoelG.ENA4")); mover.GetType().GetMethod("Teleport", new[] { typeof(Vector3), typeof(bool), typeof(bool) }).Invoke(mover, new object[] { goal, false, true }); yield return new WaitForSecondsRealtime(.3f); }
                var v = core.GetComponentInChildren(Type.GetType("JoelG.ENA4.PlayerViewer, JoelG.ENA4")); var r = Quaternion.LookRotation(at - Camera.main.transform.position).eulerAngles; v.GetType().GetMethod("ImmediatelySetRotation", new[] { typeof(float), typeof(float) }).Invoke(v, new object[] { Mathf.DeltaAngle(0, r.x), r.y });
                Log($"test: {l[0]} '{to.name}' {at}");
            }
        }
        static string Dialled(Component core) { var t = Type.GetType("JoelG.ENA4.PlayerPhoneDial, JoelG.ENA4"); var d = core.GetComponent(t); if (d == null) return "-"; const BindingFlags In = BindingFlags.Instance | BindingFlags.NonPublic; return string.Concat(((IEnumerable<int>)t.GetField("inputs", In).GetValue(d))) + ((bool)t.GetField("hasInitialized", In).GetValue(d) ? " (line open)" : ""); }
        // "far <s> <name>": the picture the game's far-away camera pass left for the sky, and what lies on its layer
        static void FarSky(string name)
        {
            var t = Shader.GetGlobalTexture("_SkyboxCameraColor") as RenderTexture; var sky = Camera.main.GetComponent<Skybox>(); var mat = sky != null && sky.material != null ? sky.material : RenderSettings.skybox;
            Log($"far {name}: picture {(t == null ? "none" : t.width + "x" + t.height + " " + t.graphicsFormat)}, sky material {(mat == null ? "none" : mat.name + " / " + mat.shader.name)}, tex {(mat != null && mat.HasProperty("_Tex") ? "" + mat.GetTexture("_Tex") : "-")}, batcher {UnityEngine.Rendering.GraphicsSettings.useScriptableRenderPipelineBatching}");
            foreach (var r in FindObjectsOfType<Renderer>().Where(r => r.gameObject.layer == 28)) Log($"far {name}: {r.name} {r.bounds} {r.sharedMaterial.name} / {r.sharedMaterial.shader.name} pass {r.sharedMaterial.passCount} queue {r.sharedMaterial.renderQueue} on {r.enabled} supported {r.sharedMaterial.shader.isSupported}");
            if (t == null) return; var old = RenderTexture.active; RenderTexture.active = t; var c = new Texture2D(t.width, t.height, TextureFormat.RGBAFloat, false); c.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0); RenderTexture.active = old;
            var line = new List<string>(); for (int y = 1; y < 8; y++) line.Add(c.GetPixel(t.width / 3, t.height * y / 8).ToString()); Log($"far {name}: from below up: " + string.Join(" ", line)); Destroy(c);
        }
        float m_Clock;
        // "mem <s> <name>": what is loaded, counted from sizes and formats (Unity's own per-object numbers need a development build)
        static string Sound()      // proof that the banks opened as files really play: channels, and what FMOD holds
        {
            try
            {
                var t = Type.GetType("FMODUnity.RuntimeManager, FMODUnity", true); object Ask(object on, string what, int nth) { var m = on.GetType().GetMethods().Where(x => x.Name == what && x.GetParameters().All(q => q.IsOut)).OrderBy(x => -x.GetParameters().Length).First(); var a = new object[m.GetParameters().Length]; var r = m.Invoke(on, a); return nth < 0 ? r : a[nth]; }
                object studio = t.GetProperty("StudioSystem").GetValue(null), core = t.GetProperty("CoreSystem").GetValue(null); var mem = core.GetType().Assembly.GetType("FMOD.Memory").GetMethods().First(x => x.Name == "GetStats"); var b = new object[] { 0, 0, false }; mem.Invoke(null, b);
                return $"banks {Ask(studio, "getBankCount", 0)}, channels {Ask(core, "getChannelsPlaying", 0)} heard {Ask(core, "getChannelsPlaying", 1)}, read from files {Convert.ToInt64(Ask(core, "getFileUsage", 0)) >> 10} KB, FMOD holds {(int)b[0] >> 20} MB";
            }
            catch (Exception e) { return "not known: " + (e.InnerException ?? e).Message; }
        }
        static void Memory(string name)
        {
            Log($"mem {name}: sound: {Sound()}");
            var rows = new List<(string Kind, string Name, long Bytes)>(); long Size(UnityEngine.Experimental.Rendering.GraphicsFormat f, int w, int h, int d, int mips)
            {
                if (f == UnityEngine.Experimental.Rendering.GraphicsFormat.None) return 0; long all = 0, block = UnityEngine.Experimental.Rendering.GraphicsFormatUtility.GetBlockSize(f); int bw = (int)UnityEngine.Experimental.Rendering.GraphicsFormatUtility.GetBlockWidth(f), bh = (int)UnityEngine.Experimental.Rendering.GraphicsFormatUtility.GetBlockHeight(f);
                for (int i = 0; i < Mathf.Max(1, mips); i++) all += (long)((Mathf.Max(1, w >> i) + bw - 1) / bw) * ((Mathf.Max(1, h >> i) + bh - 1) / bh) * block; return all * Mathf.Max(1, d);
            }
            foreach (var t in Resources.FindObjectsOfTypeAll<Texture>())
            {
                int d = t is Texture3D v ? v.depth : t is Texture2DArray a ? a.depth : t is Cubemap || t.dimension == UnityEngine.Rendering.TextureDimension.Cube ? 6 : 1; bool rt = t is RenderTexture; if (rt && !((RenderTexture)t).IsCreated()) continue;
                long b = Size(t.graphicsFormat, t.width, t.height, d, t.mipmapCount); if (rt) { var q = (RenderTexture)t; b *= q.antiAliasing; if (q.depth > 0 && b == 0 || q.depth > 0 && q.graphicsFormat != UnityEngine.Experimental.Rendering.GraphicsFormat.None) b += (long)q.width * q.height * 4 * q.antiAliasing; }
                rows.Add(((rt ? "screen picture " : t.GetType().Name + " ") + t.graphicsFormat, $"{t.name} {t.width}x{t.height}x{d} mips {t.mipmapCount}", b)); if (!rt && t.isReadable) rows.Add(("second copy in RAM", t.name, b));
            }
            foreach (var m in Resources.FindObjectsOfTypeAll<Mesh>())
            {
                long b = 0; for (int i = 0; i < m.vertexBufferCount; i++) b += (long)m.GetVertexBufferStride(i) * m.vertexCount; for (int i = 0; i < m.subMeshCount; i++) b += m.GetIndexCount(i) * (m.indexFormat == UnityEngine.Rendering.IndexFormat.UInt16 ? 2u : 4u);
                rows.Add((m.isReadable ? "mesh, kept in RAM too" : "mesh", m.name, m.isReadable ? b * 2 : b));
            }
            string MB(long b) => (b / 1048576f).ToString("0.0"); Log($"mem {name}: scene {SceneManager.GetActiveScene().name}, engine reserved {MB(UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong())} used {MB(UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong())}, script heap {MB(UnityEngine.Profiling.Profiler.GetMonoHeapSizeLong())} used {MB(UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong())}, listed {MB(rows.Sum(x => x.Bytes))} MB");
            foreach (var g in rows.GroupBy(x => x.Kind).OrderByDescending(g => g.Sum(x => x.Bytes)).Take(16)) Log($"mem {name}: {MB(g.Sum(x => x.Bytes))} MB, {g.Count()} x {g.Key}");
            foreach (var x in rows.OrderByDescending(x => x.Bytes).Take(30)) Log($"mem {name}: big {MB(x.Bytes)} MB {x.Kind}: {x.Name}");
        }
        static string Window()
        {
            var it = Type.GetType("JoelG.ENA4.UI.GameOverlays, JoelG.ENA4").GetProperty("Instance").GetValue(null); var w = it?.GetType().GetProperty("ActiveInterface")?.GetValue(it) as Component; return w != null ? w.name : "none";
        }
        // where a finger has to go for it, in the screen's pixels from the top left, as "adb shell input tap" counts
        static string Place(Component c) { var cam = c.GetComponentInParent<Canvas>().rootCanvas; var p = RectTransformUtility.WorldToScreenPoint(cam.renderMode == RenderMode.ScreenSpaceOverlay ? null : cam.worldCamera, ((RectTransform)c.transform).TransformPoint(((RectTransform)c.transform).rect.center)); return $"{p.x:0},{Screen.height - p.y:0}"; }
        static string Line()
        {
            var texts = Resources.FindObjectsOfTypeAll<TMPro.TMP_Text>().Where(t => t.isActiveAndEnabled && t.text.Length > 0 && t.canvas != null).Select(t => $"[{t.name} {Place(t)}: {(t.text.Length > 90 ? t.text.Substring(0, 90) : t.text)}]"); return string.Join(" ", texts).Replace('\n', ' ');
        }

        // Unity's standard sprite material comes with the packed data without its shader (Unity leaves it out of bundles); the app has it.
        static void Sprites() { var sh = Shader.Find("Sprites/Default"); foreach (var m in Resources.FindObjectsOfTypeAll<Material>()) if (m.name == "Sprites-Default" && m.shader != sh && sh != null) m.shader = sh; }
    }
}
