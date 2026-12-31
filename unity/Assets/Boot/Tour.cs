using System; using System.Collections; using System.IO; using System.Linq; using UnityEngine; using UnityEngine.SceneManagement;

namespace EnaPort
{
    // Where the game keeps its saves and settings (tools/stage, 5e, sends its question here). During the tour that is a folder of its own, made fresh each time: the player's saves are never opened, so neither the tour nor a crash in it can change them.
    // GPL-3.0-or-later.
    public static class Keep
    {
        public static bool Apart; static string Own => Path.Combine(Application.persistentDataPath, "tour");
        public static string get_persistentDataPath() => Apart ? Own : Application.persistentDataPath;
        public static void Start(bool apart)      // before any of the game's code runs
        {
            Apart = apart; try { if (Directory.Exists(Own)) Directory.Delete(Own, true); } catch (Exception e) { Diary.Write("the tour's folder can't be emptied: " + e.Message); }
            if (!apart) return; Directory.CreateDirectory(Own); var p = Path.Combine(Application.persistentDataPath, "preferences.json"); if (File.Exists(p)) File.Copy(p, Path.Combine(Own, "preferences.json"), true);      // the player's picture settings, as a copy
        }
    }

    // The picture test's tour (launcher, "Help"): goes to fixed places in every level by itself and takes the same pictures and times at each, so that reports of different phones can be compared. Nothing the player touches reaches the game;
    // a finger held for 3 s ends it. At the end the app closes, because the game in memory is not the player's.
    public static class Tour
    {
        // the level, a name for the log, where to stand (NaN: where the level puts the player) and look (degrees down, round), and whether the long list of steps is taken
        static readonly (string scene, string name, float x, float y, float z, float down, float round, bool all)[] s_Places =
        {
            ("Hub", "stall", 2.86f, 3, 60.39f, -14, 105, true), ("Hub", "mist", 1.77f, 3, 55.23f, -12, 85, false), ("USBright", "start", float.NaN, 0, 0, 0, 0, false), ("USBright", "street", -20.5f, 0.2f, -14.5f, -4, 60, false), ("USDark", "start", float.NaN, 0, 0, 0, 0, false),
            ("Core", "start", float.NaN, 0, 0, 0, 0, false), ("PurgeON", "start", float.NaN, 0, 0, 0, 0, false), ("Outworld", "start", float.NaN, 0, 0, 0, 0, false), ("LostVillage", "huts", 1, 0.2f, -60, 0, 0, false), ("RainbowRoad", "start", float.NaN, 0, 0, 0, 0, false), ("Bathroom", "start", float.NaN, 0, 0, 0, 0, false), ("D1Grey", "start", float.NaN, 0, 0, 0, 0, false),
        };
        public static string First => Quickly ? Quick.First : Stuttering ? Stutter.First : s_Places[0].scene; public static bool On, Stuttering, Quickly; public static int From = 1; static bool s_Stop; static float s_Held;
        public static void Tick() { if (!On) return; s_Held = Input.touchCount > 0 || Input.GetMouseButton(0) ? s_Held + Time.unscaledDeltaTime : 0; if (s_Held > 3) s_Stop = true; }
        public static bool Stopped => s_Stop; static string Title => Quickly ? "Full check" : Stuttering ? "Stutter test" : "Picture test"; public static bool Is(string test) => test == "tour" || test == "stutter" || test == "quick";

        public static void Begin()
        {
            On = Check.Running = true; Touch.Locked = Touch.Hidden = true; Check.Say(Title + ": starting\nIt runs by itself. Your saves are not used.\nTo stop, hold a finger on the screen."); Check.Behind(true);
        }
        public static IEnumerator Run(Action<string> log)
        {
            On = Check.Running = true; Touch.Locked = true; Touch.Hidden = true; Screen.sleepTimeout = SleepTimeout.NeverSleep; if (Quickly) { yield return Quick.Run(log); yield break; } if (Stuttering) { yield return Stutter.Run(log); yield break; } int n = 0; string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss"); log($"tour: {s_Places.Length} places, own saves in {Keep.get_persistentDataPath()}");
            foreach (var p in s_Places)
            {
                n++; if (s_Stop) break; if (n < From) continue; Check.Say($"Picture test: place {n} of {s_Places.Length}\nIt runs by itself. Your saves are not used.\nTo stop, hold a finger on the screen."); Check.Behind(true); log($"tour {n}: {p.scene}, {p.name}");
                if (!Application.CanStreamedLevelBeLoaded(p.scene)) { log($"tour {n}: {p.scene} is not here"); continue; } yield return Arrive(log, p.scene, n); if (s_Stop) break; if (Camera.main == null) { log($"tour {n}: no camera, left out"); continue; }
                if (!float.IsNaN(p.x)) { bool there = false; try { Stand(new Vector3(p.x, p.y, p.z), p.down, p.round); there = true; } catch (Exception e) { log($"tour {n}: can't stand there: {e.Message}"); } if (!there) continue; }
                yield return new WaitForSecondsRealtime(3); var c = Camera.main; log($"tour {n}: camera at {c.transform.position}, looks {c.transform.eulerAngles}"); Check.Behind(false); yield return Check.Place(log, $"{stamp}-{n:00}-{p.scene}-{p.name}", $"Picture test, place {n} of {s_Places.Length}", p.all);
            }
            yield return End(log, "Picture test");
        }
        // The game rolls dice per save: Rainbow Road, for one, comes with a crowd or with a performance instead. The tests' own save gets the same number everywhere, so that every phone is shown the same.
        public static int Dice = 2; static void Roll(Action<string> log)
        {
            if (!Keep.Apart) return; try { var t = Type.GetType("JoelG.ENA4.SaveFile, JoelG.ENA4", true); var all = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic; var save = t.GetProperty("CurrentSave", all).GetValue(null); if (save == null) { log("tour: no save yet, its dice stay"); return; } save.GetType().GetField("saveHash", all).SetValue(save, Dice); } catch (Exception e) { log("tour: the dice can't be set: " + e.Message); }
        }
        public static IEnumerator Arrive(Action<string> log, string scene, int n)
        {
            Check.Behind(true); Roll(log); if (SceneManager.GetActiveScene().name != scene)      // skipping may have led to another level
            {
                if (!Application.CanStreamedLevelBeLoaded(scene)) { log($"tour {n}: {scene} is not here"); yield break; } Time.timeScale = 1; AsyncOperation go = SceneManager.LoadSceneAsync(scene); while (!go.isDone) yield return null;
            }
            // levels that open with a cutscene or talk: skipped the way a player would, for at most 45 s
            float t = Time.realtimeSinceStartup, calm = 0; while (calm < 2.5f && Time.realtimeSinceStartup - t < 45 && !s_Stop) { Touch.Skips = Touch.Mode != "walk"; yield return null; calm = Touch.Mode == "walk" && Near() ? calm + Time.unscaledDeltaTime : 0; }
            Touch.Skips = false; if (calm < 2.5f && !s_Stop) log($"tour {n}: still {Touch.Mode} after 45 s, camera {(Near() ? "with" : "away from")} the player");
        }
        public static IEnumerator End(Action<string> log, string title)
        {
            Check.Behind(true); log(s_Stop ? "tour: stopped by the player" : "tour: done"); Check.Say(title + (s_Stop ? " stopped." : " finished.") + "\nThe game closes now. Then open \"Help\" in the launcher and share a report.\nYour saves were not touched."); yield return new WaitForSecondsRealtime(s_Stop ? 3 : 7); Leave();
        }
        static bool Near()      // a cutscene has a camera of its own, also in the moments when nobody talks
        {
            var c = Camera.main; var me = UnityEngine.Object.FindObjectOfType(Type.GetType("JoelG.ENA4.PlayerCore, JoelG.ENA4", true)) as Component; return c != null && me != null && (c.transform.position - me.transform.position).sqrMagnitude < 9;
        }
        public static void Stand(Vector3 at, float down, float round)
        {
            var me = UnityEngine.Object.FindObjectOfType(Type.GetType("JoelG.ENA4.PlayerCore, JoelG.ENA4", true)) as Component; var move = me.GetComponent(Type.GetType("JoelG.ENA4.PlayerMover, JoelG.ENA4", true)); move.GetType().GetMethod("Teleport", new[] { typeof(Vector3), typeof(bool), typeof(bool) }).Invoke(move, new object[] { at, false, true });
            var view = me.GetComponentInChildren(Type.GetType("JoelG.ENA4.PlayerViewer, JoelG.ENA4", true)); view.GetType().GetMethod("ImmediatelySetRotation", new[] { typeof(float), typeof(float) }).Invoke(view, new object[] { down, round });
        }
        static void Leave()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try { using var p = new AndroidJavaClass("com.unity3d.player.UnityPlayer"); using var a = p.GetStatic<AndroidJavaObject>("currentActivity"); a.Call("finish"); } catch (Exception e) { Diary.Write("can't close: " + e.Message); Application.Quit(); }      // back to the launcher; ending the activity ends the game's process
#else
            Application.Quit();
#endif
        }
    }
}
