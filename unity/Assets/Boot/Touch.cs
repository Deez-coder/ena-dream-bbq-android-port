using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace EnaPort
{
    // Touch controls. The prepared Rewired asks here before it answers the game (tools/stage, step 5), so controllers and keyboard keep working next to the fingers.
    // Pictures drawn by the owner replace the placeholders: <files>/buttons/<name>.png (names below, plus ring and knob).
    // Places, sizes, opacity and look speed can be changed by the player: <files>/config/controls.ini, written by the launcher (ControlsActivity.java), which gets the list of buttons from Defaults(). Layout ideas from an earlier port by the author. GPL-3.0-or-later.
    public static class Touch
    {
        // ---- the game's actions (RewiredConsts.ActionID) ----
        const int MoveX = 0, MoveY = 1, Jump = 2, LookY = 3, LookX = 4, Interact = 5, MouseX = 10, MouseY = 11, Sprint = 12, Wheel = 33, Submit = 36, Cancel = 37, Skip = 43, Pause = 7, FreeLook = 42, Phone = 1000, Digit = 1100;      // the last two are ours: the game reads the number keys itself (PlayerPhoneDial)

        // ---- what Rewired calls: its own answer first ----
        public static bool GetButton(bool r, int a) { Sample(); return Real(r) || s_Now.Contains(a); }
        public static bool GetButtonDown(bool r, int a) { Sample(); return Real(r) || s_Now.Contains(a) && !s_Before.Contains(a); }
        public static bool GetButtonUp(bool r, int a) { Sample(); return Real(r) || !s_Now.Contains(a) && s_Before.Contains(a); }
        public static bool GetButton(bool r, string a) => r;      // the game names no buttons, only the two look axes
        public static bool GetButtonDown(bool r, string a) => r;
        public static bool GetButtonUp(bool r, string a) => r;
        public static bool GetAnyButton(bool r) { Sample(); return Real(r) || s_Now.Count > 0; }
        public static bool GetAnyButtonDown(bool r) { Sample(); return Real(r) || s_Now.Any(a => !s_Before.Contains(a)); }
        static bool Real(bool r) => r && s_Script == null && !Locked;      // a scripted test is not disturbed by someone at the keyboard or mouse
        public static float GetAxis(float r, int a)
        {
            Sample();
            if (s_Script != null || Locked) r = 0;
            switch (a)
            {
                case MoveX: return s_Stick.x != 0 ? s_Stick.x : r;
                case MoveY: return s_Stick.y != 0 ? s_Stick.y : r;
                case MouseX: return s_Playing && s_Fingers.Count > 0 ? s_Look.x : r;      // Unity reports the first finger as a mouse too, whatever it is on
                case MouseY: return s_Playing && s_Fingers.Count > 0 ? s_Look.y : r;
            }
            return r;
        }
        public static float GetAxis(float r, string a) => a == "LookHMouse" ? GetAxis(r, MouseX) : a == "LookVMouse" ? GetAxis(r, MouseY) : r;
        public static Vector2 GetAxis2D(Vector2 r, int x, int y) => new Vector2(GetAxis(r.x, x), GetAxis(r.y, y));
        public static Vector2 GetAxis2D(Vector2 r, string x, string y) => new Vector2(GetAxis(r.x, x), GetAxis(r.y, y));

        // Android has no cursor to lock: remember what the game asked for. Locked = playing, free = something to click on.
        static CursorLockMode s_Lock;
        public static CursorLockMode lockState { get => s_Lock; set { s_Lock = value; if (s_Mouse) Cursor.lockState = value; } }
        static readonly bool s_Mouse = Application.platform == RuntimePlatform.WindowsPlayer && Array.IndexOf(Environment.GetCommandLineArgs(), "-mouse") >= 0;      // the PC viewer, played by hand: Windows locks the mouse for all desktops, so a hidden test run must never ask for it

        // ---- set by GameStart once the game's code is there ----
        public static Func<bool> Talking = () => false, Cutscene = () => false, Overlay = () => false, CanSkip = () => false, Skipping = () => false, Running = () => false, RunStays = () => false;      // RunStays: one press starts running, the next one stops it (the game's option, on by default)
        public static Func<bool> InBag = () => false, Trapped = () => false;      // Trapped: a full-screen video of the Supporter Edition, which the game leaves by key only; a tap just pauses it
        static bool s_Trapped;
        public static Func<bool> Steered = () => false; static bool s_Steer;      // Steered: the crane game, the one window the game plays with the walking stick
        public static bool Hurry;      // the game wants its interact key pressed again and again
        public static bool Ready;
        public static string Mode => !s_Playing ? "menu" : s_Talk ? "talk" : "walk";

        // ---- the picture test ----
        public static bool Locked, Skips; static int s_Skip;      // Locked: nothing from outside reaches the game. Skips: goes on past talk and cutscenes by itself
        static void Alone(When mode, bool window)
        {
            s_Stick = Vector2.zero; s_Fingers.Clear(); s_Owner.Clear(); if (!Skips) return; s_Skip++; if (mode == When.Talk && window && s_MaySkip) { s_Now.Add(Skip); return; }      // the skip window wants its key held
            if (s_Skip % 30 == 0) { if (mode == When.Talk && !window && s_MaySkip) s_Now.Add(Pause); else { s_Now.Add(Interact); s_Now.Add(Submit); } }
        }

        // ---- the game's button hints (Prompts.cs) ----
        public static bool Prompts => (Application.platform == RuntimePlatform.Android || s_Script != null) && !s_Controller;
        public static (string name, string label) Called(int a)
        {
            if (a == MoveX || a == MoveY) return ("ring", "MOVE"); if (a == LookX || a == LookY || a == MouseX || a == MouseY) return ("look", "DRAG"); if (a == Cancel) return ("tap", "TAP"); if (a == 16 || a == 17 || a >= 18 && a <= 27) a = Wheel;
            foreach (var k in s_Keys) if (k.Action == a) return (k.Name, k.Label); return ("tap", "TAP");      // the rest are places on the screen
        }

        // ---- fingers ----
        struct Finger { public int Id; public Vector2 At, Delta; public bool Down, Up; }
        sealed class Move { public float From, To; public int Id; public Vector2 A, B; public Key On; public int Action = -1; }
        static readonly List<Finger> s_Fingers = new List<Finger>(); static List<Move> s_Script; static float s_Zero;

        // For tests: lines "press <from s> <to s> <finger> <button name>", "key <from s> <to s> <action number>" (no finger) and "drag <from s> <to s> <finger> <x0> <y0> <x1> <y1>", places as parts of the screen.
        public static void Script(IEnumerable<string> lines)
        {
            s_Script = new List<Move>(); s_Zero = Time.realtimeSinceStartup;
            foreach (var l in lines.Select(l => l.Split(' ')).Where(l => l[0] == "drag" || l[0] == "press" || l[0] == "key"))
            {
                float N(int i) => float.Parse(l[i], CultureInfo.InvariantCulture);
                if (l[0] == "key") s_Script.Add(new Move { From = N(1), To = N(2), Action = (int)N(3) }); else
                if (l[0] == "press") s_Script.Add(new Move { From = N(1), To = N(2), Id = (int)N(3), On = s_All.First(k => k.Name == l[4] || k.Action >= Digit && k.Name + k.Label == l[4]) }); else
                s_Script.Add(new Move { From = N(1), To = N(2), Id = (int)N(3), A = new Vector2(N(4), N(5)), B = new Vector2(N(6), N(7)) });
            }
        }
        static readonly HashSet<Move> s_Held = new HashSet<Move>();
        static void Fingers()
        {
            s_Fingers.Clear();
            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i); s_Fingers.Add(new Finger { Id = t.fingerId, At = t.position, Delta = t.deltaPosition, Down = t.phase == TouchPhase.Began, Up = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled });
            }
            if (s_Script == null) return;
            float now = Time.realtimeSinceStartup - s_Zero, last = now - Time.unscaledDeltaTime; var size = new Vector2(Screen.width, Screen.height);
            foreach (var m in s_Script)
            {
                Vector2 At(float t) => m.On != null ? Centre(m.On) : Vector2.Scale(Vector2.Lerp(m.A, m.B, (t - m.From) / (m.To - m.From)), size);
                bool on = now >= m.From && now < m.To, was = s_Held.Contains(m); if (!on && !was) continue;
                if (m.Action >= 0) { if (on) { s_Now.Add(m.Action); s_Held.Add(m); } else s_Held.Remove(m); continue; }
                s_Fingers.Add(new Finger { Id = 100 + m.Id, At = At(now), Delta = was ? At(now) - At(last) : Vector2.zero, Down = !was, Up = !on }); if (on) s_Held.Add(m); else s_Held.Remove(m);
            }
        }

        // ---- the buttons ----
        [Flags] enum When { Walk = 1, Talk = 2, Menu = 4 }
        sealed class Key { public int Action; public string Name, Label; public Vector2 At, MyAt; public float R, MyR, Size = 1; public When When; public Image Img; public Text Text; public Sprite Own; }
        // Places count from the right edge (x < 0) or the left edge, in 1/1080 of the screen's height.
        static readonly Key[] s_Keys =
        {
            new Key { Action = 31, Name = "use", Label = "USE", At = new Vector2(-155, 430), R = 82, When = When.Walk }, new Key { Action = 32, Name = "use2", Label = "USE 2", At = new Vector2(-405, 130), R = 72, When = When.Walk },
            new Key { Action = 2, Name = "jump", Label = "JUMP", At = new Vector2(-190, 210), R = 105, When = When.Walk }, new Key { Action = 5, Name = "interact", Label = "TALK", At = new Vector2(-370, 330), R = 88, When = When.Walk | When.Talk },
            new Key { Action = 14, Name = "crouch", Label = "CROUCH", At = new Vector2(-575, 120), R = 66, When = When.Walk }, new Key { Action = Sprint, Name = "sprint", Label = "RUN", At = new Vector2(-565, 295), R = 72, When = When.Walk },
            new Key { Action = 13, Name = "focus", Label = "ZOOM", At = new Vector2(-140, 620), R = 62, When = When.Walk }, new Key { Action = Wheel, Name = "tools", Label = "TOOLS", At = new Vector2(-330, 540), R = 66, When = When.Walk },
            new Key { Action = 15, Name = "inventory", Label = "BAG", At = new Vector2(-270, 975), R = 58, When = When.Walk }, new Key { Action = Skip, Name = "skip", Label = "SKIP", At = new Vector2(-270, 975), R = 58, When = When.Talk },
            new Key { Action = Pause, Name = "pause", Label = "MENU", At = new Vector2(-115, 975), R = 58, When = When.Walk | When.Talk | When.Menu },
            new Key { Action = FreeLook, Name = "freelook", Label = "LOOK", At = new Vector2(-140, 785), R = 58, When = When.Walk }, new Key { Action = Phone, Name = "phone", Label = "CALL", At = new Vector2(-425, 975), R = 58, When = When.Walk },
        };
        const float LookSpeed = 1.5f, WheelSpeed = 1.7f;
        // the pad for phone numbers, in place of the other buttons while CALL is on
        static readonly Key[] s_Pad = Enumerable.Range(0, 10).Select(n => new Key { Action = Digit + n, Name = "digit", Label = n.ToString(), At = n == 0 ? new Vector2(-340, 170) : new Vector2(-500 + (n - 1) % 3 * 160, 650 - (n - 1) / 3 * 160), R = 70, When = When.Walk }).ToArray();
        static readonly Key[] s_All = s_Keys.Concat(s_Pad).ToArray(); static bool s_Calling, s_MayCall;
        public static Func<bool> CanCall = () => false; public static Action<int> Dial = n => { };      // set by GameStart
        static readonly Key s_StickKey = new Key { Name = "stick", Label = "MOVE", At = new Vector2(300, 290), R = 150 };      // where it rests; it jumps to the finger
        // The performance overlay (Speed.cs) is moved and resized in the same editor. Its circle there stands for the text's corner.
        static readonly Key s_StatsKey = new Key { Name = "stats", Label = "STATS", At = new Vector2(75, 1010), R = 55 };
        public static void StatsPlace(out Vector2 at, out float size)
        {
            if (s_StatsKey.MyR == 0) Load(); var k = s_StatsKey; float r = k.R * k.Size * Unit; var c = Centre(k); at = new Vector2(c.x < Screen.width / 2f ? Mathf.Max(Screen.safeArea.xMin, c.x - r) : Mathf.Min(Screen.safeArea.xMax, c.x + r), c.y < Screen.height / 2f ? Mathf.Max(Screen.safeArea.yMin, c.y - r) : Mathf.Min(Screen.safeArea.yMax, c.y + r)); size = k.Size;
        }
        static float StickR => s_StickKey.MyR; static float s_LookSpeed = 1, s_Opacity = 1; static bool s_StickRuns = true, s_StickFixed;
        // One line per button: name, label, place, radius. The build puts it into the app for the launcher's editor (Editor/Manifest.cs).
        public static string Defaults() => string.Concat(s_Keys.Append(s_StickKey).Append(s_StatsKey).Select(k => string.Format(CultureInfo.InvariantCulture, "{0}|{1}|{2}|{3}|{4}\n", k.Name, k.Label, k.At.x, k.At.y, k.R)));
        // The player's own: "pos_<name> = <x> <y> <size>" (x as above), "size", "opacity", "look_speed", "stick_run" (on: pushed far out it runs), "stick_fixed" (on: it stays in its place and answers at once to where the thumb is). Whatever is missing or unreadable stays as made.
        static DateTime s_Read; static string Settings => Path.Combine(Application.persistentDataPath, "config", "controls.ini");
        static void Load()
        {
            var ini = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); s_Read = File.Exists(Settings) ? File.GetLastWriteTimeUtc(Settings) : default;
            try { if (File.Exists(Settings)) foreach (var l in File.ReadAllLines(Settings)) { int i = l.IndexOf('='); if (i > 0 && l[0] != ';' && l[0] != '#') ini[l.Substring(0, i).Trim()] = l.Substring(i + 1).Trim(); } } catch (IOException) { }
            float N(string t, float def, float min, float max) => float.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) && !float.IsNaN(v) ? Mathf.Clamp(v, min, max) : def;
            float Get(string key, float min, float max) => ini.TryGetValue(key, out var t) ? N(t, 1, min, max) : 1;
            float all = Get("size", .5f, 2); s_Opacity = Get("opacity", .1f, 1); s_LookSpeed = Get("look_speed", .1f, 5); s_StickRuns = !(ini.TryGetValue("stick_run", out var sr) && sr == "off"); s_StickFixed = ini.TryGetValue("stick_fixed", out var sf) && sf == "on";
            foreach (var k in s_All.Append(s_StickKey).Append(s_StatsKey))
            {
                k.Size = 1; k.MyAt = k.At; k.MyR = k.R * (k.Action >= Digit ? Mathf.Min(all, 1.1f) : all); if (!ini.TryGetValue("pos_" + k.Name, out var t)) continue; var w = t.Split(' '); if (w.Length != 3 || w.Any(x => !float.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out _))) continue;
                k.MyAt = new Vector2(N(w[0], k.At.x, -4000, 4000), N(w[1], k.At.y, 0, 1080)); k.Size = N(w[2], 1, .4f, 3); k.MyR *= k.Size;
            }
        }
        public static void Again() { if (s_Ui != null && s_Read != (File.Exists(Settings) ? File.GetLastWriteTimeUtc(Settings) : default)) { Build(); Speed.Moved(); } }      // back in the game, maybe from the launcher
        const int OnLook = -1, OnStick = -2, OnTap = -3, OnNothing = -4;
        static HashSet<int> s_Now = new HashSet<int>(), s_Before = new HashSet<int>(); static readonly Dictionary<int, int> s_Owner = new Dictionary<int, int>(); static readonly Dictionary<int, When> s_OwnerMode = new Dictionary<int, When>();
        static bool s_Run, s_Far, s_Push; static int s_Frame = -1; static Vector2 s_Stick, s_StickAt, s_Look; static bool s_Playing, s_Talk, s_Window, s_MaySkip, s_Controller, s_Told; static When s_Mode;
        // While talking there is no pause menu, only the skip window, and only where the game allows skipping.
        static bool Shown(Key k, When mode) => mode == 0 && s_Trapped && k.Action == Pause || (k.When & mode) != 0 && (mode != When.Walk || (k.Action >= Digit ? s_Calling : k.Action == Phone ? s_MayCall : !s_Calling || k.Action == Pause)) && (mode != When.Talk || (k.Action == Interact ? Hurry : k.Action == Skip ? s_MaySkip : s_Window));
        static float Unit => Screen.height / 1080f;
        static Vector2 Centre(Key k)      // never off the screen, whatever screen the places were chosen on
        {
            var a = Screen.safeArea; float r = k.MyR * .5f * Unit; return new Vector2(Mathf.Clamp(k.MyAt.x < 0 ? a.xMax + k.MyAt.x * Unit : a.xMin + k.MyAt.x * Unit, r, Screen.width - r), Mathf.Clamp(k.MyAt.y * Unit, r, Screen.height - r));
        }

        static void Sample()
        {
            if (!Ready || s_Frame == Time.frameCount) return; s_Frame = Time.frameCount; if (s_StickKey.MyR == 0) Load();
            var t = s_Before; s_Before = s_Now; s_Now = t; s_Now.Clear(); s_Look = Vector2.zero; Fingers();
            bool window = s_Window = Overlay(); s_Talk = (Talking() || Cutscene()) && (window || s_Lock == CursorLockMode.Locked); s_Playing = s_Talk || s_Lock == CursorLockMode.Locked; var mode = s_Talk ? When.Talk : s_Playing ? When.Walk : window ? When.Menu : 0;
            s_Run = mode == When.Walk && Running(); if (mode != When.Walk) s_MayCall = false; else if (Time.frameCount % 10 == 0) s_MayCall = CanCall(); s_Calling &= s_MayCall; s_MaySkip = mode == When.Talk && (window ? Skipping() : CanSkip());
            if (mode != When.Menu) s_Steer = false; else if (Time.frameCount % 10 == 0) s_Steer = Steered();
            if (mode != s_Mode) { s_Mode = mode; Diary.Mode(mode == 0 ? "choosing" : mode.ToString().ToLowerInvariant()); foreach (var f in s_Fingers) if (s_Owner.ContainsKey(f.Id)) s_Owner[f.Id] = OnNothing; }      // a finger from before must not press something new
            if (mode != 0) s_Trapped = false; else if (Time.frameCount % 10 == 0) s_Trapped = Trapped();
            Input.simulateMouseWithTouches = !s_Playing;      // else the stick would also be the left mouse button
            if (Locked) Alone(mode, window); bool stick = false;
            foreach (var f in s_Fingers)
            {
                if (f.Down)
                {
                    int who = OnNothing; float best = 1.15f; foreach (var k in s_All) if (Shown(k, mode)) { float d = (f.At - Centre(k)).magnitude / (k.MyR * Unit); if (d < best) { best = d; who = k.Action; } }      // moved buttons may overlap: the nearer one
                    if (who == OnNothing && s_Steer && !s_Owner.ContainsValue(OnStick)) { who = OnStick; var rest = Centre(s_StickKey); s_StickAt = (f.At - rest).magnitude < StickR * 1.3f * Unit ? rest : f.At; }      // on the stick, or a swipe from anywhere
                    if (who == OnNothing && mode != When.Walk) who = OnTap;
                    if (who == OnNothing && mode == When.Walk) { if ((s_StickFixed ? (f.At - Centre(s_StickKey)).magnitude < StickR * 1.3f * Unit : (s_StickKey.MyAt.x < 0 ? Screen.width - f.At.x : f.At.x) < Screen.width * .42f) && !s_Owner.ContainsValue(OnStick)) { who = OnStick; s_StickAt = s_StickFixed ? (Vector2)Centre(s_StickKey) : f.At; } else who = OnLook; }
                    s_Owner[f.Id] = who; Diary.Press(who == OnLook ? "look" : who == OnStick ? "stick" : who == OnTap ? "tap" : who == OnNothing ? "nothing" : s_All.First(k => k.Action == who).Name, f.At);
                    if (who == OnTap && mode == When.Menu) { s_BagTap = InBag() ? f.Id : -1; s_BagAt = f.At; s_BagSince = Time.realtimeSinceStartup; }
                    if (who == Phone) { s_Calling = !s_Calling; s_Owner[f.Id] = OnNothing; } else if (who >= Digit) Dial(who - Digit);
                }
                if (!s_Owner.TryGetValue(f.Id, out int o)) continue;
                if (f.Up && f.Id == s_BagTap) { s_BagTap = -1; if (mode == When.Menu && Time.realtimeSinceStartup - s_BagSince < .4f && (f.At - s_BagAt).magnitude < 25 * Unit && InBag() && Empty(f.At)) s_BagClose = Time.realtimeSinceStartup + 4; }
                if (f.Up) { s_Owner.Remove(f.Id); if (!f.Down) continue; }      // a tap within one frame still counts
                if (o == OnStick)
                {
                    stick = true; var d = (f.At - s_StickAt) / (StickR * Unit); s_Stick = Vector2.ClampMagnitude(d, 1); if (s_Stick.magnitude < (s_Steer ? .5f : .12f)) s_Stick = Vector2.zero;      // the crane goes all the way at the slightest push, and a wrong way starts it over
                    bool far = !s_Steer && s_StickRuns && d.magnitude > 1.35f; s_Push = far && (s_Push || !s_Far) && !(s_Run && RunStays()); s_Far = far; if (s_Push) s_Now.Add(Sprint);      // pushed far out: run. Where a press starts and the next one stops it: one press on the way out, so the button can still stop it
                }
                else if (o == OnTap) { s_Now.Add(Interact); if (mode == When.Talk && !window) s_Now.Add(Submit); if (mode == 0) s_Now.Add(Jump); }      // cutscenes and some windows wait for the interact key; "press any key" on the title takes jump, but not interact (submit would also press the chosen menu line)
                else if (o == Skip) s_Now.Add(window ? Skip : Pause);      // the game skips in two steps: the pause key opens its skip window, then the skip key is held
                else if (o == Pause && mode == When.Menu) { if (f.Down && InBag()) s_BagClose = Time.realtimeSinceStartup + 4; s_Now.Add(Cancel); s_Now.Add(Pause); }      // one step back in a menu, or out of it
                else if (o == Pause && mode == 0) s_Now.Add(Cancel);
                else if (o >= 0) s_Now.Add(o);
                // Dragging turns the view, also from a button: aim while using, zooming or jumping. On the tool button it moves the wheel's pointer.
                if (mode == When.Walk && o != OnStick && o != OnNothing && !f.Down) s_Look += f.Delta / Unit * (o == Wheel ? WheelSpeed : LookSpeed * s_LookSpeed);
            }
            // The bag refuses to close while it is still opening (about 2 s): ask again until it does.
            if (s_BagClose > 0) { if (mode != When.Menu || Time.realtimeSinceStartup > s_BagClose || !InBag()) s_BagClose = 0; else if (!s_Before.Contains(Cancel) && Time.frameCount % 8 == 0) s_Now.Add(Cancel); }
            if (!stick) { s_Stick = Vector2.zero; s_Far = s_Push = false; }
            if (s_Fingers.Count > 0) s_Controller = false; if (s_Controller != s_Told) { s_Told = s_Controller; EnaPort.Prompts.Again(); }
            Draw(mode, stick);
        }
        // A short tap beside everything closes the bag. Not empty: whatever takes a press, and the picture of the item, which is there to be turned.
        static int s_BagTap = -1; static Vector2 s_BagAt; static float s_BagSince, s_BagClose; static readonly List<UnityEngine.EventSystems.RaycastResult> s_Hits = new List<UnityEngine.EventSystems.RaycastResult>();
        static bool Empty(Vector2 at)
        {
            var es = UnityEngine.EventSystems.EventSystem.current; if (es == null) return false; es.RaycastAll(new UnityEngine.EventSystems.PointerEventData(es) { position = at }, s_Hits); var hit = s_Hits.Count > 0 ? s_Hits[0].gameObject : null;
            var takes = hit == null ? null : UnityEngine.EventSystems.ExecuteEvents.GetEventHandler<UnityEngine.EventSystems.IPointerClickHandler>(hit) ?? UnityEngine.EventSystems.ExecuteEvents.GetEventHandler<UnityEngine.EventSystems.IPointerDownHandler>(hit); bool empty = takes == null && (hit == null || hit.GetComponent<RawImage>() == null);
            Diary.Write($"bag tapped on {(hit == null ? "nothing" : hit.name)}{(takes == null ? "" : ", button " + takes.name)}{(empty ? ": closes" : "")}"); return empty;
        }
        // Called every frame, also when nothing in the game asks. A controller in use hides the buttons until the next finger.
        public static string Buttons() => string.Join(" ", s_All.Where(k => Shown(k, s_Mode)).Select(k => { var p = Centre(k); return $"[key-{k.Name}{(k.Action >= Digit ? k.Label : "")} {p.x:0},{Screen.height - p.y:0}]"; }));      // for tests: where a finger has to go
        public static void Tick() { Sample(); if (Ready && s_Fingers.Count == 0) for (int i = 0; i < 20 && !s_Controller; i++) if (Input.GetKey(KeyCode.JoystickButton0 + i)) s_Controller = true; if (Ready && s_Fingers.Count == 0 && !s_Controller && Mathf.Abs(Input.GetAxisRaw("Joy1Axis1")) + Mathf.Abs(Input.GetAxisRaw("Joy1Axis2")) > .6f) s_Controller = true; }

        // ---- drawing ----
        static GameObject s_Ui; static Vector2 s_Size; static Rect s_Area; static RectTransform s_Ring, s_Knob;
        // measuring only: buttons hidden but still working; the stick's knob moving all the time, as under a thumb
        public static bool Hidden, Wiggle;
        static void Draw(When mode, bool stick)
        {
            if (s_Ui == null || s_Size != new Vector2(Screen.width, Screen.height) || s_Area != Screen.safeArea) Build();      // also after a turn of the phone
            var ui = s_Ui.GetComponent<Canvas>(); if (ui.enabled == Hidden) ui.enabled = !Hidden;
            foreach (var k in s_All)
            {
                bool on = Shown(k, mode) && !s_Controller, down = s_Now.Contains(k.Action) || s_Run && k.Action == Sprint || s_Calling && k.Action == Phone; if (k.Img.gameObject.activeSelf != on) k.Img.gameObject.SetActive(on); if (!on) continue;
                if (k.Own == null) { var want = down ? s_Down : s_Up; if (k.Img.sprite != want) k.Img.sprite = want; }
                var c = k.Own == null ? Color.white : new Color(1, 1, 1, down ? 1 : .75f); if (k.Img.color != c) k.Img.color = c; var size = Vector3.one * (down ? .92f : Hurry && k.Action == Interact ? 1.15f + .1f * Mathf.Sin(Time.unscaledTime * 18) : 1); if (k.Img.transform.localScale != size) k.Img.transform.localScale = size;
            }
            bool show = (mode == When.Walk || s_Steer) && !s_Controller; if (s_Ring.gameObject.activeSelf != show) { s_Ring.gameObject.SetActive(show); s_Knob.gameObject.SetActive(show); } if (!show) return;
            Vector3 at = stick ? s_StickAt : Centre(s_StickKey), knob = at + (Vector3)((Wiggle ? new Vector2(Mathf.Sin(Time.unscaledTime * 7), Mathf.Cos(Time.unscaledTime * 5)) : s_Stick) * StickR * Unit); if (s_Ring.position != at) s_Ring.position = at; if (s_Knob.position != knob) s_Knob.position = knob;
        }

        // Placeholder: dark middle, white ring, thin dark edge; readable on bright and dark ground.
        static Sprite s_Up, s_Down;
        static Sprite Disc(float shade, float middle, float ring)
        {
            const int n = 192; var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float r = new Vector2(x - n / 2f + .5f, y - n / 2f + .5f).magnitude / (n / 2f), white = Mathf.Clamp01((r - .89f) * 60) * Mathf.Clamp01((.955f - r) * 60), edge = Mathf.Clamp01((r - .955f) * 60 + 1) * Mathf.Clamp01((1 - r) * 40);
                float a = r < .92f ? Mathf.Lerp(middle, ring, white) : Mathf.Max(ring * white, .45f * edge), c = r < .92f ? Mathf.Lerp(shade, 1, white) : white; byte b = (byte)(c * 255); px[y * n + x] = new Color32(b, b, b, (byte)(a * 255));
            }
            tex.SetPixels32(px); tex.Apply(false, true); return Whole(tex);
        }
        // The same button as a small picture for the game's hints: darker, with bold letters. The letters come from the font's own sheet.
        public static Sprite Picture(string name, string label)
        {
            var own = name == "digit" ? null : Own(name); if (own != null) return own; const int n = 192; var font = Resources.GetBuiltinResource<Font>("Arial.ttf"); int size = 80; float wide; CharacterInfo ch;
            do { size -= 2; font.RequestCharactersInTexture(label, size, FontStyle.Bold); wide = 0; foreach (char c in label) if (font.GetCharacterInfo(c, out ch, size, FontStyle.Bold)) wide += ch.advance; } while (wide > n * .8f && size > 20);
            var rt = RenderTexture.GetTemporary(n, n, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear); var old = RenderTexture.active; RenderTexture.active = rt; GL.Clear(true, true, Color.clear); GL.PushMatrix(); GL.LoadPixelMatrix(0, n, 0, n); font.material.SetPass(0); GL.Begin(GL.QUADS); GL.Color(Color.white); float at = (n - wide) / 2, low = n / 2f - size * .36f;
            foreach (char c in label) if (font.GetCharacterInfo(c, out ch, size, FontStyle.Bold))
            {
                void P(Vector2 uv, float x, float y) { GL.TexCoord2(uv.x, uv.y); GL.Vertex3(at + x, low + y, 0); }
                P(ch.uvBottomLeft, ch.minX, ch.minY); P(ch.uvTopLeft, ch.minX, ch.maxY); P(ch.uvTopRight, ch.maxX, ch.maxY); P(ch.uvBottomRight, ch.maxX, ch.minY); at += ch.advance;
            }
            GL.End(); GL.PopMatrix(); var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "EnaPort " + name }; tex.ReadPixels(new Rect(0, 0, n, n), 0, 0); RenderTexture.active = old; RenderTexture.ReleaseTemporary(rt); var px = tex.GetPixels32();
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float r = new Vector2(x - n / 2f + .5f, y - n / 2f + .5f).magnitude / (n / 2f), ring = Mathf.Clamp01((r - .86f) * 60) * Mathf.Clamp01((.96f - r) * 60), t = px[y * n + x].r / 255f; byte b = (byte)(255 * Mathf.Max(ring, t)); px[y * n + x] = new Color32(b, b, b, (byte)(255 * Mathf.Max(Mathf.Max(ring, t), .75f) * Mathf.Clamp01((1 - r) * 60))); }
            tex.SetPixels32(px); tex.Apply(true, true); return Whole(tex);
        }
        public static void Pad(bool used) => s_Controller = used;      // tests
        static Sprite Whole(Texture2D t) => Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f));
        static Sprite Own(string name)
        {
            var f = Path.Combine(Application.persistentDataPath, "buttons", name + ".png"); if (!File.Exists(f)) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp }; return t.LoadImage(File.ReadAllBytes(f), true) ? Whole(t) : null;
        }
        static void Build()
        {
            Load(); if (s_Ui != null) UnityEngine.Object.Destroy(s_Ui); s_Size = new Vector2(Screen.width, Screen.height); s_Area = Screen.safeArea;
            s_Ui = new GameObject("EnaPort touch"); UnityEngine.Object.DontDestroyOnLoad(s_Ui); var c = s_Ui.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 32767; /* the highest: the game's black bars are at 30000, its letterbox reactor at 32000 */ if (s_Opacity < 1) s_Ui.AddComponent<CanvasGroup>().alpha = s_Opacity;
            if (s_Up == null) { s_Up = Disc(0, .5f, .5f); s_Down = Disc(1, .4f, .9f); } var font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            Image Circle(float r, Sprite sp) { var g = new GameObject("c"); g.transform.SetParent(s_Ui.transform, false); var i = g.AddComponent<Image>(); i.sprite = sp; i.raycastTarget = false; i.rectTransform.sizeDelta = Vector2.one * 2 * r * Unit; return i; }
            s_Ring = Circle(StickR, Own("ring") ?? Disc(0, .2f, .4f)).rectTransform; s_Knob = Circle(65f / 150 * StickR, Own("knob") ?? Disc(1, .3f, .6f)).rectTransform;
            foreach (var k in s_All)
            {
                k.Own = Own(k.Name); k.Img = Circle(k.MyR, k.Own ?? s_Up); k.Img.rectTransform.position = Centre(k); if (k.Own != null && k.Action < Digit) continue;      // one blank picture for all digits: the number goes on it
                var g = new GameObject("t"); g.transform.SetParent(k.Img.transform, false); var t = g.AddComponent<Text>(); t.font = font; t.text = k.Label; t.fontSize = Mathf.RoundToInt((k.R < 70 ? 24 : 30) * k.MyR / k.R * Unit); t.alignment = TextAnchor.MiddleCenter; t.color = Color.white; t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Overflow;
                var o = g.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, .8f); o.effectDistance = Vector2.one * 1.5f * Unit; t.rectTransform.sizeDelta = k.Img.rectTransform.sizeDelta;
            }
        }
    }
}
