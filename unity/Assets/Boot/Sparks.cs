using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace EnaPort
{
    // Fireworks nobody can see make no sparks. After its opening scene the Hub runs the same show on both floors, 100 m apart, 12,000 swirling sparks each, and works both out in every frame: Unity can't pause clouds that are thrown out by other clouds.
    // What a rocket throws rests (stars, glitter, tails), and only far away and with the whole show out of sight; the rockets fly on, because the game plays a bang when one bursts.
    // Resting = no room for a single grain. Switching the emission off does nothing: what another cloud throws comes anyway (counted, 2026-12-30). GPL-3.0-or-later.
    public static class Sparks
    {
        public static bool On = true; const float Far = 80, Watch = 5, Every = 4; const int Many = 1000; static readonly Plane[] s_View = new Plane[6];
        class Show { public ParticleSystem Top; public Renderer[] R; public ParticleSystem[] Ends; public int[] Room; public Bounds B; public bool Off, Any; public float Since; }
        static readonly List<Show> s_All = new List<Show>(); static readonly HashSet<ParticleSystem> s_Asked = new HashSet<ParticleSystem>(); static float s_Next, s_Look; static int s_Known, s_Turn; static bool s_Ready; static Action<string> s_Log;
        static readonly HashSet<string> s_Fine = new HashSet<string> { "PlaySoundOnParticleDeath", "StudioEventEmitter" };

        public static void Start(Action<string> log) { if (s_Ready) return; s_Ready = true; s_Log = log; UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => { if (m == UnityEngine.SceneManagement.LoadSceneMode.Single) { s_All.Clear(); s_Asked.Clear(); s_Known = 0; } s_Look = Time.realtimeSinceStartup + 5; }; }
        static void Gather()
        {
            var now = UnityEngine.Object.FindObjectsOfType<ParticleSystem>(); if (now.Length == s_Known) return; s_Known = now.Length; int n = 0;
            foreach (var p in now)
            {
                var up = p.transform.parent; if (up != null && up.GetComponentInParent<ParticleSystem>() != null || !s_Asked.Add(p)) continue; var all = p.GetComponentsInChildren<ParticleSystem>(true); if (all.Length < 2 || p.GetComponentsInChildren<MonoBehaviour>(true).Any(m => m == null || !s_Fine.Contains(m.GetType().Name))) continue;
                var by = new Dictionary<ParticleSystem, ParticleSystem>(); foreach (var x in all) { var s = x.subEmitters; if (s.enabled) for (int i = 0; i < s.subEmittersCount; i++) if (s.GetSubEmitterSystem(i) is var y && y != null) by[y] = x; }
                var ends = all.Where(x => by.TryGetValue(x, out var from) && by.ContainsKey(from) && x.GetComponent<MonoBehaviour>() == null).ToArray(); if (ends.Sum(x => x.main.maxParticles) < Many) continue;      // thrown by something that was thrown itself: not the rockets
                s_All.Add(new Show { Top = p, R = p.GetComponentsInChildren<ParticleSystemRenderer>(true), Ends = ends, Room = ends.Select(x => x.main.maxParticles).ToArray(), Since = Time.realtimeSinceStartup }); n++;
            }
            if (n > 0) s_Log?.Invoke($"sparks: {n} shows, {s_All.Sum(s => s.Ends.Length)} parts may rest far away");
        }
        static void Turn(Show s, bool off) { s.Off = off; for (int i = 0; i < s.Ends.Length; i++) if (s.Ends[i] != null) { var m = s.Ends[i].main; m.maxParticles = off ? 0 : s.Room[i]; } }
        public static void Tick()
        {
            if (!s_Ready) return; float now = Time.realtimeSinceStartup; if (now > s_Look) { s_Look = now + Every; Gather(); } if (s_All.Count == 0) return; s_Turn = (s_Turn + 1) % s_All.Count; var c = Camera.main; if (c != null) GeometryUtility.CalculateFrustumPlanes(c, s_View);
            for (int i = 0; i < s_All.Count; i++)
            {
                var s = s_All[i]; if (!s.Off && i != s_Turn) continue; if (s.Top == null) { s_All.RemoveAt(i); return; }      // a resting one is asked in each frame, so that it wakes at once
                bool may = On && c != null && s.Top.isPlaying && (s.Top.transform.position - c.transform.position).sqrMagnitude > Far * Far; if (!s.Off) foreach (var r in s.R) if (r != null && r.bounds.size.sqrMagnitude > .01f) { if (s.Any) s.B.Encapsulate(r.bounds); else { s.B = r.bounds; s.Any = true; } }      // the largest it ever was
                if (may) may = s.Any && !GeometryUtility.TestPlanesAABB(s_View, s.B); if (may) foreach (var r in s.R) if (r != null && r.isVisible) { may = false; break; }
                if (!may) { s.Since = now; if (s.Off) Turn(s, false); } else if (!s.Off && now - s.Since > Watch) Turn(s, true);
            }
        }
        public static string Report() => $"sparks: {s_All.Count(s => s.Off)} of {s_All.Count} shows rest";
        // tests: grains of each show, and what one step of its ends costs on one thread
        public static string Each() => Report() + ": " + string.Join("; ", s_All.Where(s => s.Top != null).Select(s => $"{s.Top.transform.parent.name.Substring(0, 2)} {s.Top.name.Split(' ').Last()}{(s.Off ? " OFF" : "")} " + string.Join(" ", s.Ends.Select(e => { int n = e.particleCount; var w = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 5; i++) e.Simulate(.0005f, false, false, false); double ms = w.Elapsed.TotalMilliseconds / 5; e.Play(false); return $"{e.name.Split(' ').Last()} {n} ({ms:0.000} ms)"; }))));
    }
}
