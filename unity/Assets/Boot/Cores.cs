using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace EnaPort
{
    // Which threads may run on which of the phone's cores. Unity ties its main, drawing, helper and loading threads to the fast cores, and what these start (sound, video) inherits it.
    // On a phone with only two fast cores everything queues for those two while six small ones have room. There: the main and the drawing thread keep the fast cores, sound, video and our diary go
    // to the small ones, all others may run anywhere. A phone with more than three fast cores stays as Unity has it. Setting: "cores" in performance.ini, off unless the player turns it on: not proven on a weak phone yet, and sound costs more on small cores. GPL-3.0-or-later.
    public static class Cores
    {
        sealed class T { public string name; public ulong first, set; public bool sure; }
        static readonly Dictionary<int, T> s_Threads = new Dictionary<int, T>(); static ulong s_Fast, s_All; static bool s_On, s_Forced; static int s_Failed, s_Again, s_Told; static string s_Said = "";
        public static string Root = "/proc/self";      // for tests

        static int Count(ulong m) { int n = 0; for (; m != 0; m &= m - 1) n++; return n; }
        static bool Few => s_Fast != 0 && s_Fast != s_All && (s_Forced || Count(s_Fast) <= 3 && Count(s_All & ~s_Fast) >= 3);
        public static bool On => s_On;
        public static bool Able { get { lock (s_Threads) return Few; } }

        // the cores a thread should have; "first" is what it had when we first saw it
        public static ulong Want(string name, ulong first, ulong fast, ulong all)
        {
            if (first != fast || name.StartsWith("UnityMain", StringComparison.Ordinal) || name.StartsWith("UnityGfx", StringComparison.Ordinal)) return first;      // not tied by Unity, or meant to be there
            if (name.StartsWith("FMOD", StringComparison.Ordinal) || name.Contains("Codec") || name == "EnaDiary") return all & ~fast;
            return all;
        }

        static ulong Allowed(string status) { foreach (var l in File.ReadLines(status)) if (l.StartsWith("Cpus_allowed:", StringComparison.Ordinal)) { var h = l.Substring(13).Trim().Replace(",", ""); return ulong.Parse(h.Length > 16 ? h.Substring(h.Length - 16) : h, NumberStyles.HexNumber, CultureInfo.InvariantCulture); } return 0; }
#if UNITY_ANDROID && !UNITY_EDITOR
        [DllImport("c")] static extern int sched_setaffinity(int thread, IntPtr size, ref ulong mask);
        static bool Give(int id, ulong mask) => sched_setaffinity(id, (IntPtr)8, ref mask) == 0;
#else
        public static Func<int, ulong, bool> Give = (id, mask) => true;
#endif
        public static void Set(bool on) { lock (s_Threads) { if (on == s_On) return; s_On = on; } Look(); }
        public static void Force() { lock (s_Threads) s_Forced = true; Look(); }      // for tests: also with many fast cores

        // every few seconds on the diary's thread, as new threads keep coming; also at once when the setting changes
        public static void Look()
        {
            lock (s_Threads) try
            {
                if (!Directory.Exists(Root + "/task")) return; var here = new HashSet<int>();
                foreach (var d in Directory.GetDirectories(Root + "/task"))
                {
                    int id = int.Parse(Path.GetFileName(d), CultureInfo.InvariantCulture); here.Add(id); bool old = s_Threads.TryGetValue(id, out var was); if (old && was.sure) continue;
                    try { s_Threads[id] = new T { name = File.ReadAllText(d + "/comm").Trim(), first = old && was.set != 0 ? was.first : Allowed(d + "/status"), set = old ? was.set : 0, sure = old }; } catch (IOException) { }      // it has just ended. Looked at twice: a new one gets its name and its cores a moment after it starts
                }
                foreach (var id in s_Threads.Keys.Where(k => !here.Contains(k)).ToList()) s_Threads.Remove(id);
                if (s_Fast == 0) { s_All = Allowed(Root + "/status"); s_Fast = s_Threads.Values.FirstOrDefault(t => t.name == "UnityMain")?.first ?? 0; if (s_Fast == 0) return; }      // /proc/self/status is Android's own first thread, which Unity leaves alone
                if (Few) foreach (var k in s_Threads)
                {
                    var t = k.Value; ulong want = s_On ? Want(t.name, t.first, s_Fast, s_All) : t.first; if (want == t.first && t.set == 0) continue;
                    try { if (t.set == want && Allowed($"{Root}/task/{k.Key}/status") == want) continue; } catch (IOException) { continue; }
                    if (t.set == want) s_Again++; if (Give(k.Key, want)) t.set = want; else s_Failed++;      // "again": Android gives every thread all cores back when the app was in the background
                }
            }
            catch (Exception e) { if (s_Told++ < 3) Diary.Write("cores: FAIL " + e.Message); }
        }
        // for the diary, whenever it differs from the last time: who may run where
        public static string Report()
        {
            lock (s_Threads)
            {
                if (s_Fast == 0) return ""; string Name(ulong m) => m == s_All ? "any" : m == s_Fast ? "fast" : m == (s_All & ~s_Fast) ? "small" : "0x" + m.ToString("x");
                var s = $"fast 0x{s_Fast:x} of 0x{s_All:x}, {(!Few ? "left as Unity has them" : s_On ? "spread by us" : "as Unity has them, by the setting")}: " + string.Join("; ", s_Threads.Values.GroupBy(t => t.set != 0 ? t.set : t.first).OrderBy(g => Name(g.Key)).Select(g => Name(g.Key) + " " + string.Join(", ", g.Select(t => t.name).Distinct().OrderBy(n => n, StringComparer.Ordinal).Take(14)))) + (s_Failed > 0 ? $"; {s_Failed} refused" : "") + (s_Again > 0 ? $"; {s_Again} set again" : "");
                if (s == s_Said || s_Told >= 40) return ""; s_Said = s; s_Told++; return s;
            }
        }
    }
}
