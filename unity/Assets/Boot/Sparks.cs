using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace EnaPort
{
    // Fireworks nobody can see make no sparks. After its opening scene the Hub runs the same show on both floors, 100 m apart, 12,000 swirling sparks each, and works both out in every frame: Unity can't pause clouds that are thrown out by other clouds.
    // What a rocket throws rests (stars, glitter, tails), and only far away and with the whole show out of sight; the rockets fly on, because the game plays a bang when one bursts.
    // Resting = no room for a single grain. Switching the emission off does nothing: what another cloud throws comes anyway (counted, 2026-12-30).
    // The show on the player's own floor keeps a quarter of its room while it is behind the player: 12,000 sparks took a weak phone's helper threads 4 to 7 ms a frame. Never nothing, so that the sky isn't empty after turning round. The swirl's quality makes no difference to the time (0.1 ms per 1,000 on a PC in all three). GPL-3.0-or-later.
    public static class Sparks
    {
        public static bool On = true; const float Far = 80, Watch = 5, Every = 4; const int Many = 1000; static readonly Plane[] s_View = new Plane[6];
        class Show { public ParticleSystem Top; public Renderer[] R; public ParticleSystem[] Ends; public int[] Room; public ParticleSystemRenderer[] EndR; public Bounds[] EndB; public bool[] Less; public float[] Gone; public Bounds B; public bool Off, Any; public float Since; }
        static readonly List<Show> s_All = new List<Show>(); static readonly HashSet<ParticleSystem> s_Asked = new HashSet<ParticleSystem>(); static float s_Next, s_Look; static int s_Known, s_Turn; static bool s_Ready, s_Hub;      // the Hub's other floor is behind ground and ceilings wherever one looks (nine views, no point of the picture changed), but Unity calls it seen as soon as it lies ahead: 22,000 sparks instead of 11,000
        static Action<string> s_Log;
        static readonly HashSet<string> s_Fine = new HashSet<string> { "PlaySoundOnParticleDeath", "StudioEventEmitter" };

        public static void Start(Action<string> log) { if (s_Ready) return; s_Ready = true; s_Log = log; UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => { if (m == UnityEngine.SceneManagement.LoadSceneMode.Single) { s_All.Clear(); s_Asked.Clear(); s_Known = 0; s_Hub = s.name == "Hub"; } s_Look = Time.realtimeSinceStartup + 5; }; }
        static void Gather()
        {
            var now = UnityEngine.Object.FindObjectsOfType<ParticleSystem>(); if (now.Length == s_Known) return; s_Known = now.Length; int n = 0;
            foreach (var p in now)
            {
                var up = p.transform.parent; if (up != null && up.GetComponentInParent<ParticleSystem>() != null || !s_Asked.Add(p)) continue; var all = p.GetComponentsInChildren<ParticleSystem>(true); if (all.Length < 2 || p.GetComponentsInChildren<MonoBehaviour>(true).Any(m => m == null || !s_Fine.Contains(m.GetType().Name))) continue;
                var by = new Dictionary<ParticleSystem, ParticleSystem>(); foreach (var x in all) { var s = x.subEmitters; if (s.enabled) for (int i = 0; i < s.subEmittersCount; i++) if (s.GetSubEmitterSystem(i) is var y && y != null) by[y] = x; }
                var ends = all.Where(x => by.TryGetValue(x, out var from) && by.ContainsKey(from) && x.GetComponent<MonoBehaviour>() == null).ToArray(); if (ends.Sum(x => x.main.maxParticles) < Many) continue;      // thrown by something that was thrown itself: not the rockets
                s_All.Add(new Show { Top = p, R = p.GetComponentsInChildren<ParticleSystemRenderer>(true), Ends = ends, Room = ends.Select(x => x.main.maxParticles).ToArray(), EndR = ends.Select(x => x.GetComponent<ParticleSystemRenderer>()).ToArray(), EndB = new Bounds[ends.Length], Less = new bool[ends.Length], Gone = new float[ends.Length], Since = Time.realtimeSinceStartup }); n++;
            }
            if (n > 0) s_Log?.Invoke($"sparks: {n} shows, {s_All.Sum(s => s.Ends.Length)} parts may rest far away");
        }
        static void Turn(Show s, bool off) { s.Off = off; for (int i = 0; i < s.Ends.Length; i++) if (s.Ends[i] != null) { var m = s.Ends[i].main; m.maxParticles = off ? 0 : s.Room[i]; s.Less[i] = false; } }
        // one part of a show near the player: out of view for a moment = less room; back at once when the largest box it ever had comes into view
        static void Near(Show s, bool may, float now)
        {
            for (int i = 0; i < s.Ends.Length; i++)
            {
                var e = s.Ends[i]; var r = s.EndR[i]; if (e == null || r == null || s.Room[i] < Many) continue; var b = r.bounds; if (!s.Less[i] && b.size.sqrMagnitude > .01f) { if (s.EndB[i].size == Vector3.zero) s.EndB[i] = b; else s.EndB[i].Encapsulate(b); }
                bool seen = !may || s.EndB[i].size == Vector3.zero || r.isVisible || GeometryUtility.TestPlanesAABB(s_View, s.EndB[i]); if (seen) s.Gone[i] = now; bool less = now - s.Gone[i] > 1; if (less == s.Less[i]) continue; s.Less[i] = less; var m = e.main; m.maxParticles = less ? s.Room[i] / 4 : s.Room[i];
            }
        }
        public static void Tick()
        {
            if (!s_Ready) return; float now = Time.realtimeSinceStartup; if (now > s_Look) { s_Look = now + Every; Gather(); } if (s_All.Count == 0) return; s_Turn = (s_Turn + 1) % s_All.Count; var c = Camera.main; if (c != null) GeometryUtility.CalculateFrustumPlanes(c, s_View);
            for (int i = 0; i < s_All.Count; i++)
            {
                var s = s_All[i]; if (!s.Off && i != s_Turn && !s.Less.Any(x => x)) continue; if (s.Top == null) { s_All.RemoveAt(i); return; }      // a resting one is asked in each frame, so that it wakes at once
                bool may = On && c != null && s.Top.isPlaying && (s.Top.transform.position - c.transform.position).sqrMagnitude > Far * Far; if (!s.Off) foreach (var r in s.R) if (r != null && r.bounds.size.sqrMagnitude > .01f) { if (s.Any) s.B.Encapsulate(r.bounds); else { s.B = r.bounds; s.Any = true; } }      // the largest it ever was
                bool floor = may && s_Hub && Mathf.Abs(s.Top.transform.position.y - c.transform.position.y) > 60; if (may && !floor) may = s.Any && !GeometryUtility.TestPlanesAABB(s_View, s.B); if (may && !floor) foreach (var r in s.R) if (r != null && r.isVisible) { may = false; break; }
                if (!may) { s.Since = now; if (s.Off) Turn(s, false); } else if (!s.Off && now - s.Since > Watch) Turn(s, true); if (!s.Off) Near(s, On && c != null, now);
            }
        }
        public static string Report() => $"sparks: {s_All.Count(s => s.Off)} of {s_All.Count} shows rest, {s_All.Sum(s => s.Less.Count(x => x))} parts smaller, {s_All.Where(s => s.Top != null).Sum(s => s.Ends.Sum(e => e.particleCount))} grains";
        // tests: "sparks <s> far|farback": leaves the shows of the other floor out of the picture, or puts them back
        public static string Picture(bool off)
        {
            var c = Camera.main.transform.position; string o = ""; foreach (var s in s_All) { if (s.Top == null) continue; var d = s.Top.transform.position - c; bool far = d.sqrMagnitude > Far * Far; o += $"; {s.Top.name.Split(' ').Last()} {s.Top.transform.position}, {d.magnitude:0} m, {s.Ends.Sum(e => e.particleCount)} grains"; if (far) foreach (var r in s.R) if (r != null) r.forceRenderingOff = off; } return "sparks picture " + (off ? "without" : "with") + " the far ones" + o;
        }
        // tests: grains of each show, and what one step of its ends costs on one thread
        public static string Each() => Report() + ": " + string.Join("; ", s_All.Where(s => s.Top != null).Select(s => $"{s.Top.transform.parent.name.Substring(0, 2)} {s.Top.name.Split(' ').Last()}{(s.Off ? " OFF" : "")} " + string.Join(" ", s.Ends.Select(e => { int n = e.particleCount; var w = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 5; i++) e.Simulate(.0005f, false, false, false); double ms = w.Elapsed.TotalMilliseconds / 5; e.Play(false); return $"{e.name.Split(' ').Last()} {n} ({ms:0.000} ms)"; }))));
    }
}
