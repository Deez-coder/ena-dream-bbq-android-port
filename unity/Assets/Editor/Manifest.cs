// Adds what Unity's manifest template lacks: the launcher, simpleperf may attach without root, and makers' game modes recognise the app. GPL-3.0-or-later.
using System.IO; using UnityEditor.Android;

class Manifest : IPostGenerateGradleAndroidProject
{
    static readonly string[] Aot = { "mscorlib.dll", "System.dll", "System.Core.dll", "UnityEngine.CoreModule.dll", "UnityEngine.JSONSerializeModule.dll", "UnityEngine.UI.dll", "Unity.TextMeshPro.dll", "Unity.RenderPipelines.Core.Runtime.dll", "Unity.Addressables.dll", "Unity.ResourceManager.dll", "Cinemachine.dll", "Newtonsoft.Json.dll" };
    public int callbackOrder => 0;
    public void OnPostGenerateGradleAndroidProject(string path)
    {
        string f = Path.Combine(path, "src/main/AndroidManifest.xml"), s = File.ReadAllText(f);
        // The launcher (Assets/Launcher) is what the icon opens; it and the set-up run in a process of their own, so that leaving the game doesn't end them and the game has its memory for itself.
        if (!s.Contains("LauncherActivity"))
        {
            const string icon = "<category android:name=\"android.intent.category.LAUNCHER\" />"; if (!s.Contains(icon)) throw new System.Exception("the manifest has no launcher entry to move");
            s = s.Replace(icon, "").Replace("<application", @"<uses-permission android:name=""android.permission.FOREGROUND_SERVICE"" /><uses-permission android:name=""android.permission.FOREGROUND_SERVICE_DATA_SYNC"" /><uses-permission android:name=""android.permission.POST_NOTIFICATIONS"" /><uses-permission android:name=""android.permission.WAKE_LOCK"" />
  <application").Replace("</application>", @"<service android:name=""com.enaport.launcher.InstallService"" android:process="":launcher"" android:exported=""false"" android:foregroundServiceType=""dataSync"" />
    <provider android:name=""com.enaport.launcher.ReportProvider"" android:authorities=""com.enaport.bbq.report"" android:process="":launcher"" android:exported=""false"" android:grantUriPermissions=""true"" />
    <activity android:name=""com.enaport.launcher.LauncherActivity"" android:process="":launcher"" android:exported=""true"" android:theme=""@android:style/Theme.DeviceDefault.NoActionBar""><intent-filter><action android:name=""android.intent.action.MAIN"" /><category android:name=""android.intent.category.LAUNCHER"" /></intent-filter></activity>
    <activity android:name=""com.enaport.launcher.ControlsActivity"" android:process="":launcher"" android:exported=""false"" android:screenOrientation=""sensorLandscape"" android:theme=""@android:style/Theme.DeviceDefault.NoActionBar"" android:configChanges=""orientation|screenSize|smallestScreenSize|screenLayout|keyboard|keyboardHidden"" /></application>");
        }
        if (!s.Contains("extractNativeLibs")) s = s.Replace("<application", "<application android:extractNativeLibs=\"true\"");      // Android runs programs only from the folder it unpacks libraries to
        if (!s.Contains("profileable")) { s = s.Replace("</application>", "<profileable android:shell=\"true\" /></application>"); }
        File.WriteAllText(f, s);
        // The app's own libraries as this very build left them: the interpreter needs exactly these (Boot.OwnLibraries).
        string from = "Library/Bee/artifacts/Android/ManagedStripped", to = Path.Combine(path, "src/main/assets/aot"); if (Directory.Exists(to)) Directory.Delete(to, true); Directory.CreateDirectory(to);
        foreach (var n in Aot) File.Copy(Path.Combine(from, n), Path.Combine(to, n)); File.WriteAllText(Path.Combine(to, "list.txt"), string.Join("\n", Aot) + "\n");
        File.WriteAllText(Path.Combine(path, "src/main/assets/touch-layout.txt"), EnaPort.Touch.Defaults());      // the buttons as made, for the launcher's editor (ControlsActivity)
    }
}
