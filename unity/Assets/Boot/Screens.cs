using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace EnaPort
{
    // Leaves out full-screen work nobody sees; on a phone that is most of a frame. Nothing here may change the picture:
    //  - a camera copies its picture and its depth only if something it can draw reads that copy;
    //    and that thing is in its view (a check of its box against the view, so rather too often than too rarely);
    //  - a camera that draws into a picture of its own does so directly, without a second picture and a copy, while the two effects that need those (motion blur, CRT) rest;
    //  - the far sky: FarSky.cs;
    //  - motion blur and CRT, which do nothing most of the time, stay out of the list then; and depth nobody needs any more is thrown away instead of stored (Same);
    //  - the lantern passes run only for a camera that can see things on their layer, and only if there are any;
    //  - the level behind the black bars of a cutscene: Bars.cs;
    //  - what stands behind walls: Hide.cs;
    //  - the overlay camera rests while nothing on its layer is switched on (the game's own scripts then hide its picture too).
    // What exists is found by looking through everything loaded, prefabs and switched-off things included, after each level and every ten seconds. GPL-3.0-or-later.
    public static class Screens
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic; const float Every = 10;
        // our shaders that read the copies: tools/check-copies.sh compares this list with the shader files
        static readonly HashSet<string> s_Depth = new HashSet<string> { "Decal", "BloodOcean", "DepthFog", "ScrollingParticle", "Smoke", "Smoke3d", "OutworldLiquid", "OutworldSolid", "Mist", "MistShow" }, s_Picture = new HashSet<string> { "DoorVfx", "ScreenDizzy" };
        public static bool On = true; public static Action<string> Log;
        static int s_DepthLayers, s_PictureLayers, s_All; static float s_Next; static IEnumerator<bool> s_Look; static bool s_Loaded, s_LooseDepth; public static float Longest; static bool s_Hooked; static string s_Said = "";
        static readonly List<Renderer> s_Over = new List<Renderer>(); static readonly Dictionary<ScriptableRendererFeature, int> s_Lanterns = new Dictionary<ScriptableRendererFeature, int>();
        static readonly Dictionary<UniversalAdditionalCameraData, (CameraOverrideOption d, CameraOverrideOption c)> s_Was = new Dictionary<UniversalAdditionalCameraData, (CameraOverrideOption, CameraOverrideOption)>();
        static Camera s_Overlay; static bool s_Resting; internal static int LampLayers { get { int m = 0; foreach (var l in s_Lanterns) m |= l.Value; return m; } }

        public static void Start(Action<string> log)
        {
            if (s_Hooked) return; s_Hooked = true; Log = log; RenderPipelineManager.beginCameraRendering += Before; UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => { s_Next = 0; s_Look = null; s_Loaded = true; };
        }

        // what reads the copies, thing by thing; a prefab, a text or something unknown keeps the copy on for its whole layer
        static readonly List<Renderer> s_DepthThings = new List<Renderer>(), s_PictureThings = new List<Renderer>(); static int s_DepthAlways, s_PictureAlways, s_DepthHit, s_PictureHit; static readonly Plane[] s_View = new Plane[6];
        public static readonly List<(ScriptableRendererFeature theirs, FarSky ours)> Skies = new List<(ScriptableRendererFeature, FarSky)>(); public static string Back = "";      // tests: only this part as it was: sky, second (picture), picture (copy), far (sky in a picture of its own), order (depth copy before the sky), store (keep every depth), even (URP's own mix of store actions), all (things behind walls too)
        public static bool NoCopies; public static string Copies = "";      // NoCopies: for the picture test
        static bool InView(List<Renderer> all, int mask, ref int hit)      // the last one found is asked first
        {
            for (int n = all.Count, i = 0; i < n; i++)
            {
                int k = (hit + i) % n; var r = all[k]; if (r == null || (mask & 1 << r.gameObject.layer) == 0 || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy) continue;
                if (r is ParticleSystemRenderer || GeometryUtility.TestPlanesAABB(s_View, r.bounds)) { hit = k; return true; }      // a particle's box may be a frame late
            }
            return false;
        }

        public static void Again() => s_Next = 0;      // look now, not in ten seconds

        internal static (bool depth, bool picture) Reads(Material m)
        {
            if (m == null || m.shader == null) return (false, false); var n = m.shader.name; if (n.StartsWith("EnaPort/")) { n = n.Substring(8); return (s_Depth.Contains(n), s_Picture.Contains(n)); }
            return n.StartsWith("Universal Render Pipeline/Particles") ? (m.IsKeywordEnabled("_SOFTPARTICLES_ON") || m.IsKeywordEnabled("_FADING_ON"), m.IsKeywordEnabled("_DISTORTION_ON")) : (false, false);
        }

        // One look through everything loaded. Right after a level loads it runs in one go; later looks are cut into steps of a fraction of a millisecond.
        static IEnumerator<bool> Look()
        {
            int depth = 0, picture = 0, all = 0, n = 0; var seen = new List<Renderer>(); var used = new HashSet<Material>(); var mats = new List<Material>(); var reads = new Dictionary<Material, (bool, bool)>(); var deep = new List<Renderer>(); var shown = new List<Renderer>(); int deepAll = 0, shownAll = 0; var domes = new List<(Renderer, Material)>(); var clouds = new List<Renderer>(); var people = new List<Renderer>(); bool sky = false, odd = false; var skies = new HashSet<Material>();
            var overlay = Camera.allCameras.FirstOrDefault(c => c.name == "View Overlay Camera"); if (overlay == null && s_Overlay != null) overlay = s_Overlay; int over = overlay != null ? overlay.cullingMask : 0; bool texts = false, elsewhere = false; var dizzy = new List<Graphic>(); var hold = Camera.allCameras.FirstOrDefault(c => c.name == "View Model Camera"); int hands = hold != null ? hold.cullingMask : 1 << 31; var core = Type.GetType("JoelG.ENA4.PlayerCore, JoelG.ENA4"); var menus = new List<Renderer>(); bool menuPrefabs = false; const int menu = 1 << 5;      // the UI layer, the only one its camera draws
            void See(Material m, int bit) { if (m == null || !reads.TryGetValue(m, out var r)) return; used.Add(m); if (r.Item1) depth |= bit; if (r.Item2) picture |= bit; }
            var ms = Resources.FindObjectsOfTypeAll<Material>(); yield return true; foreach (var m in ms) { if (m != null) { var r = Reads(m); if (r.depth || r.picture) reads[m] = r; if (FarSky.Reads(m)) skies.Add(m); } if (++n % 32 == 0) yield return true; }
            var rs = Resources.FindObjectsOfTypeAll<Renderer>(); yield return true;
            foreach (var r in rs) { if (r != null) { int bit = 1 << r.gameObject.layer; all |= bit; if (bit == 1 << Outlines.Layer && r.gameObject.scene.IsValid()) people.Add(r); if ((bit & over) != 0) seen.Add(r); if ((bit & hands) != 0 && r.gameObject.scene.IsValid() && r.GetComponentInParent(core, true) == null) elsewhere = true; if ((bit & menu) != 0) { if (r.gameObject.scene.IsValid()) menus.Add(r); else menuPrefabs = true; }
                {
                    if (r is ParticleSystemRenderer && r.gameObject.scene.IsValid() && Mist.Is(r.sharedMaterial)) clouds.Add(r); r.GetSharedMaterials(mats); foreach (var m in mats) if (m != null && r.gameObject.scene.IsValid() && m.shader.name == "EnaPort/FauxSky") domes.Add((r, m)); bool dr = false, pr = false; foreach (var m in mats) { See(m, bit); if (m == null) continue; if (skies.Contains(m)) sky = true; if (reads.TryGetValue(m, out var k)) { dr |= k.Item1; pr |= k.Item2; } }
                    if ((bit & FarSky.Layers) != 0 && r.gameObject.scene.IsValid()) { odd |= dr | pr; foreach (var m in mats) odd |= Odd(m); }
                        bool here = r.gameObject.scene.IsValid() && (bit & FarSky.Layers) == 0; if (dr) { if (here) deep.Add(r); else deepAll |= bit; } if (pr) { if (here) shown.Add(r); else shownAll |= bit; }      // a prefab may be copied into the level at any moment
                } } if (++n % 32 == 0) yield return true; }
            var gs = Resources.FindObjectsOfTypeAll<Graphic>(); yield return true; foreach (var g in gs) { if (g != null) { int bit = 1 << g.gameObject.layer; texts |= (bit & over) != 0; elsewhere |= (bit & hands) != 0; if (g.material != null && reads.TryGetValue(g.material, out var d) && d.Item2 && Layers.IsDizzy(g, g.material)) { used.Add(g.material); dizzy.Add(g); } else if (reads.Count > 0) { See(g.material, bit); if (g.material != null && reads.TryGetValue(g.material, out var k)) { if (k.Item1) deepAll |= bit; if (k.Item2) shownAll |= bit; } } } if (++n % 32 == 0) yield return true; }
            // on nothing yet, so a script may put it anywhere. What reads the depth is fog, smoke and stains of the world: only cameras that draw to the screen keep that copy. What reads the picture may be a screen effect: everybody keeps it.
            var loose = reads.Keys.Where(m => m != null && !used.Contains(m) && !dizzy.Any(g => g != null && g.material != null && g.material.shader == m.shader && g.material.name == m.name)).ToList();      // the dizziness works on a copy of its material: the original stays behind unused
            s_LooseDepth = loose.Any(m => reads[m].Item1); if (loose.Any(m => reads[m].Item2)) picture = -1;
            if (picture == -1) shownAll = -1; s_DepthLayers = depth; s_PictureLayers = picture; s_All = all; s_DepthThings.Clear(); s_DepthThings.AddRange(deep); s_PictureThings.Clear(); s_PictureThings.AddRange(shown); s_DepthAlways = deepAll; s_PictureAlways = shownAll; FarSky.Things = (all & FarSky.Layers) != 0; FarSky.Readers = sky; FarSky.Odd = odd; s_Over.Clear(); s_Over.AddRange(seen); Mist.Found(clouds); Outlines.Found(people); s_Domes.Clear(); foreach (var g in domes.GroupBy(x => x.Item2)) s_Domes.Add((g.Key, g.Select(x => x.Item1).ToArray()));
            Layers.Dizzy.Clear(); Layers.Dizzy.AddRange(dizzy); Layers.HandsElsewhere = elsewhere; Layers.MenuThings.Clear(); Layers.MenuThings.AddRange(menus); Layers.MenuPrefabs = menuPrefabs;
            if (texts) { if (s_Resting && overlay != null) overlay.enabled = true; s_Resting = false; overlay = null; }      // text or pictures on the overlay's layer: leave that camera alone
            s_Overlay = overlay; s_Lanterns.Clear(); if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset rp) foreach (var f in ((ScriptableRendererData[])typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", Any).GetValue(rp)).SelectMany(d => d.rendererFeatures).Where(f => f != null && f.GetType().Name == "LanternLightingFeature").Distinct())
            { var set = f.GetType().GetField("settings", Any).GetValue(f); s_Lanterns[f] = (LayerMask)set.GetType().GetField("layerMask", Any).GetValue(set); }
            s_Idle.Clear(); if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset ra) s_Idle.AddRange(((ScriptableRendererData[])typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", Any).GetValue(ra)).SelectMany(d => d.rendererFeatures).Where(f => f != null && (f.GetType().Name == "MotionBlurFeature" || f.GetType().Name == "CRTRenderFeature")).Distinct());
            var said = $"screens: depth read on layers {depth:X}{(s_LooseDepth ? " and by the world" : "")}, picture on {picture:X}, lantern layers {string.Join(" ", s_Lanterns.Values.Select(v => $"{v:X}{((v & all) == 0 ? " empty" : "")}"))}, {seen.Count} things for the overlay camera; readers on nothing: {string.Join(", ", loose.Select(m => m.shader.name).Distinct())}; looked at {n}";
            if (said != s_Said) { s_Said = said; Log?.Invoke(said); }
        }

        // Skies painted on a dome: the game mixes them in as if see-through, first of all, so the chip works out every pixel of them, also behind walls and floors. While one is solid it is drawn last of the solid things and without mixing.
        static readonly List<(Material m, Renderer[] on)> s_Domes = new List<(Material, Renderer[])>(); static readonly Dictionary<Material, int> s_Queues = new Dictionary<Material, int>(); static readonly int s_Opacity = Shader.PropertyToID("_Opacity"), s_Src = Shader.PropertyToID("_SkySrc"), s_Dst = Shader.PropertyToID("_SkyDst"); public static int Solid;
        static void Domes()
        {
            int solid = 0;
            foreach (var (m, on) in s_Domes)
            {
                if (m == null || !m.HasProperty(s_Src)) continue; bool yes = On && Back != "domes" && (m.IsKeywordEnabled("_ALPHACLIP") || m.GetFloat(s_Opacity) >= 1); if (yes) foreach (var r in on) if (r != null && r.HasPropertyBlock()) { yes = false; break; }      // an animation may be fading it
                bool now = m.GetFloat(s_Src) == 1 && m.renderQueue == 2460; if (yes) solid++; if (yes == now) continue; if (!s_Queues.TryGetValue(m, out int queue)) { if (!yes) continue; s_Queues[m] = queue = m.renderQueue; } if (queue > 2460) continue; 
                m.SetFloat(s_Src, yes ? 1 : 5); m.SetFloat(s_Dst, yes ? 0 : 10); m.renderQueue = yes ? 2460 : queue;
            }
            Solid = solid;
        }

        // once a frame, after the game's scripts
        public static void Tick()
        {
            if (!s_Hooked) return; 
            if (s_Look == null && Time.unscaledTime >= s_Next) s_Look = Look();
            if (s_Look != null)
            {
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp(), last = t0, end = t0 + System.Diagnostics.Stopwatch.Frequency / 5000;      // 0.2 ms a frame
                bool more; do { more = s_Look.MoveNext(); long t = System.Diagnostics.Stopwatch.GetTimestamp(); if (!s_Loaded) Longest = Math.Max(Longest, (t - last) * 1000f / System.Diagnostics.Stopwatch.Frequency); last = t; } while (more && (s_Loaded || last < end));
                if (!more) { s_Look = null; s_Loaded = false; s_Next = Time.unscaledTime + Every; }
            }
            Domes(); Mist.Step = Back == "mist1" ? 1 : 4; Mist.Tick(On && Back != "mist" && Back != "domes"); foreach (var c in Camera.allCameras) { var t = c.targetTexture; if (t != null && t.depth == 0 && (c.name.StartsWith("View ") || c.name == "Interface Camera")) { t.Release(); t.depth = 32; t.Create(); } }      // these cameras now draw straight into their picture, which has no depth of its own
            if (s_Overlay == null) { s_Resting = false; return; }
            bool any = !On; for (int i = 0; !any && i < s_Over.Count; i++) { var r = s_Over[i]; any = r != null && r.enabled && r.gameObject.activeInHierarchy; }
            if (!any && s_Overlay.enabled) { s_Overlay.enabled = false; s_Resting = true; } else if (any && s_Resting) { s_Overlay.enabled = true; s_Resting = false; }
        }

        // the two effects that work on a camera's second picture; the game asks the same before it draws them
        static readonly FieldInfo s_Between = typeof(UniversalRenderer).GetField("m_IntermediateTextureMode", Any); static readonly Dictionary<UniversalRenderer, object> s_Usual = new Dictionary<UniversalRenderer, object>(); static Func<bool> s_Blur; static PropertyInfo s_Crt; static bool s_Asked, s_AlwaysBlur;
        static bool Effects()
        {
            if (!s_Asked)
            {
                s_Asked = true; s_AlwaysBlur = true; const string N = "JoelG.ENA4.Rendering."; var x = Type.GetType(N + "MotionBlurFeature, JoelG.ENA4", true); s_Crt = Crt(x.Assembly); s_Blur = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), x.Assembly.GetType(N + "MotionBlurState", true).GetProperty("IsActive").GetGetMethod());
                var force = x.GetField("forceActive", Any); s_AlwaysBlur = Resources.FindObjectsOfTypeAll(x).Any(o => (bool)force.GetValue(o));
            }
            return s_AlwaysBlur || s_Blur() || (float)s_Crt.GetValue(null) > .001f;
        }
        static PropertyInfo Crt(Assembly a) => a.GetTypes().First(t => t.Name == "CRTController").GetProperty("Strength");

        // Draws in another place than its depth says, or uses the stencil: not to be mixed with the level's own things (FarSky.Straight)
        static readonly HashSet<string> s_Odd = new HashSet<string> { "EnaPort/SpriteOnTop", "EnaPort/Decal", "EnaPort/HoleCutout", "EnaPort/HoleInside", "EnaPort/HoleMask", "EnaPort/PlainCubeSky", "EnaPort/CameraSky" };
        internal static bool Odd(Material m)
        {
            if (m == null || m.shader == null) return false; float P(string n) => m.HasProperty(n) ? m.GetFloat(n) : 0; float test = P("_ZTest"), comp = P("_StencilComp"); return s_Odd.Contains(m.shader.name) || test != 0 && test != 4 || comp != 0 && comp != 8 || P("_StencilPass") != 0 || P("_StencilRef") >= 128;
        }

        // URP sets the 3D picture as target again whenever a step ASKS for another store action than the one before (ScriptableRenderer.cs 1237), also while it stores everything anyway: its own solid and see-through steps ask for "don't keep
        // the depth", all others for "keep". Each time may be a whole picture out and in again. And as soon as any extra pass exists "Auto" keeps the depth after every step (932). So before the first step, ask for the same everywhere:
        // keep the depth up to the last stop (a copy, the mist), throw it away after that. Unknown steps, the lantern, motion blur and CRT change the target themselves: then URP decides. Edge smoothing: left as URP does it.
        static readonly List<ScriptableRendererFeature> s_Idle = new List<ScriptableRendererFeature>(); public static string Depths = ""; static readonly Same s_Same = new Same();
        sealed class Same : ScriptableRenderPass
        {
            static readonly FieldInfo s_Queue = typeof(ScriptableRenderer).GetField("m_ActiveRenderPassQueue", Any), s_Obey = typeof(ScriptableRenderer).GetField("m_UseOptimizedStoreActions", Any | BindingFlags.Static);
            static readonly HashSet<string> s_Known = new HashSet<string> { "Same", "Bars", "After", "MainLightShadowCasterPass", "AdditionalLightsShadowCasterPass", "ColorGradingLutPass", "DrawObjectsPass", "RenderObjectsPass", "DrawSkyboxPass", "TransparentSettingsPass", "InvokeOnRenderObjectCallbackPass", "PostProcessPass", "FinalBlitPass" }, s_Stops = new HashSet<string> { "CopyDepthPass", "CopyColorPass", "Stop" };
            public bool Busy; public Same() { renderPassEvent = RenderPassEvent.BeforeRendering; }      // so early that URP sets no target for it (1186)
            public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData data)
            {
                if (s_Queue == null || s_Obey == null) return; var all = (List<ScriptableRenderPass>)s_Queue.GetValue(data.cameraData.renderer); bool usual = !On || Back == "even" || data.cameraData.cameraTargetDescriptor.msaaSamples > 1, stop = false, foreign = Busy, keep = usual || Busy || Back == "store";
                foreach (var p in all)
                {
                    var t = p.GetType(); if (s_Stops.Contains(t.Name) || t.DeclaringType == typeof(Mist) && t.Name == "Pass") { stop = true; if (p.renderPassEvent > RenderPassEvent.BeforeRenderingTransparents) keep = true; }
                    else if (t.DeclaringType != typeof(FarSky) && !s_Known.Contains(t.Name)) keep = foreign = true;
                }
                // A step that changes the target itself may leave the picture without its depth. URP only sets both again if the next step asks for something else, so let its own steps ask as they always do (LostVillage: things under the sand showed through it).
                if (foreign && Back != "lamps") usual = true;
                foreach (var p in all)
                {
                    if (usual && p.GetType() == typeof(UnityEngine.Rendering.Universal.Internal.DrawObjectsPass)) continue;      // URP has just told these what it wants
                    p.ConfigureDepthStoreAction(keep || stop && p.renderPassEvent < RenderPassEvent.BeforeRenderingTransparents ? RenderBufferStoreAction.Store : RenderBufferStoreAction.DontCare);
                }
                if (!keep) s_Obey.SetValue(null, true); if (data.cameraData.targetTexture == null) Depths = usual ? "as URP does" : keep ? "kept" : stop ? "thrown away after the last copy" : "thrown away";
            }
            public override void Execute(ScriptableRenderContext context, ref RenderingData data) { }
        }

        static void Before(ScriptableRenderContext context, Camera cam)
        {
            bool busy = !On || Effects(), lamps = false; foreach (var f in s_Idle) if (f != null && f.isActive != busy) f.SetActive(busy);
            Mist.Before(cam); Outlines.Before(cam, Outlines.On && Back != "lines"); foreach (var l in s_Lanterns) if (l.Key != null) { bool lit = !On || (cam.cullingMask & l.Value & s_All) != 0; l.Key.SetActive(lit); lamps |= lit; }
            if (cam.cameraType != CameraType.Game || !cam.TryGetComponent<UniversalAdditionalCameraData>(out var a)) return;
            if (!s_Was.TryGetValue(a, out var was)) s_Was[a] = was = (a.requiresDepthOption, a.requiresColorOption);
            foreach (var (theirs, ours) in Skies) if (theirs != null) { theirs.SetActive(!On || Back == "sky"); ours.SetActive(On && Back != "sky"); }
            if (a.scriptableRenderer is UniversalRenderer u) { if (!s_Usual.TryGetValue(u, out var usual)) s_Usual[u] = usual = s_Between.GetValue(u); s_Between.SetValue(u, On && Back != "second" && cam.targetTexture != null && cam.targetTexture.depth != 0 && !a.renderPostProcessing && !Effects() ? IntermediateTextureMode.Auto : usual); }
            if (a.scriptableRenderer != null) { s_Same.Busy = busy || lamps; a.scriptableRenderer.EnqueuePass(s_Same); }
            if (cam.targetTexture == null && a.renderType == CameraRenderType.Base) { Bars.Hidden = 0; if (On && Back != "bars" && !Effects() && a.scriptableRenderer != null) Bars.Before(cam, a.scriptableRenderer); }
            int mask = cam.cullingMask, all = cam.clearFlags == CameraClearFlags.Skybox ? mask | FarSky.Layers : mask; bool loose = s_LooseDepth || Back == "lamps" || Back == "loose", depth = (mask & s_DepthLayers) != 0 || loose && cam.targetTexture == null, picture = (mask & s_PictureLayers) != 0;
            if (On && (depth || picture))
            {
                GeometryUtility.CalculateFrustumPlanes(cam, s_View);
                depth = depth && !NoCopies && (loose || (all & s_DepthAlways) != 0 || InView(s_DepthThings, mask, ref s_DepthHit)); picture = picture && !NoCopies && ((all & s_PictureAlways) != 0 || InView(s_PictureThings, mask, ref s_PictureHit));
            }
            if (On && Layers.DizzyNow && cam.targetTexture == null) picture = true;      // drawn after all cameras, so only the last one's copy counts
            if (cam.targetTexture == null) Copies = (depth ? "depth" : "") + (picture ? " picture" : "");
            a.requiresDepthOption = On && !depth ? CameraOverrideOption.Off : was.d; a.requiresColorOption = On && !picture && Back != "picture" ? CameraOverrideOption.Off : was.c;
        }
    }
}
