using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace EnaPort
{
    // Shows one converted scene without running the game: <files>/scenes/view.txt holds its name. Takes the same pictures on the phone and in a Windows player
    // (-scenes <dir>, there with the game's own PC shaders), so the two can be compared. Log lines start with "ENA view". GPL-3.0-or-later.
    public sealed class SceneView : MonoBehaviour
    {
        static string Dir { get { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-scenes"); return i >= 0 ? a[i + 1] : Path.Combine(Application.persistentDataPath, "scenes"); } }
        public static bool Wanted => File.Exists(Path.Combine(Dir, "view.txt"));
        readonly Dictionary<string, int> m_Errors = new Dictionary<string, int>();
        string m_Text = "Loading...";
        static void Log(string s) => Debug.Log("ENA view: " + s);
        void OnError(string m, string at, LogType t) { if (t == LogType.Log || t == LogType.Warning) return; var k = m.Length > 200 ? m.Substring(0, 200) : m; m_Errors[k] = m_Errors.TryGetValue(k, out int n) ? n + 1 : 1; }
        void OnGUI() { if (m_Text == "") return; GUI.skin.label.fontSize = Screen.height / 30; GUI.Label(new Rect(40, 30, Screen.width - 80, 200), m_Text); }

        IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject); Application.logMessageReceived += OnError; Application.targetFrameRate = 120; QualitySettings.vSyncCount = 0; Screen.sleepTimeout = SleepTimeout.NeverSleep;
            bool pc = Application.platform == RuntimePlatform.WindowsPlayer; string dir = Dir, name = File.ReadAllText(Path.Combine(dir, "view.txt")).Trim(); Log($"{name}, {SystemInfo.graphicsDeviceType}, {SystemInfo.graphicsDeviceName}, {Screen.width}x{Screen.height}");
            if (!pc) { Screen.SetResolution(1560, 720, true); yield return null; yield return null; }      // same size as the PC's pictures
            float t0 = Time.realtimeSinceStartup;
            foreach (var f in File.ReadAllLines(Path.Combine(dir, "data.txt")).Prepend("shaders").Where(f => File.Exists(Path.Combine(dir, f)))) if (AssetBundle.LoadFromFile(Path.Combine(dir, f)) == null) Log("FAIL bundle " + f);
            // the game's own shaders (--windows), Lit first: others borrow passes from it (UsePass), and Unity draws nothing with them if it comes later
            foreach (var x in AssetBundle.GetAllLoadedAssetBundles().Where(b => !b.isStreamedSceneAssetBundle).SelectMany(b => b.GetAllAssetNames().Where(n => n.StartsWith("shader/")).Select(n => (b, n))).OrderBy(x => x.n.Contains("pipeline/lit#") ? 0 : 1).ToList()) x.b.LoadAsset<Shader>(x.n);
            var level = AssetBundle.LoadFromFile(Path.Combine(dir, name.ToLower())); if (level == null) { Log("FAIL scene bundle"); yield break; }
            // Unity's blank bump map, as the shaders see it: it can differ between platforms
            var blank = RenderTexture.GetTemporary(4, 4, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear); Graphics.Blit(Texture2D.normalTexture, blank); RenderTexture.active = blank;
            var read = new Texture2D(4, 4, TextureFormat.RGBAFloat, false, true); read.ReadPixels(new Rect(0, 0, 4, 4), 0, 0); RenderTexture.active = null; Log($"blank bump map {Texture2D.normalTexture.width}x{Texture2D.normalTexture.height} {Texture2D.normalTexture.graphicsFormat}: {read.GetPixel(1, 1).ToString("0.0000")}");

            // every run shows the same moment: the clock is put at 23.7 s (a round number would hide mistakes in scrolling) and stopped before the scene loads
            Time.maximumDeltaTime = 100; Time.captureDeltaTime = 23.7f - Time.time; yield return null; Time.timeScale = 0; Time.captureDeltaTime = 0; yield return null;
            var op = SceneManager.LoadSceneAsync(name, LoadSceneMode.Single); if (op == null) { Log("FAIL no such scene"); yield break; }
            yield return op; yield return null;
            foreach (var p in FindObjectsOfType<ParticleSystem>()) p.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            uint seed = 1; foreach (var p in FindObjectsOfType<ParticleSystem>().OrderBy(p => p.name, System.StringComparer.Ordinal).ThenBy(p => p.transform.position.x).ThenBy(p => p.transform.position.z)) { p.useAutoRandomSeed = false; p.randomSeed = seed++; p.Simulate(8, false, true); }
            foreach (var an in FindObjectsOfType<Animator>()) if (an.runtimeAnimatorController != null) { an.cullingMode = AnimatorCullingMode.AlwaysAnimate; an.Rebind(); an.Update(2); }
            Log($"clock at {Time.time:0.000} s, {FindObjectsOfType<ParticleSystem>().Length} particle systems, {FindObjectsOfType<Animator>().Length} animators");

            // hide.txt: materials of marker boxes the game's scripts would hide. views.txt: "x y z  look-at x y z  angle" per line, instead of the views found below.
            string[] Lines(string f) => File.Exists(Path.Combine(dir, f)) ? File.ReadAllLines(Path.Combine(dir, f)).Select(l => l.Trim()).Where(l => l != "").ToArray() : new string[0];
            // near.txt: material names. Instead of the usual views: two close ones of the largest thing with each material, switched on if the scene has it off.
            var near = Lines("near.txt"); var close = new List<Renderer>();
            foreach (var n in near) { var r = FindObjectsOfType<Renderer>(true).Where(x => x.sharedMaterials.Any(m => m != null && m.name == n)).OrderByDescending(x => x.gameObject.activeInHierarchy).ThenByDescending(x => x.bounds.size.sqrMagnitude).ThenBy(x => x.name, System.StringComparer.Ordinal).ThenBy(x => x.transform.position.x).ThenBy(x => x.transform.position.z).FirstOrDefault(); if (r == null) { Log("nothing has " + n); continue; } r.enabled = true; for (var t = r.transform; t != null; t = t.parent) t.gameObject.SetActive(true); close.Add(r); }
            if (near.Length > 0)      // values the game's scripts set
            {
                var sky = new Texture2D(2, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point }; sky.SetPixels(new[] { Color.clear, new Color(.2f, .5f, .3f, .4f) }); sky.Apply(); Shader.SetGlobalTexture("_SkyboxCameraColor", sky);
                foreach (var m in close.SelectMany(r => r.sharedMaterials).Where(m => m != null && m.HasProperty("Vector1_9662463E"))) { m.SetFloat("Vector1_9662463E", .1f); m.SetColor("_Color", new Color(.4f, .1f, .5f, 1)); }
                if (File.Exists(Path.Combine(dir, "values.txt"))) foreach (var m in close.SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct())      // what each material holds, for a shader that differs
                    for (int i = 0; i < m.shader.GetPropertyCount(); i++) { int id = m.shader.GetPropertyNameId(i); var t = m.shader.GetPropertyType(i); Log($"value {m.name} {m.shader.GetPropertyName(i)} = {(t == ShaderPropertyType.Texture ? (m.GetTexture(id) is Texture x && x != null ? $"{x.name} {x.dimension} {x.width}" : "none") : t == ShaderPropertyType.Color ? m.GetColor(id).ToString("0.000") : t == ShaderPropertyType.Vector ? m.GetVector(id).ToString() : m.GetFloat(id).ToString())}"); }
                var body = new[] { ("Head", 0, .35f, 0, .5f), ("Chest", 0, .2f, 0, .6f), ("Waist", 0, -.05f, 0, .5f), ("ShoulderL", -.12f, .2f, 0, .3f), ("ShoulderR", .12f, .2f, 0, .3f), ("ElbowL", -.3f, .1f, .05f, .3f), ("ElbowR", .3f, .1f, 0, .3f), ("HandL", -.4f, .25f, .1f, .3f), ("HandR", .4f, -.1f, 0, .3f), ("FootL", -.15f, -.4f, 0, .3f), ("FootR", .15f, -.4f, 0, .3f) };
                foreach (var m in close.SelectMany(r => r.sharedMaterials).Where(m => m != null && m.HasProperty("_posHead"))) foreach (var b in body) m.SetVector("_pos" + b.Item1, new Vector4(b.Item2, b.Item3, b.Item4, b.Item5));
            }
            var hide = Lines("hide.txt"); foreach (var r in FindObjectsOfType<Renderer>().Where(r => r.sharedMaterials.Any(m => m != null && (hide.Contains(m.name) || m.shader.name == "Unlit/EditorTrigger" || m.shader.name == "EnaPort/Nothing")))) r.enabled = false;
            var shown = FindObjectsOfType<Renderer>().Where(r => r.enabled).ToArray();
            Log($"loaded in {Time.realtimeSinceStartup - t0:0.00} s: {FindObjectsOfType<Transform>(true).Length} objects, {shown.Length} renderers, {FindObjectsOfType<Light>().Length} lights, {Texture.currentTextureMemory >> 20} MB of textures, fog {RenderSettings.fog} {RenderSettings.fogMode}, sky {(RenderSettings.skybox != null ? RenderSettings.skybox.shader.name : "none")}");
            Log($"missing: {shown.Count(r => r.sharedMaterials.Any(m => m == null))} renderers without a material, {shown.Count(r => r.sharedMaterials.Any(m => m != null && (m.shader == null || !m.shader.isSupported)))} with a shader that doesn't work, {FindObjectsOfType<MeshFilter>().Count(f => f.sharedMesh == null)} without a mesh");
            foreach (var g in shown.SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().GroupBy(m => m.shader.name).OrderBy(g => g.Key)) Log($"shader {g.Key}: {g.Count()} materials");
            foreach (var c in FindObjectsOfType<Canvas>()) c.enabled = false;

            // where to look from: the scene's own cameras, then four views from the middle of its things and four from around it
            var views = new List<(Vector3 at, Quaternion to, float fov)>();
            foreach (var c in FindObjectsOfType<Camera>(true).OrderBy(c => c.name, System.StringComparer.Ordinal)) { if (c.targetTexture == null && views.Count < 3 && !views.Any(v => (v.at - c.transform.position).sqrMagnitude < .01f)) views.Add((c.transform.position, c.transform.rotation, c.fieldOfView)); c.gameObject.SetActive(false); }
            float Mid(System.Func<Vector3, float> f) { var v = shown.Select(r => f(r.bounds.center)).OrderBy(x => x).ToArray(); return v[v.Length / 2]; }
            float Wide(System.Func<Vector3, float> f) { var v = shown.Select(r => f(r.bounds.center)).OrderBy(x => x).ToArray(); return v[v.Length * 4 / 5] - v[v.Length / 5]; }
            var mid = new Vector3(Mid(p => p.x), Mid(p => p.y), Mid(p => p.z)); float far = Mathf.Clamp(Mathf.Max(Wide(p => p.x), Wide(p => p.z)), 4, 100);
            for (int i = 0; i < 4; i++) views.Add((mid + Vector3.up * .5f, Quaternion.Euler(10, i * 90 + 30, 0), 75));
            for (int i = 0; i < 4; i++) { var d = Quaternion.Euler(0, i * 90 + 45, 0) * Vector3.forward * far + Vector3.up * far * .6f; views.Add((mid + d, Quaternion.LookRotation(-d), 60)); }
            if (near.Length > 0) { views.Clear(); foreach (var r in close) { var c = r.bounds.center; float d = Mathf.Clamp(r.bounds.extents.magnitude * 1.3f, .3f, 60); foreach (var way in new[] { new Vector3(.6f, .5f, -1), new Vector3(-.5f, .35f, 1) }) views.Add((c + way.normalized * d, Quaternion.LookRotation(-way), 60)); Log($"near {views.Count - 2}: {r.name}, {string.Join("+", r.sharedMaterials.Where(m => m != null).Select(m => m.name))}, {r.bounds.size}"); } }
            var given = Lines("views.txt").Select(l => l.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries).Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray()).ToArray();
            if (given.Length > 0) { views.Clear(); foreach (var g in given) { var at = new Vector3(g[0], g[1], g[2]); views.Add((at, Quaternion.LookRotation(new Vector3(g[3], g[4], g[5]) - at), g[6])); } }
            Log($"{views.Count} views, middle {mid}, size {far:0.0}");

            var cam = new GameObject("view").AddComponent<Camera>(); cam.nearClipPlane = .05f; cam.farClipPlane = 1000; cam.clearFlags = RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor; cam.backgroundColor = Color.gray;
            var extra = cam.GetUniversalAdditionalCameraData(); extra.renderPostProcessing = false; extra.renderShadows = true;
            string pics = pc ? dir + "/" : ""; int nr = 0;
            bool alone = near.Length > 0 && File.Exists(Path.Combine(dir, "alone.txt"));      // each of near.txt's things with nothing else around
            foreach (var v in views)
            {
                if (alone) foreach (var r in shown) r.enabled = r == close[nr / 2];
                cam.transform.SetPositionAndRotation(v.at, v.to); cam.fieldOfView = v.fov; m_Text = ""; yield return new WaitForSecondsRealtime(pc ? .1f : .5f);
                int f0 = Time.frameCount; float s = Time.realtimeSinceStartup; yield return new WaitForSecondsRealtime(pc ? .2f : 1.5f); float fps = (Time.frameCount - f0) / (Time.realtimeSinceStartup - s);
                ScreenCapture.CaptureScreenshot($"{pics}view{nr}.png"); yield return new WaitForSecondsRealtime(pc ? .15f : .5f); Log($"view {nr++}: {fps:0} fps from {v.at}");
            }
            foreach (var e in m_Errors.OrderByDescending(e => e.Value).Take(15)) Log($"error {e.Value}x {e.Key}");
            Log("done"); if (pc) Application.Quit();
            for (int i = 0; ; i++) { var v = views[i % views.Count]; cam.transform.SetPositionAndRotation(v.at, v.to); cam.fieldOfView = v.fov; m_Text = $"{name}, view {i % views.Count}"; yield return new WaitForSecondsRealtime(4); }
        }
    }
}
