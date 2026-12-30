using System;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace EnaPort
{
    // The nearest point on a path, called by the game's path library through tools/stage (step 8). The same sums in the same order as the original, but compiled:
    // it walks over every point of the path, which is slow in the interpreter (1.7 ms a frame in the Hub on a Snapdragon 8 Gen 3). GPL-3.0-or-later.
    public static class Paths
    {
        public static float Closest(Vector3 p, Vector3[] points, bool closed, out int from, out int to)
        {
            float best = float.MaxValue; Vector3 at = Vector3.zero; from = to = 0;
            for (int i = 0; i < points.Length; i++)
            {
                int j = i + 1; if (j >= points.Length) { if (!closed) break; j %= points.Length; }
                Vector3 a = points[i], line = points[j] - a, near = a; float long2 = line.sqrMagnitude; if (long2 != 0f) near = a + line * Mathf.Clamp01(Vector3.Dot(p - a, line) / long2);
                float away = (p - near).sqrMagnitude; if (away < best) { best = away; at = near; from = i; to = j; }
            }
            return (at - points[from]).magnitude / (points[from] - points[to]).magnitude;
        }

        // Where something that follows a path is after so many metres, and how it is turned: VertexPath.GetPointAtDistance, GetRotationAtDistance and the follower's own sums in one compiled call (tools/stage step 8).
        // Core moves 212 platforms this way in every physics step, and a slow phone takes two or three steps per picture. Same sums in the same order as the original.
        public static void Place(Vector3[] points, Vector3[] tangents, Vector3[] normals, float[] times, float length, Transform on, int space, float metres, int end, Vector3 turned, out Vector3 at, out Quaternion facing)
        {
            float t = metres / length; if (end == 0) { if (t < 0f) t += (float)Mathf.CeilToInt(Mathf.Abs(t)); t %= 1f; } else if (end == 1) t = Mathf.PingPong(t, 1f); else if (end == 2) t = Mathf.Clamp01(t);
            int a = 0, b = points.Length - 1, i = Mathf.RoundToInt(t * (float)(points.Length - 1)); do { if (t <= times[i]) b = i; else a = i; i = (b + a) / 2; } while (b - a > 1); float part = Mathf.InverseLerp(times[a], times[b], t);
            float scale = Vector3.Dot(on.lossyScale, Vector3.one) / 3f; Vector3 pos = on.position; Quaternion rot = on.rotation;
            if (space == 1) { var e = rot.eulerAngles; if (e.x != 0f || e.y != 0f) rot = Quaternion.AngleAxis(e.z, Vector3.forward); pos = new Vector3(pos.x, pos.y, 0f); } else if (space == 2) { var e = rot.eulerAngles; if (e.x != 0f || e.z != 0f) rot = Quaternion.AngleAxis(e.y, Vector3.up); pos = new Vector3(pos.x, 0f, pos.z); }
            at = Vector3.Lerp(rot * points[a] * scale + pos, rot * points[b] * scale + pos, part);
            facing = Quaternion.Euler(Quaternion.LookRotation(rot * Vector3.Lerp(tangents[a], tangents[b], part), rot * Vector3.Lerp(normals[a], normals[b], part)).eulerAngles + turned);
        }

        // A head that turns to the player: NPCHeadFollow.LateUpdate's sums (tools/stage step 9). Out of reach the head eases back to where the animation holds it, so the look at the player isn't worked out then.
        public static void Head(Transform target, Transform head, Vector3 targetOffset, Vector3 offset, float most, float speed, bool needsReach, bool inReach, ref Quaternion current)
        {
            Vector3 to = target.position; Quaternion held = head.localRotation, b = held;
            if (!needsReach || inReach) b = Quaternion.LookRotation(Vector3.RotateTowards(Vector3.forward, head.InverseTransformDirection(to - head.position + targetOffset), (float)Math.PI / 180f * most, 0f), Vector3.up) * Quaternion.Euler(offset);
            current = Quaternion.Slerp(current, b, 1f - Mathf.Exp(-speed * Time.deltaTime)); head.localRotation = current;
        }

        // test line "heads <s>": every head of the level, turned by the game's own method (kept by stage) and by ours from the same start, near and far
        public static string Heads()
        {
            const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic; var type = Type.GetType("JoelG.ENA4.Rendering.NPCHeadFollow, JoelG.ENA4"); if (type == null) return "FAIL heads: no such script"; var old = type.GetMethod("LateUpdate_Original", Any); var now = type.GetMethod("LateUpdate", Any); if (old == null) return "FAIL heads: the original is gone";
            var bone = type.GetField("headBone", Any); var cur = type.GetField("currentLookRotation", Any); var reach = type.GetField("inRange", Any); int n = 0, asked = 0, wrong = 0; double a = 0, b = 0; var clock = new System.Diagnostics.Stopwatch();
            foreach (var h in UnityEngine.Object.FindObjectsOfType(type))
            {
                var head = (Transform)bone.GetValue(h); if (head == null || type.GetField("target", Any).GetValue(h) as Transform == null) continue; n++; var keep = head.localRotation; var keepC = cur.GetValue(h); var keepR = reach.GetValue(h);
                for (int k = 0; k < 40; k++)
                {
                    reach.SetValue(h, k % 2 == 0); var start = Quaternion.Euler(k * 7, k * 31, k * 3); asked++;
                    head.localRotation = keep; cur.SetValue(h, start); clock.Restart(); old.Invoke(h, null); a += clock.Elapsed.TotalMilliseconds; var x = head.localRotation; var xc = (Quaternion)cur.GetValue(h);
                    head.localRotation = keep; cur.SetValue(h, start); clock.Restart(); now.Invoke(h, null); b += clock.Elapsed.TotalMilliseconds; var y = head.localRotation; var yc = (Quaternion)cur.GetValue(h);
                    if (!x.Equals(y) || !xc.Equals(yc)) wrong++;
                }
                head.localRotation = keep; cur.SetValue(h, keepC); reach.SetValue(h, keepR);
            }
            return $"{(wrong > 0 ? "FAIL " : "")}heads: {n}, {asked} turns, {wrong} different; {a / Math.Max(1, asked) * 1000:0.0} -> {b / Math.Max(1, asked) * 1000:0.0} us each";
        }

        // test line "paths <s>": the game's own search, kept by stage, against this one, on random places around every path of the level
        static double slow2, fast2;
        public static string Check()
        {
            const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic; var maker = Type.GetType("PathCreation.PathCreator, PathCreator"); if (maker == null) return "FAIL paths: no path library";
            var rnd = new System.Random(5); int paths = 0, asked = 0, wrong = 0, most = 0; double slow = 0, fast = 0; var clock = new System.Diagnostics.Stopwatch();
            foreach (var m in UnityEngine.Object.FindObjectsOfType(maker, true))
            {
                var path = maker.GetProperty("path").GetValue(m); var t = path.GetType(); var pts = (Vector3[])t.GetField("localPoints").GetValue(path); if (pts.Length < 2) continue; paths++; most = Mathf.Max(most, pts.Length);
                var old = t.GetMethod("CalculateClosestPointOnPathData_Original", Any); var now = t.GetMethod("CalculateClosestPointOnPathData", Any); if (old == null) return "FAIL paths: the original is gone";
                for (int k = 0; k < 300; k++)
                {
                    float r = k % 3 == 0 ? 0 : k % 3 == 1 ? 2 : 60; var c = pts[rnd.Next(pts.Length)]; var p = new object[] { c + new Vector3((float)rnd.NextDouble() - .5f, (float)rnd.NextDouble() - .5f, (float)rnd.NextDouble() - .5f) * r }; asked++;
                    clock.Restart(); var x = old.Invoke(path, p); slow += clock.Elapsed.TotalMilliseconds; clock.Restart(); var y = now.Invoke(path, p); fast += clock.Elapsed.TotalMilliseconds;
                    if (x.GetType().GetFields(Any).Any(f => !f.GetValue(x).Equals(f.GetValue(y)))) { wrong++; if (wrong < 4) Debug.Log($"ENA paths: {string.Join(" ", x.GetType().GetFields(Any).Select(f => $"{f.Name} {f.GetValue(x):R} / {f.GetValue(y):R}"))}"); }
                }
            }
            int placed = 0, off = 0; float offBy = 0; slow2 = fast2 = 0; var ends = Type.GetType("PathCreation.EndOfPathInstruction, PathCreator");
            foreach (var m in UnityEngine.Object.FindObjectsOfType(maker, true))
            {
                var path = maker.GetProperty("path").GetValue(m); var t = path.GetType(); if (((Vector3[])t.GetField("localPoints").GetValue(path)).Length < 2) continue; float length = (float)t.GetField("length").GetValue(path); var point = t.GetMethod("GetPointAtDistance"); var turn = t.GetMethod("GetRotationAtDistance"); var place = t.GetMethod("Place"); if (place == null) return "FAIL paths: Place is missing";
                for (int k = 0; k < 300; k++)
                {
                    var end = Enum.ToObject(ends, k % 3); float d = ((float)rnd.NextDouble() * 4 - 1) * length; if (k < 6) d = k < 3 ? 0 : length; var turned = new Vector3(-90, 90, k % 5); placed++;
                    clock.Restart(); var at = (Vector3)point.Invoke(path, new[] { d, end }); var facing = Quaternion.Euler(((Quaternion)turn.Invoke(path, new[] { d, end })).eulerAngles + turned); slow2 += clock.Elapsed.TotalMilliseconds;
                    var p = new object[] { d, end, turned, null, null }; clock.Restart(); place.Invoke(path, p); fast2 += clock.Elapsed.TotalMilliseconds; var q = (Quaternion)p[4]; if (!at.Equals((Vector3)p[3]) || !facing.Equals(q)) { off++; offBy = Mathf.Max(offBy, Vector3.Distance(at, (Vector3)p[3])); }
                }
            }
            return $"places: {placed} asked, {off} different answers, at most {offBy} m, {slow2 / Mathf.Max(1, placed):0.0000} ms before, {fast2 / Mathf.Max(1, placed):0.0000} now; paths: {paths} paths, up to {most} points, {asked} places, {wrong} different answers; one search {slow / Mathf.Max(1, asked):0.0000} ms before, {fast / Mathf.Max(1, asked):0.0000} now";
        }
    }
}
