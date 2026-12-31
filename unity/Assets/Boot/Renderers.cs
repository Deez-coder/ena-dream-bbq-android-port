using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace EnaPort
{
    // The game draws with four renderers (main, silhouettes, hands, overlay), and the main one has extra passes: far sky, outlines, lantern, pixel effect and so on.
    // Its renderer objects point at Unity's PC shaders, so each one is rebuilt from ours (which has the right shaders for this device) with the game's layers and passes, read from the player's copy.
    // GPL-3.0-or-later.
    public static class Renderers
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly string[] s_Same = { "m_OpaqueLayerMask", "m_TransparentLayerMask", "m_DefaultStencilState", "m_ShadowTransparentReceive", "m_IntermediateTextureMode" };
        static FieldInfo List => typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", Any);

        public static string Use(Func<string, UnityEngine.Object> load)
        {
            var mine = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; if (mine == null) return "FAIL renderers: no pipeline of our own";
            var made = new Dictionary<ScriptableRendererData, ScriptableRendererData>(); var said = new List<string>(); var basis = ((ScriptableRendererData[])List.GetValue(mine))[0]; int now = QualitySettings.GetQualityLevel();
            for (int q = 0; q < QualitySettings.names.Length; q++)
            {
                var theirs = load("pipeline/" + QualitySettings.names[q].ToLowerInvariant()) as UniversalRenderPipelineAsset; if (theirs == null) { said.Add("no pipeline for " + QualitySettings.names[q]); continue; }
                var list = ((ScriptableRendererData[])List.GetValue(theirs)).Select(d => { if (!made.TryGetValue(d, out var m)) made[d] = m = Make(basis, d, said); return m; }).ToArray();
                said.Add($"{theirs.name}: 3D at {theirs.renderScale}, edge smoothing {theirs.msaaSampleCount}, shadows to {theirs.shadowDistance} m, map {theirs.mainLightShadowmapResolution}, {theirs.shadowCascadeCount} cascades, hdr {theirs.supportsHDR}"); var rp = UnityEngine.Object.Instantiate(mine); rp.name = theirs.name; List.SetValue(rp, list); QualitySettings.SetQualityLevel(q, false); QualitySettings.renderPipeline = rp;
            }
            QualitySettings.SetQualityLevel(now, false); return string.Join("; ", said);
        }

        // test line "off <s> <part of a name,...>": switches those extra passes off and all others on, to see what each one costs
        public static string Off(string names)
        {
            var off = names.ToLowerInvariant().Split(','); var said = new List<string>(); if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset rp)) return "no pipeline";
            foreach (var x in ((ScriptableRendererData[])List.GetValue(rp)).SelectMany(d => d.rendererFeatures).Where(x => x != null).Distinct()) { x.SetActive(!off.Any(o => x.name.Replace(' ', '_').ToLowerInvariant().Contains(o))); said.Add(x.name + (x.isActive ? " on" : " off")); }
            return string.Join(", ", said);
        }

        static ScriptableRendererData Make(ScriptableRendererData basis, ScriptableRendererData theirs, List<string> said)
        {
            var d = (UniversalRendererData)UnityEngine.Object.Instantiate(basis); d.name = theirs.name; foreach (var n in s_Same) { var f = typeof(UniversalRendererData).GetField(n, Any); f.SetValue(d, f.GetValue(theirs)); }
            if (((UniversalRendererData)theirs).postProcessData == null) d.postProcessData = null;
            d.rendererFeatures.Clear(); var told = new List<string>();
            bool lines = false; foreach (var x in theirs.rendererFeatures) { lines |= x != null && x.isActive && x.GetType().Name == "OutlineFeature"; string why = x == null ? "missing" : !x.isActive ? "off" : Lacks(x, 0); if (why == null) d.rendererFeatures.Add(x); if (why == null && x.GetType().Name == "CustomSkyboxFeature") { x.SetActive(false); var f = FarSky.Like(x); d.rendererFeatures.Add(f); Screens.Skies.Add((x, f)); } told.Add((x == null ? "?" : x.name) + (why == null ? "" : " (left out: " + why + ")")); }
            d.rendererFeatures.Add(Mist.New()); if (lines) d.rendererFeatures.Add(Outlines.New()); said.Add($"{d.name}: {(told.Count == 0 ? "no extra passes" : string.Join(", ", told))}"); return d;
        }

        // a full-screen pass with a shader we do not have yet would paint the whole picture black, so such a pass stays out
        static string Lacks(object x, int deep)
        {
            if (x.GetType().Name == "OutlineFeature") return "ours instead";
            if (x.GetType().Name == "ShinySSRR") return "screen-space reflections, not rebuilt yet";      // finds its shader by name, so the check below cannot see that it is missing
            foreach (var f in x.GetType().GetFields(Any))
            {
                var v = f.GetValue(x); var s = v as Shader; if (v is Material m && m != null) s = m.shader;
                if (s != null && (s.name == "EnaPort/Nothing" || !s.isSupported)) return "no shader for " + f.Name;
                if (deep < 2 && v != null && !(v is Material) && (f.FieldType.Assembly == x.GetType().Assembly) && !f.FieldType.IsValueType && f.FieldType.IsClass && !(v is string) && (!(v is UnityEngine.Object o) || o != null)) { var w = Lacks(v, deep + 1); if (w != null) return w; }
            }
            return null;
        }
    }
}
