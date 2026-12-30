using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace EnaPort
{
    // First test: load the player's prepared DLLs and check that every type in them can be resolved. Log lines start with "ENA".
    public sealed class Boot : MonoBehaviour
    {
        string text = "Loading...";

        static string Root => Application.persistentDataPath;

        void Start()
        {
            if (GameStart.Wanted) { gameObject.AddComponent<GameStart>(); enabled = false; return; }
            if (SceneView.Wanted) { gameObject.AddComponent<SceneView>(); enabled = false; return; }
            Application.targetFrameRate = 60;
            try { text = Load(); }
            catch (Exception e) { text = "FAILED: " + e; }
            Debug.Log("ENA result: " + text);
        }

        // The player's prepared DLLs, in order: each one after those it needs.
        public static void LoadDlls()
        {
            foreach (var (name, dll) in OwnLibraries()) { var r = HybridCLR.RuntimeApi.LoadMetadataForAOTAssembly(dll, HybridCLR.HomologousImageMode.SuperSet); if (r != HybridCLR.LoadImageErrorCode.OK) Debug.LogError("ENA metadata " + name + ": " + r); }
            foreach (var n in File.ReadAllLines(Path.Combine(Root, "game", "list.txt")).Select(l => l.Trim()).Where(l => l != "")) Assembly.Load(File.ReadAllBytes(Path.Combine(Root, "game", n + ".dll")));
        }

        // The app's own libraries as its build left them, for the interpreter: in the APK (Editor/Manifest.cs puts them there), so they always fit the app. An app built without them reads <files>/aot.
        static System.Collections.Generic.IEnumerable<(string, byte[])> OwnLibraries()
        {
            var list = Application.platform == RuntimePlatform.Android ? Asset("aot/list.txt") : null;
            if (list == null) { foreach (var f in Directory.GetFiles(Path.Combine(Root, "aot"), "*.dll")) yield return (Path.GetFileName(f), File.ReadAllBytes(f)); yield break; }
            foreach (var n in System.Text.Encoding.UTF8.GetString(list).Split('\n').Select(l => l.Trim()).Where(l => l != "")) yield return (n, Asset("aot/" + n) ?? throw new Exception("not in the app: " + n));
        }

        static byte[] Asset(string name)
        {
            using var r = UnityEngine.Networking.UnityWebRequest.Get(Application.streamingAssetsPath + "/" + name); r.SendWebRequest(); while (!r.isDone) System.Threading.Thread.Sleep(1);
            return r.result == UnityEngine.Networking.UnityWebRequest.Result.Success ? r.downloadHandler.data : null;
        }

        static string Load()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            string aot = Path.Combine(Root, "aot"), game = Path.Combine(Root, "game");
            int meta = 0;
            if (Directory.Exists(aot))
                foreach (var f in Directory.GetFiles(aot, "*.dll"))
                {
                    var r = HybridCLR.RuntimeApi.LoadMetadataForAOTAssembly(File.ReadAllBytes(f), HybridCLR.HomologousImageMode.SuperSet);
                    if (r == HybridCLR.LoadImageErrorCode.OK) meta++; else Debug.LogError("ENA metadata " + Path.GetFileName(f) + ": " + r);
                }
            int dlls = 0, types = 0, bad = 0;
            foreach (var line in File.ReadAllLines(Path.Combine(game, "list.txt")))
            {
                var n = line.Trim();
                if (n.Length == 0) continue;
                var a = Assembly.Load(File.ReadAllBytes(Path.Combine(game, n + ".dll")));
                dlls++;
                Type[] all;
                try { all = a.GetTypes(); }
                catch (ReflectionTypeLoadException e)
                {
                    all = e.Types.Where(t => t != null).ToArray();
                    foreach (var x in e.LoaderExceptions.Take(3)) Debug.LogError("ENA types " + n + ": " + x.Message);
                    bad += e.LoaderExceptions.Length;
                }
                types += all.Length;
                foreach (var t in all)
                    try
                    {
                        const BindingFlags every = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
                        foreach (var f in t.GetFields(every)) { var _ = f.FieldType; }
                        t.GetMethods(every);
                    }
                    catch (Exception e) { if (bad++ < 40) Debug.LogError("ENA type " + n + " " + t + ": " + e.Message); }
            }
            return $"{dlls} DLLs, {types} types, {bad} problems, {meta} metadata files, {clock.ElapsedMilliseconds} ms";
        }

        void OnGUI()
        {
            GUI.skin.label.fontSize = Screen.height / 24;
            GUI.Label(new Rect(40, 40, Screen.width - 80, Screen.height - 80), "ENA port, first test\n" + text);
        }
    }
}
