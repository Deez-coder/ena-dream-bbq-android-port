using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.LowLevel;

namespace EnaPort
{
    // Characters nobody sees stand still. The game sets nearly all of its animators to "always animate": 195 of D1Grey's 200 move out of sight, 132 of them in the ending's far-away copy of the Hub.
    // Resting is only for what nothing else can notice: no script and no timeline of its own, no solid parts, no events in its clips, no movement through the world, and in a clip that goes round and round or has come to its end.
    // Who is seen again goes on in the same frame Unity says so, from the pose it stopped in. Once a second everyone moves for two pictures, so that a change asked for by a script far away still comes. GPL-3.0-or-later.
    public static class Rest
    {
        public static bool On = true, Watching; const float Pause = 1, Watch = 3;
        class One { public Animator A; public Renderer[] R; public bool Off, Never; public float Next, Since; public int Until; public Vector3 At, Stood; public bool Walks, Any; public float Size; }
        static readonly HashSet<string> s_Fine = new HashSet<string> { "NPCHeadFollow", "TalkingAnimator", "WanderWithinBounds" };      // these only tell the animator something or turn a bone after it; none asks where in a clip it is (the game's only two scripts that ask are SeaLegManager and ContinueAnimationAndDestroy)
        static readonly List<One> s_All = new List<One>(); static readonly Queue<float> s_Look = new Queue<float>(); static bool s_Ready, s_Was = true; static int s_Turn; static Action<string> s_Log; static string s_Why = ""; static int s_Woken, s_Asleep;
        const float Every = 4; static float s_Next; static int s_Known, s_New; static readonly HashSet<Animator> s_Asked = new HashSet<Animator>(); static readonly SortedDictionary<string, int> s_No = new SortedDictionary<string, int>(); static readonly Queue<Animator> s_Queue = new Queue<Animator>(); static HashSet<Animator> s_Led = new HashSet<Animator>();

        public static void Start(Action<string> log)
        {
            if (s_Ready) return; s_Ready = true; s_Log = log;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => { if (m == UnityEngine.SceneManagement.LoadSceneMode.Single) { s_All.Clear(); s_Asked.Clear(); s_No.Clear(); s_Queue.Clear(); s_Known = s_New = 0; } s_Look.Clear(); float t = Time.realtimeSinceStartup; foreach (var x in new[] { 1.1f, 6.3f, 20.7f }) s_Look.Enqueue(t + x); };
            var loop = PlayerLoop.GetCurrentPlayerLoop(); var top = loop.subSystemList;
            for (int i = 0; i < top.Length; i++) if (top[i].type == typeof(UnityEngine.PlayerLoop.PreLateUpdate)) top[i].subSystemList = new[] { new PlayerLoopSystem { type = typeof(Rest), updateDelegate = Turn } }.Concat(top[i].subSystemList).ToArray(); PlayerLoop.SetPlayerLoop(loop);
        }
        // Some come long after the level: the Hub's opening scene switches 155 dancing legs on after a minute, and they stay. So their number is looked at every few seconds, and only when it has changed, the new ones are asked, a few in each frame.
        static void Gather(bool always)
        {
            var now = UnityEngine.Object.FindObjectsOfType<Animator>(); int on = 0; foreach (var a in now) if (a.enabled) on++; foreach (var o in s_All) if (o.Off) on++; if (!always && on == s_Known) return; s_Known = on; var led = new HashSet<Animator>();
            foreach (var a in now) if (a.enabled && s_Asked.Add(a)) s_Queue.Enqueue(a); if (s_Queue.Count == 0) return;
            foreach (var d in Resources.FindObjectsOfTypeAll<UnityEngine.Playables.PlayableDirector>())
            {
                if (d.playableAsset == null) continue;
                foreach (var o in d.playableAsset.outputs) { if (o.sourceObject == null) continue; var b = d.GetGenericBinding(o.sourceObject); var a = b as Animator; if (a == null && b is GameObject g) a = g.GetComponent<Animator>(); if (a != null) led.Add(a); }
            }
            s_Led = led; foreach (var o in s_All) if (!o.Never && o.A != null && led.Contains(o.A)) { if (o.Off) o.A.enabled = true; o.Off = false; o.Never = true; }
        }
        static void Ask(int most)
        {
            while (most-- > 0 && s_Queue.Count > 0)
            {
                var a = s_Queue.Dequeue(); if (a == null) continue; if (!a.enabled) { s_Asked.Remove(a); continue; } var r = a.GetComponentsInChildren<Renderer>(true); string why = Why(a, r, s_Led);
                if (why != null) { s_No.TryGetValue(why, out int k); s_No[why] = k + 1; continue; }
                s_All.Add(new One { A = a, R = r, Since = Time.time, At = r[0].bounds.center - a.transform.position, Stood = a.transform.localPosition, Walks = a.GetComponents<MonoBehaviour>().Any(m => m != null && m.GetType().Name == "WanderWithinBounds"), Size = r[0].bounds.extents.magnitude, Any = a.runtimeAnimatorController.name == "AC_AboveWater_SeaLegs" }); s_New++;
            }
            if (s_Queue.Count > 0 || s_New == 0) return; s_Why = string.Join(", ", s_No.Select(k => $"{k.Value} {k.Key}")); s_Log?.Invoke($"resting: {s_New} characters may rest while nobody sees them; not: {s_Why}"); s_New = 0;
        }
        static string Why(Animator a, Renderer[] r, HashSet<Animator> led)
        {
            if (r.Length == 0) return "nothing drawn"; var c = a.runtimeAnimatorController; if (c == null || led.Contains(a)) return "timeline"; if (a.applyRootMotion || a.updateMode != AnimatorUpdateMode.Normal) return "moves by itself";
            foreach (var m in a.GetComponents<MonoBehaviour>()) if (m == null || !s_Fine.Contains(m.GetType().Name)) return "script " + m?.GetType().Name; if (a.GetComponentsInChildren<Collider>(true).Any(x => !x.isTrigger)) return "solid";
            for (var t = a.transform.parent; t != null; t = t.parent) foreach (var m in t.GetComponents<MonoBehaviour>()) if (m != null && (m.GetType().Name is "SeaLegManager" or "ContinueAnimationAndDestroy")) return "asked about";
            if (a.GetComponentsInChildren<Camera>(true).Length > 0 || a.GetComponentsInChildren<Animator>(true).Length > 1) return "carries others"; foreach (var x in c.animationClips) if (x.events.Length > 0) return "events"; return null;
        }
        // tests: how many frames in a row something seen stands still
        static int s_Row; static void Watched() { bool any = false; foreach (var o in s_All) any |= o.Off && Seen(o); s_Row = any ? s_Row + 1 : 0; s_Asleep = Mathf.Max(s_Asleep, s_Row); }
        static bool Seen(One o) { foreach (var r in o.R) if (r != null && r.isVisible) return true; return false; }
        static bool Round(Animator a) { for (int i = 0; i < a.layerCount; i++) if (a.IsInTransition(i) || a.GetCurrentAnimatorStateInfo(i) is var c && !c.loop && c.normalizedTime < 1) return false; return true; }

        // right before the animations are worked out
        static void Turn()
        {
            float now = Time.realtimeSinceStartup; if (s_Look.Count > 0 && now > s_Look.Peek()) { s_Look.Dequeue(); s_Next = now + Every; Gather(true); } else if (s_Look.Count < 3 && now > s_Next) { s_Next = now + Every; Gather(false); } if (s_Queue.Count > 0) Ask(6);
            if (On != s_Was) { s_Was = On; if (!On) foreach (var o in s_All) if (o.Off && o.A != null) { o.A.enabled = true; o.Off = false; } } if (!On) return; int f = Time.frameCount; s_Turn = (s_Turn + 1) & 3;
            if (Watching) Watched();
            for (int i = 0; i < s_All.Count; i++)
            {
                var o = s_All[i]; if (o.Never) continue;
                if (o.Off) { if (now < o.Next && !Seen(o)) continue; if (o.A == null) { o.Never = true; continue; } if (o.A.enabled) { o.Never = true; continue; } if (now < o.Next) s_Woken++; o.A.enabled = true; o.Off = false; o.Until = f + 2; continue; }      // on again though we had switched it off: a script does that itself
                if ((i & 3) != s_Turn || f < o.Until) continue; if (o.A == null) { o.Never = true; continue; } if (!o.A.isActiveAndEnabled) continue;
                if (o.R[0] != null && ((o.R[0].bounds.center - o.A.transform.position - o.At).magnitude > Mathf.Max(1, o.Size) || !o.Walks && (o.A.transform.localPosition - o.Stood).magnitude > .5f)) { o.Never = true; continue; }      // it goes somewhere
                if (Time.time - o.Since < Watch || Seen(o) || !o.Any && !Round(o.A)) continue;      // the sea's legs may stop in the middle of a kick: nobody waits for its end
                o.A.enabled = false; o.Off = true; o.Next = now + Pause + i % 16 * .02f;
            }
        }
        public static string Report() => $"resting: {s_All.Count(o => o.Off)} of {s_All.Count} rest, {s_All.Count(o => o.Never)} left alone, {s_Woken} woken by being seen, longest seen asleep {s_Asleep} frames, {s_All.Count(o => !o.Off && !o.Never && o.A != null && o.A.isActiveAndEnabled && Seen(o))} seen, {s_All.Count(o => !o.Off && !o.Never && o.A != null && o.A.isActiveAndEnabled && !Round(o.A))} not in a round clip; not: {s_Why}";

        // test line "rest <s> check": does switching off and on keep the place in the clip?
        public static string Check()
        {
            int n = 0, bad = 0; foreach (var o in s_All) { if (o.A == null || !o.A.isActiveAndEnabled) continue; var a = o.A.GetCurrentAnimatorStateInfo(0); o.A.enabled = false; o.A.enabled = true; var b = o.A.GetCurrentAnimatorStateInfo(0); n++; if (a.fullPathHash != b.fullPathHash || a.normalizedTime != b.normalizedTime) bad++; }
            return $"{(bad > 0 ? "FAIL " : "")}resting: {n} switched off and on, {bad} lost their place";
        }
    }
}
