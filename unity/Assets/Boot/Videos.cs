using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace EnaPort
{
    // The game's videos (VP8) are decoded by the phone's processor: one of 360x1200 at 24 pictures a second kept 5.6 of 8 cores busy on a Snapdragon 8 Gen 3, unseen in another building.
    // So endless, silent ones that only fill a picture on some object rest while no camera sees that object. Everything else (cutscenes, menus, characters with their own rules) is left alone. GPL-3.0-or-later.
    public static class Videos
    {
        sealed class Rest { public VideoPlayer Video; public List<Renderer> On; public float Seen; public bool Resting; }
        public static bool Off; public static Action<string> Log; static readonly List<Rest> s_Rest = new List<Rest>(); static int s_Look = -1; const float After = 1;

        public static void Start(Action<string> log) { if (Log != null) return; Log = log; UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => s_Look = Time.frameCount + 2; }

        static void Look()
        {
            foreach (var r in s_Rest) Wake(r); s_Rest.Clear();
            var all = Resources.FindObjectsOfTypeAll<VideoPlayer>().Where(v => v.gameObject.scene.IsValid() && v.playOnAwake && v.isLooping && v.renderMode == VideoRenderMode.RenderTexture && v.targetTexture != null && v.audioOutputMode == VideoAudioOutputMode.None && v.GetComponents<MonoBehaviour>().All(c => c == null || !c.GetType().Name.Contains("Video"))).ToList(); if (all.Count == 0) return;
            var things = Resources.FindObjectsOfTypeAll<Renderer>(); var flat = Resources.FindObjectsOfTypeAll<RawImage>();
            foreach (var v in all) { var t = v.targetTexture; if (flat.Any(f => f.texture == t)) continue; var on = things.Where(r => Shows(r, t)).ToList(); if (on.Count > 0) s_Rest.Add(new Rest { Video = v, On = on, Seen = Time.unscaledTime }); }
            Log?.Invoke($"videos that rest while unseen: {string.Join(", ", s_Rest.Select(r => $"{r.Video.name} ({(r.Video.clip == null ? "no clip" : r.Video.clip.name)}) on {r.On.Count}"))}");
        }
        static void Wake(Rest r) { if (r.Resting && r.Video != null && r.Video.isPaused && r.Video.isActiveAndEnabled) r.Video.Play(); r.Resting = false; }

        // once a frame
        public static void Tick()
        {
            if (s_Look >= 0 && Time.frameCount >= s_Look) { s_Look = -1; Look(); }
            foreach (var r in s_Rest)
            {
                if (r.Video == null) continue; bool seen = Off; for (int i = 0; !seen && i < r.On.Count; i++) seen = r.On[i] != null && r.On[i].isVisible;
                if (seen) { r.Seen = Time.unscaledTime; if (r.Resting) { Wake(r); Tell(r, "goes on"); } }
                else if (r.Video.isPlaying && r.Video.frame > 0 && Time.unscaledTime - r.Seen > After) { r.Video.Pause(); if (!r.Resting) { r.Resting = true; Tell(r, "rests"); } }
            }
        }
        static int s_Told; static void Tell(Rest r, string what) { if (s_Told++ < 40) Log?.Invoke($"video {r.Video.name} {what} at picture {r.Video.frame}"); }

        // for the log: what is being decoded right now
        public static string Playing() { var l = UnityEngine.Object.FindObjectsOfType<VideoPlayer>().Where(v => v.isPlaying).Select(v => v.name).ToList(); return l.Count == 0 ? "" : $"videos playing: {string.Join(", ", l.Take(6))}{(l.Count > 6 ? $" and {l.Count - 6} more" : "")}; "; }

        // every video there is, for tests
        public static string List()
        {
            var rs = Resources.FindObjectsOfTypeAll<Renderer>().Where(r => r.gameObject.scene.IsValid()).ToList(); var us = Resources.FindObjectsOfTypeAll<RawImage>().Where(r => r.gameObject.scene.IsValid()).ToList(); var said = new List<string>();
            foreach (var v in Resources.FindObjectsOfTypeAll<VideoPlayer>().Where(v => v.gameObject.scene.IsValid()))
            {
                var t = v.targetTexture; var on = t == null ? new List<Renderer>() : rs.Where(r => Shows(r, t)).ToList();
                said.Add($"{v.name}: {(v.clip == null ? v.url : v.clip.name + " " + v.clip.width + "x" + v.clip.height + " " + v.clip.frameRate + " fps")}, {(v.isActiveAndEnabled ? "on" : "off")}{(v.isPlaying ? " PLAYING" : "")} frame {v.frame}, loop {v.isLooping}, at start {v.playOnAwake}, {v.renderMode}, sound {v.audioOutputMode} {v.audioTrackCount}, speed {v.playbackSpeed}, picture {(t == null ? "-" : t.name + " " + t.width + "x" + t.height)}, on {on.Count} things ({on.Count(r => r.isVisible)} seen: {string.Join(" ", on.Take(3).Select(r => r.name))}), {us.Count(u => u.texture == t && t != null)} in the interface");
            }
            return $"videos: {said.Count}\n  " + string.Join("\n  ", said);
        }
        // for tests; switches its object on if the level keeps it off for now
        static VideoPlayer Named(string clip)
        {
            var v = Resources.FindObjectsOfTypeAll<VideoPlayer>().Where(v => v.gameObject.scene.IsValid() && v.clip != null && v.clip.name == clip).OrderBy(v => v.isActiveAndEnabled ? 0 : 1).FirstOrDefault(); if (v == null) return null;
            if (!v.isActiveAndEnabled) { for (var t = v.transform; t != null; t = t.parent) t.gameObject.SetActive(true); v.enabled = true; Log($"{clip}: was off, switched on"); } return v;
        }
        // one picture of a video, as the game's own render texture holds it
        public static System.Collections.IEnumerator Shot(string clip, long frame, string file)
        {
            var v = Named(clip); if (v == null) { Log($"video-shot: no {clip}"); yield break; }
            bool off = Off, there = false; Off = true; VideoPlayer.EventHandler h = _ => there = true; v.seekCompleted += h; v.Pause(); v.frame = frame; float until = Time.realtimeSinceStartup + 4;
            while (!there && Time.realtimeSinceStartup < until) yield return null; v.seekCompleted -= h; for (int i = 0; i < 20; i++) yield return null;
            var t = v.targetTexture; var was = RenderTexture.active; RenderTexture.active = t; var p = new Texture2D(t.width, t.height, TextureFormat.RGBA32, false); p.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0); RenderTexture.active = was;
            System.IO.File.WriteAllBytes(file, p.EncodeToPNG()); UnityEngine.Object.Destroy(p); Log($"video-shot {clip}: asked for {frame}, shows {v.frame}, arrived {there}, {t.graphicsFormat}"); v.Play(); Off = off;
        }
        // the same for loose files: tells which colours the player gives a video, whatever its label says
        public static System.Collections.IEnumerator Files(string folder, long frame)
        {
            foreach (var f in System.IO.Directory.GetFiles(folder).Where(f => f.EndsWith(".mp4") || f.EndsWith(".webm")).OrderBy(f => f))
            {
                var o = new GameObject("video test"); var v = o.AddComponent<VideoPlayer>(); v.playOnAwake = false; v.audioOutputMode = VideoAudioOutputMode.None; v.renderMode = VideoRenderMode.RenderTexture; v.source = VideoSource.Url; v.url = f; string bad = null; v.errorReceived += (_, e) => bad = e;
                v.Prepare(); float until = Time.realtimeSinceStartup + 5; while (!v.isPrepared && bad == null && Time.realtimeSinceStartup < until) yield return null;
                if (v.isPrepared)
                {
                    var t = v.targetTexture = new RenderTexture((int)v.width, (int)v.height, 0, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm); bool there = false; v.seekCompleted += _ => there = true; v.Play(); for (int i = 0; i < 20; i++) yield return null; v.Pause(); v.frame = frame; until = Time.realtimeSinceStartup + 4;
                    while (!there && Time.realtimeSinceStartup < until) yield return null; for (int i = 0; i < 20; i++) yield return null;
                    RenderTexture.active = t; var p = new Texture2D(t.width, t.height, TextureFormat.RGBA32, false); p.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0); RenderTexture.active = null; System.IO.File.WriteAllBytes(f + ".png", p.EncodeToPNG()); UnityEngine.Object.Destroy(p); Log($"video-files {System.IO.Path.GetFileName(f)}: shows {v.frame}, arrived {there}"); t.Release();
                }
                else Log($"video-files {System.IO.Path.GetFileName(f)}: {bad ?? "not ready after 5 s"}");
                UnityEngine.Object.Destroy(o); yield return null;
            }
            Log("video-files: done");
        }
        // every video of the loaded level whose name has this part ("*" = all): how long it takes to get ready, how fast it runs, and one exact picture
        public static System.Collections.IEnumerator Clips(string part, long frame, string folder)
        {
            System.IO.Directory.CreateDirectory(folder); int done = 0; var list = Resources.FindObjectsOfTypeAll<VideoClip>().Where(c => part == "*" || c.name.Contains(part)).OrderBy(c => c.name).ToList(); Log($"video-clips: {list.Count}");
            foreach (var c in list)
            {
                var o = new GameObject("video test"); var v = o.AddComponent<VideoPlayer>(); v.playOnAwake = false; v.audioOutputMode = VideoAudioOutputMode.None; v.renderMode = VideoRenderMode.RenderTexture; v.isLooping = true; string bad = null; v.errorReceived += (_, e) => bad = e;
                var t = v.targetTexture = new RenderTexture((int)c.width, (int)c.height, 0, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm); v.clip = c; float start = Time.realtimeSinceStartup; v.Prepare(); while (!v.isPrepared && bad == null && Time.realtimeSinceStartup - start < 6) yield return null;
                float ready = Time.realtimeSinceStartup - start; string line = $"video-clip {c.name}: ";
                if (v.isPrepared)
                {
                    v.Play(); start = Time.realtimeSinceStartup; while (v.frame < 1 && Time.realtimeSinceStartup - start < 3) yield return null;
                    float from = Time.realtimeSinceStartup, worst = 0, last = from; int n = 0, shown = 0; long f = v.frame; while (Time.realtimeSinceStartup - from < 1.5f) { yield return null; n++; if (v.frame != f) { f = v.frame; shown++; worst = Mathf.Max(worst, Time.realtimeSinceStartup - last); last = Time.realtimeSinceStartup; } }
                    line += $"{t.width}x{t.height}, ready in {ready * 1000:0} ms, {shown / 1.5f:0.0} of {v.frameRate:0.0} pictures a second, longest stop {worst * 1000:0} ms, game {n / 1.5f:0} fps, ";
                    long want = Math.Min(frame, (long)v.frameCount / 2); start = Time.realtimeSinceStartup;      // plays on to that picture: Windows' player, asked to jump while paused, stops at some picture before it
                    while ((v.frame < want || v.frame > want + 4) && Time.realtimeSinceStartup - start < 12) yield return null; bool there = v.frame >= want && v.frame <= want + 4; v.Pause(); yield return new WaitForSecondsRealtime(.3f);
                    RenderTexture.active = t; var p = new Texture2D(t.width, t.height, TextureFormat.RGBA32, false); p.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0); RenderTexture.active = null; System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, c.name + ".png"), p.EncodeToPNG()); UnityEngine.Object.Destroy(p); line += $"picture {want}: shows {v.frame}, arrived {there}"; done++;
                }
                else line += "FAIL " + (bad ?? "not ready after 6 s");
                if (bad != null) line += " error " + bad; Log(line); v.Stop(); v.targetTexture = null; t.Release(); UnityEngine.Object.Destroy(t); UnityEngine.Object.Destroy(o); yield return null;
            }
            Log($"video-clips: done, {done} of {list.Count}");
        }
        // how evenly a video runs
        public static System.Collections.IEnumerator Watch(string clip, float seconds)
        {
            var v = Named(clip); if (v == null) { Log($"video-watch: no {clip}"); yield break; }
            bool off = Off; Off = true; if (!v.isPlaying) v.Play(); float start = Time.realtimeSinceStartup, last = start, worst = 0, turn = 0; long f = v.frame, at = 0; int steps = 0, turns = 0, skipped = 0;
            while (Time.realtimeSinceStartup - start < seconds)
            {
                yield return null; long n = v.frame; if (n == f) continue; float now = Time.realtimeSinceStartup, gap = now - last;
                if (n < f) { turns++; turn = Mathf.Max(turn, gap); } else { if (gap > worst) { worst = gap; at = n; } skipped += (int)(n - f - 1); }
                f = n; last = now; steps++;
            }
            Log($"video-watch {clip}: {steps / seconds:0.0} pictures a second (made for {v.frameRate:0.0}), {skipped} skipped, longest stop {worst * 1000:0} ms at picture {at}, started again {turns} times with at most {turn * 1000:0} ms"); Off = off;
        }
        static readonly List<Material> s_Mats = new List<Material>(); static readonly List<int> s_Ids = new List<int>();
        static bool Shows(Renderer r, Texture t)
        {
            r.GetSharedMaterials(s_Mats); foreach (var m in s_Mats) { if (m == null) continue; m.GetTexturePropertyNameIDs(s_Ids); foreach (var i in s_Ids) if (m.GetTexture(i) == t) return true; } return false;
        }
    }
}
