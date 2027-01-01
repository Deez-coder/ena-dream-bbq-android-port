using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace EnaPort
{
    // Batch-mode entry points. Run Install once per project, in its own call, before any build.
    public static class Build
    {
        // the player's prepared DLLs (tools/stage), outside the project; read for the keep-list and the call bridges only, never packed
        static string Game => System.Environment.GetEnvironmentVariable("ENA_GAME_DLLS");

        public static void Install()
        {
            var s = HybridCLR.Editor.Settings.HybridCLRSettings.Instance;
            s.hybridclrRepoURL = "https://github.com/focus-creative-games/hybridclr";
            s.il2cppPlusRepoURL = "https://github.com/focus-creative-games/il2cpp_plus";
            HybridCLR.Editor.Settings.HybridCLRSettings.Save();
            var c = new HybridCLR.Editor.Installer.InstallerController();
            if (!c.HasInstalledHybridCLR()) c.InstallDefaultHybridCLR();
            Debug.Log("ENA install: hybridclr installed = " + c.HasInstalledHybridCLR());
            if (!c.HasInstalledHybridCLR()) EditorApplication.Exit(3);
        }

        // The app icon: Assets/Icon, made by tools/icon.py
        public static void Icon()
        {
            Texture2D Load(string name)
            {
                string path = $"Assets/Icon/{name}.png"; AssetDatabase.ImportAsset(path); var im = (TextureImporter)AssetImporter.GetAtPath(path) ?? throw new System.Exception("no " + path + ": run tools/icon.py");
                im.textureType = TextureImporterType.GUI; im.npotScale = TextureImporterNPOTScale.None; im.mipmapEnabled = false; im.isReadable = true; im.textureCompression = TextureImporterCompression.Uncompressed; im.alphaIsTransparency = true; im.SaveAndReimport();
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            var kinds = new[] { (UnityEditor.Android.AndroidPlatformIconKind.Adaptive, new[] { Load("back"), Load("front") }), (UnityEditor.Android.AndroidPlatformIconKind.Round, new[] { Load("round") }), (UnityEditor.Android.AndroidPlatformIconKind.Legacy, new[] { Load("old") }) };
            foreach (var (kind, layers) in kinds)
            {
                var icons = PlayerSettings.GetPlatformIcons(BuildTargetGroup.Android, kind); foreach (var i in icons) i.SetTextures(layers);
                PlayerSettings.SetPlatformIcons(BuildTargetGroup.Android, kind, icons); Debug.Log($"ENA icon: {kind}, {icons.Length} sizes");
            }
        }

        static void Setup()
        {
            var settings = System.Environment.GetEnvironmentVariable("ENA_SETTINGS"); if (!string.IsNullOrEmpty(settings)) GameSettings.Apply(settings);
            Kit.Pipeline();
            PlayerSettings.companyName = "EnaPort";
            PlayerSettings.productName = "BBQ Port";
            Icon();
            // tools/build-app.sh gives both, from unity/VERSION: the name, and the build's own number, which is also Android's version code
            string name = System.Environment.GetEnvironmentVariable("ENA_VERSION"), build = System.Environment.GetEnvironmentVariable("ENA_BUILD"); if (string.IsNullOrEmpty(name) || !int.TryParse(build, out int id)) throw new System.Exception("no version: build with tools/build-app.sh");
            PlayerSettings.bundleVersion = name; PlayerSettings.Android.bundleVersionCode = id;
            EditorUserBuildSettings.androidCreateSymbols = AndroidCreateSymbols.Public;      // to turn a tester's crash into function names; kept by tools/release.sh
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.enaport.bbq");
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetApiCompatibilityLevel(BuildTargetGroup.Android, ApiCompatibilityLevel.NET_Unity_4_8);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.gpuSkinning = false;      // the original has it on; on the phone it cost more than it saved (docs/STATUS.md, build 16)
            PlayerSettings.enableFrameTimingStats = true;      // the measuring runs ask for the graphics chip's own times
            PlayerSettings.stripEngineCode = false;      // the converted scenes use engine classes no script of ours names
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation; PlayerSettings.allowedAutorotateToLandscapeLeft = PlayerSettings.allowedAutorotateToLandscapeRight = true; PlayerSettings.allowedAutorotateToPortrait = PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;      // either way round, as the phone's own rotation lock allows
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.Vulkan, UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
            EditorUserBuildSettings.buildScriptsOnly = false;

            var s = HybridCLR.Editor.Settings.HybridCLRSettings.Instance;
            s.enable = true;
            s.hotUpdateAssemblies = File.ReadAllLines(Path.Combine(Game, "list.txt")).Select(x => x.Trim()).Where(x => x.Length > 0).ToArray();
            s.externalHotUpdateAssembliyDirs = new[] { Game };
            HybridCLR.Editor.Settings.HybridCLRSettings.Save();

            // GenerateAll makes a build of its own from the scene list: an unsaved scene fails it ("Cannot build untitled scene")
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);      // the default one shows Unity's sky and ground until the game's first picture
            var cam = new GameObject("Black").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.cullingMask = 0; RenderSettings.skybox = null;
            new GameObject("Boot").AddComponent<Boot>();
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/Start.unity");
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/Start.unity", true) };
        }

        // A Windows player with only the scene viewer: the PC picture to compare the phone with. Runs in a project of its own (tools/viewer-pc.sh).
        public static void Viewer()
        {
            HybridCLR.Editor.Settings.HybridCLRSettings.Instance.enable = false; HybridCLR.Editor.Settings.HybridCLRSettings.Save();      // no game code in the viewer
            var settings = System.Environment.GetEnvironmentVariable("ENA_SETTINGS"); if (!string.IsNullOrEmpty(settings)) GameSettings.Apply(settings);
            Kit.Pipeline(); PlayerSettings.colorSpace = ColorSpace.Linear; PlayerSettings.companyName = "EnaPort"; PlayerSettings.productName = "BBQ Viewer"; PlayerSettings.stripEngineCode = false; PlayerSettings.runInBackground = true;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x); PlayerSettings.fullScreenMode = FullScreenMode.Windowed; PlayerSettings.defaultScreenWidth = 1560; PlayerSettings.defaultScreenHeight = 720;
            Directory.CreateDirectory("Assets/Scenes"); var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); new GameObject("Boot").AddComponent<Boot>(); EditorSceneManager.SaveScene(scene, "Assets/Scenes/Start.unity");
            var r = BuildPipeline.BuildPlayer(new[] { "Assets/Scenes/Start.unity" }, "Builds/viewer.exe", BuildTarget.StandaloneWindows64, BuildOptions.None);
            Debug.Log($"ENA viewer: {r.summary.result}, {r.summary.totalErrors} errors"); if (r.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(4);
        }

        public static void Generate()
        {
            Setup();
            HybridCLR.Editor.Commands.PrebuildCommand.GenerateAll();
            Debug.Log("ENA generate: done");
        }

        public static void Apk()
        {
            Setup();
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { "Assets/Scenes/Start.unity" }, locationPathName = "Builds/bbq.apk",
                target = BuildTarget.Android, options = BuildOptions.CompressWithLz4 });
            Debug.Log($"ENA apk: {r.summary.result}, {r.summary.totalSize >> 20} MB, {r.summary.totalErrors} errors");
            if (r.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(4);
        }
    }
}
