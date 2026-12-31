using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using UnityEngine;

namespace EnaPort
{
    // Test line "unseen <s>" (PC): in a frozen picture, takes away one drawn thing after another and looks whether a single pixel changes. Says how many of the drawn things nobody sees, and what the frame costs without them. GPL-3.0-or-later.
    public static class Unseen
    {
        static readonly string[] s_Names = { "Draw Calls Count", "SetPass Calls Count", "Triangles Count", "Vertices Count" };
        static IEnumerator Count(string what, Action<string> log)
        {
            var r = s_Names.Select(n => Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, n)).ToArray(); for (int i = 0; i < 20; i++) yield return null; Steps.Clear(); for (int i = 0; i < 240; i++) yield return null;
            var s = Steps.Report(); int a = s.IndexOf("FinishFrameRendering "); log($"unseen: {what}: {string.Join(", ", s_Names.Select((n, i) => n.Replace(" Count", "") + " " + r[i].LastValue))}; drawing step {(a < 0 ? "?" : s.Substring(a + 21, 4))} ms"); foreach (var x in r) x.Dispose();
        }
        public static IEnumerator Run(Action<string> log)
        {
            float clock = Time.timeScale; int limit = Application.targetFrameRate; Time.timeScale = 0; Touch.Hidden = true; yield return new WaitForSecondsRealtime(1); yield return Count("everything", log); Application.targetFrameRate = -1;
            var end = new WaitForEndOfFrame(); int w = Screen.width, h = Screen.height; var pic = new Texture2D(w, h, TextureFormat.RGBA32, false); byte[] first = null, now = new byte[w * h * 4];
            void Take() { pic.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); pic.GetRawTextureData<byte>().CopyTo(now); }
            int Differ() { int n = 0; for (int i = 0; i < now.Length; i++) { int d = now[i] - first[i]; if (d > 3 || d < -3) n++; } return n; }
            yield return end; Take(); first = (byte[])now.Clone(); int noise = 0; for (int i = 0; i < 5; i++) { yield return end; Take(); noise = Math.Max(noise, Differ()); }
            var all = UnityEngine.Object.FindObjectsOfType<Renderer>().Where(r => r.enabled && !r.forceRenderingOff && r.isVisible).Except(Hide.Now()).ToArray(); var none = new List<Renderer>(); var few = new List<(Renderer r, int n)>();
            foreach (var r in all) { r.forceRenderingOff = true; yield return end; Take(); int n = Differ(); r.forceRenderingOff = false; if (n <= noise) none.Add(r); else few.Add((r, n)); }
            log($"unseen: {all.Length} things drawn, {none.Count} without a pixel (noise {noise}); {few.Count(x => x.n < 60)} change under 20 pixels, {few.Count(x => x.n < 600)} under 200");
            foreach (var g in none.GroupBy(Hide.Why).OrderByDescending(g => g.Count())) log($"unseen because {g.Key}: {g.Count()}: {string.Join(", ", g.OrderByDescending(r => r.bounds.size.magnitude).Take(5).Select(r => r.name + " " + r.bounds.size.magnitude.ToString("0") + " m"))}");
            foreach (var g in none.GroupBy(r => r.transform.root == r.transform ? "-" : Top(r)).OrderByDescending(g => g.Count()).Take(25)) log($"unseen in {g.Key}: {g.Count()}, {string.Join(", ", g.OrderByDescending(r => r.bounds.size.magnitude).Take(4).Select(r => $"{r.name} {r.bounds.size.magnitude:0} m"))}");
            foreach (var g in few.GroupBy(x => Top(x.r)).OrderByDescending(g => g.Count()).Take(12)) log($"seen in {g.Key}: {g.Count()}");
            foreach (var g in all.GroupBy(r => r.GetType().Name + " " + (r.sharedMaterial == null ? "-" : r.sharedMaterial.shader.name)).OrderByDescending(g => g.Count()).Take(20)) log($"drawn: {g.Count()}x {g.Key}, unseen {g.Count(none.Contains)}, materials {g.SelectMany(r => r.sharedMaterials).Distinct().Count()}");
            foreach (var r in none) r.forceRenderingOff = true; yield return end; Take(); int gone = Differ(); Application.targetFrameRate = limit; yield return Count("without them", log); log($"unseen: picture without all of them: {gone / 3} pixels differ");
            foreach (var r in none) r.forceRenderingOff = false; Time.timeScale = clock; log("unseen: done");
        }
        // "wrong <s>": of the things Hide leaves out right now, which would show? Each is taken away alone, and all together
        public static IEnumerator Wrong(Action<string> log)
        {
            float clock = Time.timeScale; Time.timeScale = 0; Touch.Hidden = true; yield return new WaitForSecondsRealtime(.5f); var gone = Hide.Now(); string back = Screens.Back; Screens.Back = "all"; int limit = Application.targetFrameRate; Application.targetFrameRate = -1; yield return new WaitForSecondsRealtime(.3f);
            var end = new WaitForEndOfFrame(); int w = Screen.width, h = Screen.height; var pic = new Texture2D(w, h, TextureFormat.RGBA32, false); byte[] first = null, now = new byte[w * h * 4]; void Take() { pic.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); pic.GetRawTextureData<byte>().CopyTo(now); } int Differ() { int n = 0; for (int i = 0; i < now.Length; i++) { int d = now[i] - first[i]; if (d > 3 || d < -3) n++; } return n / 3; }
            yield return end; Take(); first = (byte[])now.Clone(); foreach (var r in gone) r.forceRenderingOff = true; yield return end; Take(); int all = Differ(); foreach (var r in gone) r.forceRenderingOff = false; int bad = 0; log($"wrong: {gone.Count} left out, together {all} pixels differ");
            if (all > 0) foreach (var r in gone) { r.forceRenderingOff = true; yield return end; Take(); int n = Differ(); r.forceRenderingOff = false; if (n > 0 && bad++ < 12) log($"wrong: {n} pixels: {Top(r)}/{r.name} [{r.sharedMaterial.name}] box {r.bounds.center} {r.bounds.size}, layer {r.gameObject.layer}"); }
            Screens.Back = back; Application.targetFrameRate = limit; Time.timeScale = clock; log("wrong: done");
        }
        // "people <s> <seconds>": who is on the outlines' layer, every 5 s: there, known to Outlines.cs, seen
        public static IEnumerator People(float sec, Action<string> log) { for (float t = 0; t < sec; t += 5) { log("people: " + Who()); yield return new WaitForSecondsRealtime(5); } }
        public static string Who()
        {
            var l = UnityEngine.Object.FindObjectsOfType<Renderer>(true).Where(r => r.gameObject.layer == Outlines.Layer).ToArray(); var on = l.Where(r => r.enabled && r.gameObject.activeInHierarchy).ToArray(); var c = Camera.main.transform;
            return $"{l.Length} there, {on.Length} on, {on.Count(r => r.isVisible)} visible, {Outlines.Known} known, outlines {Outlines.Last}; nearest {string.Join(", ", on.OrderBy(r => (r.bounds.center - c.position).sqrMagnitude).Take(3).Select(r => $"{Top(r)} {r.bounds.center} {Vector3.SignedAngle(c.forward, r.bounds.center - c.position, Vector3.up):0} deg"))}";
        }
        // "turn <s> <degrees a frame> [up]": looks round (up: also from 15 degrees down to straight up) quickly in a frozen picture, once with things left out and once with everything, and compares the two frame by frame: does anything show up late?
        public static IEnumerator Turn(float by, Action<string> log, bool up = false)
        {
            float Tilt(int i) => up ? -37 + 52 * Mathf.Sin(i * .21f) : 8 * Mathf.Sin(i * .3f); float clock = Time.timeScale; Time.timeScale = 0; Touch.Hidden = true; string back = Screens.Back; var end = new WaitForEndOfFrame(); int w = Screen.width, h = Screen.height, n = 90; var pic = new Texture2D(w, h, TextureFormat.RGBA32, false); var seen = new List<byte[]>[] { new List<byte[]>(), new List<byte[]>(), new List<byte[]>() }; int most = 0; var out_ = new List<HashSet<Renderer>>(); var how = new[] { new List<string>(), new List<string>(), new List<string>() }; var cam = Camera.main; var was = cam.transform.rotation;
            var stop = cam.GetComponents<MonoBehaviour>().Where(m => m.enabled && m.GetType().Name.Contains("Brain")).ToArray(); foreach (var m in stop) m.enabled = false; yield return new WaitForSecondsRealtime(.5f);
            for (int pass = -1; pass < 3; pass++)      // -1: once round with everything, or things that only start moving when first seen look like a fault
            {
                Screens.Back = pass == 0 ? "" : "all"; yield return null; yield return null;
                for (int i = 0; i < n; i++)
                {
                    cam.transform.rotation = Quaternion.Euler(Tilt(i), was.eulerAngles.y + i * by, 0); yield return end; if (pass < 0) continue; how[pass].Add(Screens.Copies + " " + FarSky.Last + " " + Mist.Last); pic.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); var all = pic.GetRawTextureData<byte>(); var some = new byte[(w / 3) * (h / 3) * 3]; int k = 0; for (int y = 0; y < h / 3; y++) for (int x = 0; x < w / 3; x++) { int at = (y * 3 * w + x * 3) * 4; some[k++] = all[at]; some[k++] = all[at + 1]; some[k++] = all[at + 2]; } seen[pass].Add(some); if (pass == 0) { var gone = Hide.Now(); most = Math.Max(most, gone.Count); out_.Add(new HashSet<Renderer>(gone)); }
                }
            }
            int Points(byte[] a, byte[] b) { int d = 0; for (int k = 0; k < a.Length; k += 3) if (Math.Abs(a[k] - b[k]) > 6 || Math.Abs(a[k + 1] - b[k + 1]) > 6 || Math.Abs(a[k + 2] - b[k + 2]) > 6) d++; return d; }
            int bad = 0, worst = 0, same = 0, noisy = 0, noise = 0, at0 = -1; var where = new List<string>();
            for (int i = 0; i < n; i++)
            {
                int d = Points(seen[0][i], seen[1][i]), z = Points(seen[1][i], seen[2][i]); if (z > 0) { noisy++; noise = Math.Max(noise, z); } if (d > 0) { bad++; if (d > worst) { worst = d; at0 = i; } where.Add($"{i}:{d}/{z}"); } if (i > 0 && seen[1][i].AsSpan().SequenceEqual(seen[1][i - 1])) same++;
            }
            if (at0 >= 0)      // the worst picture again, standing still: which of the things left out then would have shown?
            {
                Screens.Back = "all"; cam.transform.rotation = Quaternion.Euler(Tilt(at0), was.eulerAngles.y + at0 * by, 0); yield return null; yield return null; yield return end; pic.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); var full = pic.GetRawTextureData<byte>().ToArray(); int told = 0;
                foreach (var x in out_[at0]) { if (x == null) continue; x.forceRenderingOff = true; yield return end; pic.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); var one = pic.GetRawTextureData<byte>(); x.forceRenderingOff = false; int d = 0; for (int k = 0; k < full.Length; k += 4) if (Math.Abs(full[k] - one[k]) > 6 || Math.Abs(full[k + 1] - one[k + 1]) > 6) d++; if (d > 0 && told++ < 6) log($"turn: picture {at0}: wrongly left out: {Top(x)}/{x.name} [{x.sharedMaterial.shader.name}] {d} pixels, box {x.bounds.center} {x.bounds.size}, {Hide.Told(x)}"); }
                int dx0 = w, dx1 = 0, dy0 = h, dy1 = 0; for (int k = 0; k < seen[0][at0].Length; k++) if (Math.Abs(seen[0][at0][k] - seen[1][at0][k]) > 6) { int x = k / 3 % (w / 3) * 3, y = k / 3 / (w / 3) * 3; dx0 = Math.Min(dx0, x); dx1 = Math.Max(dx1, x); dy0 = Math.Min(dy0, y); dy1 = Math.Max(dy1, y); }
                log($"turn: picture {at0}: differs in {dx0}..{dx1} x {dy0}..{dy1}"); if (at0 > 0) foreach (var x in out_[at0 - 1].Except(out_[at0]))
                {
                    if (x == null) continue; x.forceRenderingOff = true; yield return end; pic.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); var one = pic.GetRawTextureData<byte>(); x.forceRenderingOff = false; int d = 0, x0 = w, x1 = 0, y0 = h, y1 = 0; for (int k = 0; k < full.Length; k += 4) if (Math.Abs(full[k] - one[k]) > 6 || Math.Abs(full[k + 1] - one[k + 1]) > 6) { d++; int px = k / 4 % w, py = k / 4 / w; x0 = Math.Min(x0, px); x1 = Math.Max(x1, px); y0 = Math.Min(y0, py); y1 = Math.Max(y1, py); }
                    if (d > 0) log($"turn: back in picture {at0}: {Top(x)}/{x.name} {x.GetType().Name} [{x.sharedMaterial.shader.name}] shadow {x.shadowCastingMode}, batched {x.isPartOfStaticBatch}, layer {x.gameObject.layer}: {d} pixels in {x0}..{x1} x {y0}..{y1}");
                }
                log($"turn: picture {at0}: with things left out [{how[0][at0]}], with everything [{how[1][at0]}]"); foreach (var x in out_[at0 - 1].Except(out_[at0]).Take(8)) log($"turn: came back: {Top(x)}/{x.name}"); foreach (var x in out_[at0].Except(out_[at0 - 1]).Take(8)) log($"turn: went: {Top(x)}/{x.name}");
                for (int k = 0; k < 2; k++) { var t = new Texture2D(w / 3, h / 3, TextureFormat.RGB24, false); t.SetPixelData(seen[k][at0], 0); System.IO.File.WriteAllBytes(System.IO.Path.Combine(Application.isMobilePlatform ? Application.persistentDataPath : System.IO.Path.Combine(Application.dataPath, ".."), "turn-" + (int)was.eulerAngles.y + "-" + k + ".png"), t.EncodeToPNG()); }
                foreach (var x in out_[at0]) if (x != null) x.forceRenderingOff = true; yield return end; pic.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); { var one = pic.GetRawTextureData<byte>(); int d = 0; for (int k = 0; k < full.Length; k += 4) if (Math.Abs(full[k] - one[k]) > 6 || Math.Abs(full[k + 1] - one[k + 1]) > 6) d++; log($"turn: picture {at0}: all left out together: {d} pixels of the full picture differ"); }
                var left = out_[at0].Where(x => x != null).ToList(); var culprits = new List<Renderer>();      // put them back one by one: whose return changes the picture?
                byte[] before = pic.GetRawTextureData<byte>().ToArray(); foreach (var x in left) { x.forceRenderingOff = false; yield return end; pic.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); var one = pic.GetRawTextureData<byte>().ToArray(); int d = 0; for (int k = 0; k < one.Length; k += 4) if (Math.Abs(before[k] - one[k]) > 6 || Math.Abs(before[k + 1] - one[k + 1]) > 6) d++; if (d > 0) log($"turn: its return shows {d} pixels: {Top(x)}/{x.name} [{x.sharedMaterial.shader.name}] box {x.bounds.center} {x.bounds.size}, {Vector3.Distance(cam.transform.position, x.bounds.center):0} m away"); before = one; }
                log($"turn: picture {at0}: {told} of {out_[at0].Count} left out would show when standing still");
            }
            log($"turn: {n} pictures, {by} degrees each, up to {most} things left out: {bad} differ, most {worst} of {w / 3 * (h / 3)} points{(where.Count > 0 ? " (" + string.Join(" ", where.Take(20)) + ")" : "")}; everything against everything: {noisy} differ, most {noise}; {same} the same as the one before"); cam.transform.rotation = was; foreach (var m in stop) m.enabled = true; Screens.Back = back; Time.timeScale = clock;
        }
        static string Top(Renderer r) { var t = r.transform; string s = ""; var l = new List<string>(); while (t != null) { l.Add(t.name); t = t.parent; } l.Reverse(); s = string.Join("/", l.Take(3)); return s; }
    }
}
