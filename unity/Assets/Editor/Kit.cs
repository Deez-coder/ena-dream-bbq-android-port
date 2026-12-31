// The parts of the converted data only the Unity editor can make: our shaders and empty templates. None contain game content. GPL-3.0-or-later.
//   -executeMethod EnaPort.Kit.Build -keywords <txt from "ena-convert keywords"> -scenes <name,name> -out <dir>     (for the platform given with -buildTarget)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace EnaPort
{
    public static class Kit
    {
        static string Arg(string n) { var a = Environment.GetCommandLineArgs(); return a[Array.IndexOf(a, n) + 1]; }

        // game shader -> ours. A shader missing here and unknown to Unity is mapped to one that draws nothing, and listed.
        static readonly Dictionary<string, string> s_Ours = new Dictionary<string, string> {
            ["Unlit/CustomUnlitMaster"] = "Master", ["Unlit/[Obsolete] HDR_Color"] = "HdrColor", ["Unlit/[Obsolete]_VertexMultiplied"] = "VertexMultiplied",
            ["Skybox/FauxSkybox_point"] = "FauxSky", ["Skybox/FauxSkybox"] = "PlainCubeSky", ["Shader Graphs/GradientSky"] = "GradientSky", ["Shader Graphs/SimpleCel"] = "Cel",
            ["Shader Graphs/GodRay"] = "GodRay", ["Shader Graphs/Depth Fog"] = "DepthFog", ["Shader Graphs/Smoke"] = "Smoke",
            ["Shader Graphs/SimpleCel_Transparent"] = "Glass", ["Shader Graphs/Unlit_ReflectionMapping"] = "Mirror", ["Shader Graphs/lines_theodora"] = "Lines",
            ["UI/Additive"] = "UiAdditive", ["UI/AnimatedUI"] = "UiAnimated", ["UI/ColorSpaceCorrectedAlpha"] = "UiLinearAlpha", ["UI/GammaPostProcessed"] = "UiGamma", ["UI/HSVImage"] = "UiHsv",
            ["UI/InvertCamera"] = "UiInvert", ["UI/Menu_Scrolling_Tiles"] = "UiTiles", ["UI/UI_Halftone"] = "UiHalftone", ["Sprites/VHS"] = "VHS",
            ["Shader Graphs/HumanBoard"] = "HumanBoard", ["Shader Graphs/NeonScroller"] = "NeonScroller", ["Shader Graphs/Ground"] = "Ground", ["Shader Graphs/GroundLit_AdditivePass"] = "GroundLight", ["Unlit/TilingTriplanarTexture"] = "Triplanar",
            ["ScreenEffects/Effect_BBQ"] = "ScreenBBQ", ["ScreenEffects/Nightmare Effect"] = "ScreenNightmare", ["PostEffects/RadialLighting"] = "RadialLight", ["Hidden/blit_crt"] = "BlitCrt", ["Hidden/blit_motionblur"] = "BlitMotion",
            ["Unlit/Hub/NeonWall"] = "NeonWall", ["Stencil/Stencil_Cutout"] = "HoleCutout", ["Stencil/Stencil_Inside"] = "HoleInside", ["Stencil/Stencil_View"] = "HoleMask", ["Skybox/CustomSkybox"] = "CameraSky", ["Unlit/Smoke3d"] = "Smoke3d", ["Unlit/Unlit_Reflective"] = "Reflective",
            ["Shader Graphs/Unlit_Reflective"] = "Tinted", ["Shader Graphs/sellerSmoke"] = "SellerSmoke", ["Shader Graphs/Door3_VFX"] = "DoorVfx", ["Shader Graphs/FauxSkybox"] = "CubeSky", ["Shader Graphs/ColoredDisplacement"] = "Wobble", ["Shader Graphs/BloodOcean"] = "BloodOcean", ["RayMarching/AmoebaGuy"] = "Goo",
            // 2026-12-27: these checked only by calculation (same inputs as the game's programs), not yet by pictures
            ["Shader Graphs/OutworldLiquid"] = "OutworldLiquid", ["Shader Graphs/OutworldSolid"] = "OutworldSolid", ["Shader Graphs/OutworldViewModel"] = "OutworldViewModel", ["Skybox/skybox_point"] = "PointSky",
            ["Shader Graphs/CoralGraph"] = "Coral", ["Shader Graphs/Crystal_USBright"] = "Crystal", ["Shader Graphs/Lantern_Visual"] = "LanternWall", ["Shader Graphs/Pulsating"] = "Pulsating",
            ["Shader Graphs/SimplePulsating"] = "SimplePulsating", ["Shader Graphs/ScrollingParticle"] = "ScrollingParticle", ["Shader Graphs/SplashEffect"] = "Splash", ["Shader Graphs/Unlit_Dithered"] = "Dithered",
            ["Unlit/CensorBar"] = "CensorBar", ["Unlit/Special/Decal"] = "Decal", ["Unlit/Unlit Recieve Shadows"] = "ShadowedUnlit", ["Unlit/iridescent"] = "GlassShards",
            ["Sprites/Default_ZForce"] = "SpriteOnTop", ["Sprites/Mask"] = "SpriteMask", ["ScreenEffects/BlurEffect"] = "ScreenBlur", ["ScreenEffects/DizzyEffect"] = "ScreenDizzy", ["ScreenEffects/OOBScreenEffect"] = "ScreenOutside",
            ["Unlit/EditorTrigger"] = "Nothing" };      // marker boxes, which the game hides itself (HideDebugTrigger)

        // Which shader versions get built depends on this asset, so it carries the values of the game's own "UniversalRP-HighQuality".
        public static void Pipeline()
        {
            const string dir = "Assets/Settings"; Directory.CreateDirectory(dir);
            var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(dir + "/Renderer.asset");
            if (rd == null)
            {
                rd = ScriptableObject.CreateInstance<UniversalRendererData>(); AssetDatabase.CreateAsset(rd, dir + "/Renderer.asset"); ResourceReloader.ReloadAllNullIn(rd, UniversalRenderPipelineAsset.packagePath);
                rd.postProcessData = (PostProcessData)typeof(PostProcessData).GetMethod("GetDefaultPostProcessData", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null); EditorUtility.SetDirty(rd);
            }
            var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(dir + "/Pipeline.asset");
            if (rp == null) { rp = UniversalRenderPipelineAsset.Create(rd); AssetDatabase.CreateAsset(rp, dir + "/Pipeline.asset"); }
            var o = new SerializedObject(rp); void B(string n, bool v) => o.FindProperty(n).boolValue = v; void I(string n, int v) => o.FindProperty(n).intValue = v;
            B("m_RequireDepthTexture", true); B("m_RequireOpaqueTexture", true); B("m_SupportsHDR", true); I("m_MSAA", 1); B("m_MainLightShadowsSupported", true); I("m_MainLightShadowmapResolution", 1024);
            I("m_AdditionalLightsRenderingMode", 0); B("m_AdditionalLightShadowsSupported", false); I("m_ShadowCascadeCount", 2); o.FindProperty("m_ShadowDistance").floatValue = 50; B("m_SoftShadowsSupported", true);
            B("m_MixedLightingSupported", false); I("m_ColorGradingMode", 1); I("m_ColorGradingLutSize", 16); o.ApplyModifiedPropertiesWithoutUndo();
            GraphicsSettings.renderPipelineAsset = rp;
            var q = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]); var l = q.FindProperty("m_QualitySettings");
            for (int i = 0; i < l.arraySize; i++) l.GetArrayElementAtIndex(i).FindPropertyRelative("customRenderPipeline").objectReferenceValue = rp; q.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        public static void Build()
        {
            string dir = Arg("-out"); Directory.CreateDirectory(dir); Directory.CreateDirectory("Temp/kit"); PlayerSettings.colorSpace = ColorSpace.Linear; Pipeline();
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false); PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 });
            AssetDatabase.DeleteAsset("Assets/Generated"); Directory.CreateDirectory("Assets/Generated/Scenes"); AssetDatabase.Refresh();
            var map = new SortedDictionary<string, string>(StringComparer.Ordinal); var mats = new List<string>(); var words = new List<string[]>(); int n = 0;
            foreach (var line in File.ReadAllLines(Arg("-keywords")).Append("EnaPort/Nothing\t").Append("EnaPort/Mist\t").Append("EnaPort/MistShow\t").Append("EnaPort/FarMark\t").Append("EnaPort/Outline\t"))
            {
                var p = line.Split('\t'); var to = s_Ours.TryGetValue(p[0], out var own) ? "EnaPort/" + own : p[0]; var s = Shader.Find(to);
                if (s == null) { to = "EnaPort/Nothing"; s = Shader.Find(to); Debug.Log("ENA kit: nothing yet for " + p[0]); }
                if (ShaderUtil.ShaderHasError(s)) Debug.LogError("ENA kit: error in " + to);
                map[p[0]] = to; string f = $"Assets/Generated/{n++}.mat"; words.Add(p[1].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)); AssetDatabase.CreateAsset(new Material(s) { shaderKeywords = words.Last() }, f); mats.Add(f);
            }
            // URP clears the keywords of new materials with its own shaders when they are imported, so set them again and make sure they stayed: a lost keyword means a missing shader version, without any error
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            for (int i = 0; i < mats.Count; i++) { var m = AssetDatabase.LoadAssetAtPath<Material>(mats[i]); m.shaderKeywords = words[i]; EditorUtility.SetDirty(m); }
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            for (int i = 0; i < mats.Count; i++)
            {
                AssetDatabase.ImportAsset(mats[i], ImportAssetOptions.ForceUpdate); var m = AssetDatabase.LoadAssetAtPath<Material>(mats[i]); var lost = words[i].Where(w => m.shader.keywordSpace.keywordNames.Contains(w) && !m.IsKeywordEnabled(w)).ToArray();
                if (lost.Length > 0) { Debug.LogError($"ENA kit: Shader error in 'EnaPort' set-up {m.shader.name}: lost {string.Join(" ", lost)}"); EditorApplication.Exit(1); return; }
            }
            var scenes = Arg("-scenes").Split(',');
            foreach (var x in scenes) EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single), $"Assets/Generated/Scenes/{x}.unity");
            File.WriteAllText("Assets/Generated/data.txt", "data"); AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            var builds = scenes.Select(x => new AssetBundleBuild { assetBundleName = "template-" + x.ToLower(), assetNames = new[] { $"Assets/Generated/Scenes/{x}.unity" } })
                .Append(new AssetBundleBuild { assetBundleName = "template-data", assetNames = new[] { "Assets/Generated/data.txt" } })
                .Append(new AssetBundleBuild { assetBundleName = "shaders", assetNames = mats.ToArray() }).ToArray();
            // Unity leaves the shaders on its "always included" list out of bundles; the converted materials need them there, so the list is empty during this build
            var gs = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]); var always = gs.FindProperty("m_AlwaysIncludedShaders"); var kept = Enumerable.Range(0, always.arraySize).Select(i => always.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
            always.arraySize = 0;
            // the template scenes have no fog, so Unity would drop every fog version of the shaders (Core has fog); keep the one kind the game uses
            gs.FindProperty("m_FogStripping").intValue = 1; gs.FindProperty("m_FogKeepLinear").boolValue = false; gs.FindProperty("m_FogKeepExp").boolValue = false; gs.FindProperty("m_FogKeepExp2").boolValue = true; gs.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.SaveAssets();
            var r = BuildPipeline.BuildAssetBundles("Temp/kit", builds, BuildAssetBundleOptions.UncompressedAssetBundle | BuildAssetBundleOptions.ForceRebuildAssetBundle, EditorUserBuildSettings.activeBuildTarget);
            always.arraySize = kept.Length; for (int i = 0; i < kept.Length; i++) always.GetArrayElementAtIndex(i).objectReferenceValue = kept[i]; gs.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.SaveAssets();
            if (r == null) { EditorApplication.Exit(1); return; }
            foreach (var b in r.GetAllAssetBundles()) File.Copy("Temp/kit/" + b, Path.Combine(dir, b), true);
            File.WriteAllLines(Path.Combine(dir, "shaders.txt"), map.Select(x => x.Key + "\t" + x.Value)); AssetDatabase.DeleteAsset("Assets/Generated");
            Debug.Log($"ENA kit: {mats.Count} material set-ups, {new FileInfo(Path.Combine(dir, "shaders")).Length / 1024} KB of shaders");
        }
    }
}
