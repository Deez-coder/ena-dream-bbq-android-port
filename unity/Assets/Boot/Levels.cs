using System; using System.IO; using UnityEngine.SceneManagement;

namespace EnaPort
{
    // The game asks Unity for its levels by number and checks saves against that list. In this app the levels are loaded files, not part of the app,
    // so Unity's own answers would be "unknown" (every save would restart at Outworld). tools/stage sends the game's questions here. GPL-3.0-or-later.
    public static class Levels
    {
        static string[] s_Paths = new string[0];      // the game's own list, in its order (levels.txt from ena-convert)
        public static void Read(string file) { if (File.Exists(file)) s_Paths = File.ReadAllLines(file); else UnityEngine.Debug.Log("ENA play: FAIL no list of levels"); }
        static string Name(string path) => Path.GetFileNameWithoutExtension(path);

        public static int get_sceneCountInBuildSettings() => s_Paths.Length;
        public static string GetScenePathByBuildIndex(int i) => i >= 0 && i < s_Paths.Length ? s_Paths[i] : "";
        public static int GetBuildIndexByScenePath(string s) => string.IsNullOrEmpty(s) ? -1 : Array.FindIndex(s_Paths, p => string.Equals(s.EndsWith(".unity", StringComparison.OrdinalIgnoreCase) ? p : s.IndexOf('/') >= 0 ? p.Substring(0, p.Length - 6) : Name(p), s, StringComparison.OrdinalIgnoreCase));
        public static int get_buildIndex(ref Scene s) => GetBuildIndexByScenePath(s.name);
        public static void LoadScene(int i) => SceneManager.LoadScene(Name(GetScenePathByBuildIndex(i)));
    }
}
