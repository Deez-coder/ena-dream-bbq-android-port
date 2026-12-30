using System; using System.Collections; using System.Collections.Generic; using System.Linq; using System.Runtime.InteropServices;
using UnityEngine; using UnityEngine.Playables; using UnityEngine.Video;

namespace EnaPort
{
    // Sound and picture of cutscenes on a phone that is too slow for them. The game compares the video's clock with the sound's place, and sets the sound to the picture's place when they are apart.
    // A cutscene's clock is game time, and Unity lets at most 0.1 s of it pass in one picture (the game's setting). Below 10 pictures a second the clock therefore runs slow, the sound is set back, and as the
    // picture is even further behind than the clock, that happens again in every picture: the player hears one moment over and over. One long stop sets it back once. (Talking characters' videos run on real time.)
    //  1. while such a sound plays, a picture may take up to a second of game time: clock and sound stay together, only pictures are left out;
    //  2. if the sound is still ahead, it waits until the clock has caught up: a short silence, nothing twice. If it is behind, it goes to the clock, not to the picture;
    //  3. the game starts a video anew when its picture is late for 1 s. On a slow phone it is late again a second later and never gets to show one. Now that takes 30 pictures of the game (tools/stage, 5d). GPL-3.0-or-later.
    public static class Cutscene
    {
        const float Most = 1; public static bool Off; public static int Waits, Backs; public static Action<string> Log;
        sealed class Voice { public int Seen, At; public bool Waits; public VideoPlayer Video; }      // At: the sound's place while it waits, ms
        static readonly Dictionary<IntPtr, Voice> s_Voices = new Dictionary<IntPtr, Voice>(); static int s_Last = -10; static float s_Was = -1; static readonly List<IntPtr> s_Old = new List<IntPtr>();

        // the game asks where a sound is: only cutscenes and talking characters do that, once a picture while they compare
        public static void Asked(IntPtr h) { if (!s_Voices.TryGetValue(h, out var v)) s_Voices[h] = v = new Voice(); v.Seen = s_Last = Time.frameCount; }
        // the game moves a sound; true = done here
        public static bool Moves(IntPtr h, int to)
        {
            if (!s_Voices.TryGetValue(h, out var v) || v.Seen < Time.frameCount - 1) return false; int at = 0; if (SoundNative.Place(h, ref at) != 0) return false; if (to < at - 40) Backs++; if (Off) return false;
            bool paused = false; SoundNative.FMOD_Studio_EventInstance_GetPaused(h, ref paused); if (paused && !v.Waits) return false;      // paused by the game itself: it may put it where it likes
            if (v.Video == null || !v.Video.isPlaying || Far(v.Video, to) > 5) { v.Video = null; foreach (var x in Resources.FindObjectsOfTypeAll<VideoPlayer>()) if (x.isPlaying && Far(x, to) <= 5) { v.Video = x; break; } if (v.Video == null) { v.Waits = false; return false; } }
            int clock = (int)(v.Video.clockTime * 1000); if (clock >= at) { if (v.Waits) { v.Waits = false; SoundNative.Pause(h, false); } SoundNative.Move(h, clock + 40); return true; }
            v.At = at; if (!v.Waits) { v.Waits = true; Waits++; Log?.Invoke($"sound waits {at - clock} ms for its video"); SoundNative.Pause(h, true); } return true;
        }
        static double Far(VideoPlayer x, int to) => Math.Min(Math.Abs(x.time * 1000 + 84 - to), Math.Abs(x.clockTime * 1000 + 60 - to));      // the two ways the game works out the new place
        // the game starts or stops a sound, the first in every picture; true = done here
        public static bool Pauses(IntPtr h, bool stop)
        {
            if (!s_Voices.TryGetValue(h, out var v) || !v.Waits) return false; if (!stop && v.Seen >= Time.frameCount - 1 && v.Video != null && v.Video.isPlaying && v.Video.clockTime * 1000 < v.At) return true; v.Waits = false; return false;
        }
        // the game counts how long a cutscene's picture has been late, up to 1 s (tools/stage, 5d)
        public static float Late(float so, float to, float dt) => Mathf.MoveTowards(so, to, Off ? dt : Mathf.Min(dt, 1 / 30f));
        // once a picture
        public static void Tick()
        {
            bool on = !Off && Time.frameCount - s_Last <= 1; if (on && s_Was < 0) { s_Was = Time.maximumDeltaTime; Time.maximumDeltaTime = Mathf.Max(s_Was, Most); } else if (!on && s_Was >= 0) { Time.maximumDeltaTime = s_Was; s_Was = -1; }
            if (s_Voices.Count == 0 || Time.frameCount % 64 != 0) return; s_Old.Clear(); foreach (var v in s_Voices) if (v.Value.Seen < Time.frameCount - 600) s_Old.Add(v.Key); foreach (var h in s_Old) s_Voices.Remove(h);
        }

        public static void Timeline(string name, Action<string> log)
        {
            const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            foreach (var d in Resources.FindObjectsOfTypeAll<PlayableDirector>().Where(d => d.gameObject.scene.IsValid() && d.playableAsset != null))
            {
                if (name != "") { if (d.name != name) continue; for (var t = d.transform; t != null; t = t.parent) t.gameObject.SetActive(true); d.time = 0; d.Play(); log($"timeline {name}: plays, {d.timeUpdateMode}"); return; }
                var said = new List<string>(); foreach (var o in d.playableAsset.outputs)
                {
                    if (o.sourceObject == null || !(o.sourceObject.GetType().GetMethod("GetClips")?.Invoke(o.sourceObject, null) is IEnumerable clips)) continue;
                    foreach (var c in clips) { var a = c.GetType().GetProperty("asset").GetValue(c); if (a == null || a.GetType().Name != "ScreenSpaceVideoPlayableAsset") continue; var e = a.GetType().GetField("videoAudioRef", Any).GetValue(a); var v = a.GetType().GetProperty("VideoClip").GetValue(a) as VideoClip; said.Add($"{(v == null ? "?" : v.name)} from {c.GetType().GetProperty("start").GetValue(c)}, sound {!(bool)e.GetType().GetProperty("IsNull").GetValue(e)}, leads {a.GetType().GetField("controlPlayableDirector", Any).GetValue(a)}"); }
                }
                if (said.Count > 0) log($"timeline '{d.name}' ({d.timeUpdateMode}, {d.duration:0.0} s): {string.Join("; ", said)}");
            }
        }

        // test line "sync <s> <seconds> [fps]" (made that slow): real time, the video's clock, the video's picture and the sound's place side by side
        public static IEnumerator Watch(float seconds, int fps, Action<string> log)
        {
            float start = Time.realtimeSinceStartup, next = 0; int back = 0, was = -1; long repeated = 0; int waits = Waits, n = 0; float worst = 0;
            while (Time.realtimeSinceStartup - start < seconds)
            {
                yield return null; n++; if (fps > 0) System.Threading.Thread.Sleep(1000 / fps); float now = Time.realtimeSinceStartup - start; var h = s_Voices.Where(x => x.Value.Seen >= Time.frameCount - 2).Select(x => x.Key).FirstOrDefault(); int at = -1; if (h != IntPtr.Zero) SoundNative.Place(h, ref at);
                if (was >= 0 && at >= 0 && at < was - 20) { back++; repeated += was - at; } was = at;
                if (at >= 0 || now >= next) { var p = Resources.FindObjectsOfTypeAll<VideoPlayer>().Where(x => x.isPlaying && x.renderMode == VideoRenderMode.RenderTexture && !x.playOnAwake).OrderByDescending(x => x.clockTime).FirstOrDefault(); if (p == null) { if (now >= next) { next = now + 1; log($"sync: real {now:0.00} s, no video, sound {at / 1000f:0.00}, {s_Voices.Count} sounds asked for"); } } else { if (at >= 0) worst = Mathf.Max(worst, Mathf.Abs((float)p.clockTime * 1000 - at)); if (now >= next) { next = now + .5f; log($"sync: real {now:0.00} s, clock {p.clockTime:0.00}, picture {p.time:0.00}, sound {at / 1000f:0.00}, {(p.clip == null ? p.name : p.clip.name)}"); } } }
            }
            log($"sync: done, {n / seconds:0} fps; the sound jumped back {back} times, {repeated} ms heard twice; waited {Waits - waits} times; clock and sound at most {worst:0} ms apart");
        }
    }

    public static partial class SoundNative
    {
        [DllImport(Studio, EntryPoint = "FMOD_Studio_EventInstance_GetTimelinePosition")] internal static extern int Place(IntPtr a, ref int b);
        [DllImport(Studio, EntryPoint = "FMOD_Studio_EventInstance_SetTimelinePosition")] internal static extern int Move(IntPtr a, int b);
        [DllImport(Studio, EntryPoint = "FMOD_Studio_EventInstance_SetPaused")] internal static extern int Pause(IntPtr a, bool b);
        public static int FMOD_Studio_EventInstance_GetTimelinePosition(IntPtr a, ref int b) { Cutscene.Asked(a); return Place(a, ref b); }
        public static int FMOD_Studio_EventInstance_SetTimelinePosition(IntPtr a, int b) => Cutscene.Moves(a, b) ? 0 : Move(a, b);
        public static int FMOD_Studio_EventInstance_SetPaused(IntPtr a, bool b) => Cutscene.Pauses(a, b) ? 0 : Pause(a, b);
    }
}
