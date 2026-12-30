using System; using System.IO; using UnityEngine;

namespace EnaPort
{
    // The Supporter Edition. The game asks Steam whether it is owned; tools/stage (3b) sends that question here. The answer is yes only if the launcher's set-up found the bonus files that only owners get, all 65 unchanged (Bonus.java); it then leaves
    // a note in the app's private folder, where other apps and the PC can't write. GPL-3.0-or-later.
    public static class Supporter
    {
        static bool s_Owned;
        public static bool Owned() => s_Owned;

        public static void Start(string play, Action<string> log)
        {
            try
            {
                string dir = play;
#if UNITY_ANDROID && !UNITY_EDITOR
                using (var p = new AndroidJavaClass("com.unity3d.player.UnityPlayer")) using (var a = p.GetStatic<AndroidJavaObject>("currentActivity")) using (var f = a.Call<AndroidJavaObject>("getFilesDir")) dir = f.Call<string>("getPath");
#endif
                s_Owned = File.Exists(Path.Combine(dir, "supporter.txt")); log(s_Owned ? "Supporter Edition: added" : "Supporter Edition: not added");
            }
            catch (Exception e) { log("FAIL Supporter Edition: " + e.Message); }
        }

        // "View Bonus Files": the phone's file manager, or a word that they are not on the phone. False = the game's own way (PC).
        public static bool Show()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try { using (var p = new AndroidJavaClass("com.unity3d.player.UnityPlayer")) using (var a = p.GetStatic<AndroidJavaObject>("currentActivity")) using (var g = new AndroidJavaClass("com.enaport.launcher.Extras")) g.CallStatic("show", a); } catch (Exception e) { Debug.LogException(e); }
            return true;
#else
            return false;
#endif
        }
    }
}
