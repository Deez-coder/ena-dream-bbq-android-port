using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace EnaPort
{
    // The mist over the Hub's blood sea is 1024 smoke puffs, 11 to 31 m wide and hardly visible each, dozens on top of each other: half of the graphics chip's time there (measured on an Adreno 750, 2026-12-28).
    // It is soft anyway, so its puffs are drawn into a picture with a sixteenth of the pixels, and that is laid over the level at the place in the order where the puffs were. GPL-3.0-or-later.
    public sealed class Mist : ScriptableRendererFeature
    {
        static readonly HashSet<string> s_Names = new HashSet<string> { "m_sp_Smoke_Hub" };      // the materials of such clouds
        public static int Step = 4; public static string Last = "";      // Last: for the log
        static readonly int s_Small = Shader.PropertyToID("_EnaMist"), s_StepId = Shader.PropertyToID("_EnaMistStep"), s_On = Shader.PropertyToID("_EnaMistOn"), s_Size = Shader.PropertyToID("_EnaMistSize");
        static readonly List<Renderer> s_Clouds = new List<Renderer>(); static readonly Dictionary<Material, (Shader shader, string[] words, int queue)> s_Was = new Dictionary<Material, (Shader, string[], int)>(); static Shader s_Puffs, s_Show; static MeshRenderer s_Sheet; static readonly Plane[] s_View = new Plane[6]; static bool s_Now; Pass m_Pass; After m_After;

        public static Mist New() { var f = CreateInstance<Mist>(); f.name = "EnaPort mist"; f.Create(); return f; }
        public override void Create() { m_Pass = new Pass { renderPassEvent = RenderPassEvent.BeforeRenderingTransparents }; m_After = new After { renderPassEvent = RenderPassEvent.BeforeRenderingTransparents }; }

        // from Screens.Look: every renderer in the level with such a material
        public static bool Is(Material m) => m != null && s_Names.Contains(m.name) && (m.shader == s_Puffs || m.shader.name == "Universal Render Pipeline/Particles/Unlit");
        public static void Found(List<Renderer> clouds) { s_Clouds.Clear(); s_Clouds.AddRange(clouds); }

        // once a frame: the materials get the small picture's shader, or their own back
        public static void Tick(bool on)
        {
            if (s_Puffs == null) { foreach (var s in Resources.FindObjectsOfTypeAll<Shader>()) if (s.name == "EnaPort/Mist") s_Puffs = s; else if (s.name == "EnaPort/MistShow") s_Show = s; if (s_Puffs == null) return; }
            on = on && s_Show != null && SystemInfo.IsFormatSupported(GraphicsFormat.R16G16B16A16_SFloat, FormatUsage.Blend);
            foreach (var c in s_Clouds)
            {
                var m = c == null ? null : c.sharedMaterial; if (m == null) continue;
                if (on && m.shader != s_Puffs) { s_Was[m] = (m.shader, m.shaderKeywords, m.renderQueue); m.shader = s_Puffs; m.renderQueue = s_Was[m].queue; }
                else if (!on && m.shader == s_Puffs && s_Was.TryGetValue(m, out var was)) { m.shader = was.shader; m.shaderKeywords = was.words; m.renderQueue = was.queue; }
            }
            if (on && s_Sheet == null && s_Clouds.Count > 0)
            {
                var mesh = new Mesh { name = "EnaPort mist", vertices = new[] { new Vector3(-1, -1), new Vector3(-1, 3), new Vector3(3, -1) }, triangles = new[] { 0, 1, 2 } }; mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000);
                var o = new GameObject("EnaPort mist") { hideFlags = HideFlags.DontSave }; DontDestroyOnLoad(o); o.AddComponent<MeshFilter>().sharedMesh = mesh; s_Sheet = o.AddComponent<MeshRenderer>(); s_Sheet.sharedMaterial = new Material(s_Show); s_Sheet.shadowCastingMode = ShadowCastingMode.Off; s_Sheet.enabled = false;
            }
            s_Now = on;
        }

        // before each camera culls: does it see such a cloud?
        static bool s_Seen;
        public static void Before(Camera cam)
        {
            s_Seen = false; Shader.SetGlobalFloat(s_On, 0); if (s_Sheet == null) return;
            if (s_Now && s_Clouds.Count > 0 && cam.cameraType == CameraType.Game)
            {
                GeometryUtility.CalculateFrustumPlanes(cam, s_View);
                foreach (var c in s_Clouds) if (c != null && c.enabled && c.gameObject.activeInHierarchy && (cam.cullingMask & 1 << c.gameObject.layer) != 0 && c.sharedMaterial != null && c.sharedMaterial.shader == s_Puffs && GeometryUtility.TestPlanesAABB(s_View, c.bounds))
                { s_Seen = true; s_Sheet.gameObject.layer = c.gameObject.layer; s_Sheet.transform.position = c.bounds.center; s_Sheet.sharedMaterial.renderQueue = c.sharedMaterial.renderQueue; s_Sheet.sortingLayerID = c.sortingLayerID; s_Sheet.sortingOrder = c.sortingOrder; break; }
            }
            s_Sheet.enabled = s_Seen; if (cam.targetTexture == null) Last = s_Seen ? "small" : "none";
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data) 
        {
            // URP copies the depth between the solid things and the sky, and we stop once more for the mist: twice the whole picture out and in again. A pass that says "I read the depth, before the see-through things" moves the copy
            // behind the sky, so one stop is enough. Nothing between those two places reads the depth. Test line: "screens <s> order".
            bool late = data.cameraData.requiresDepthTexture && Screens.On && Screens.Back != "order"; m_Pass.Reads(late); m_After.Reads(late); if (s_Seen) renderer.EnqueuePass(m_Pass); else if (late) renderer.EnqueuePass(m_After);
        }
        sealed class After : ScriptableRenderPass { public void Reads(bool depth) => ConfigureInput(depth ? ScriptableRenderPassInput.Depth : ScriptableRenderPassInput.None); public override void Execute(ScriptableRenderContext context, ref RenderingData data) { } }

        sealed class Pass : ScriptableRenderPass
        {
            static readonly ShaderTagId s_Tag = new ShaderTagId("EnaMist"); int m_W, m_H; public void Reads(bool depth) => ConfigureInput(depth ? ScriptableRenderPassInput.Depth : ScriptableRenderPassInput.None);
            public override void Configure(CommandBuffer cmd, RenderTextureDescriptor size)
            {
                m_W = (size.width + Step - 1) / Step; m_H = (size.height + Step - 1) / Step; cmd.GetTemporaryRT(s_Small, m_W, m_H, 0, FilterMode.Point, GraphicsFormat.R16G16B16A16_SFloat); ConfigureTarget(s_Small); ConfigureClear(ClearFlag.Color, new Color(0, 0, 0, 1));
            }
            public override void Execute(ScriptableRenderContext context, ref RenderingData data)
            {
                var cmd = CommandBufferPool.Get("EnaPort mist"); cmd.SetGlobalFloat(s_StepId, Step); cmd.SetGlobalVector(s_Size, new Vector4(m_W, m_H)); context.ExecuteCommandBuffer(cmd); cmd.Clear();
                var draw = CreateDrawingSettings(s_Tag, ref data, SortingCriteria.CommonTransparent); var only = new FilteringSettings(RenderQueueRange.all, data.cameraData.camera.cullingMask); context.DrawRenderers(data.cullResults, ref draw, ref only);
                cmd.SetGlobalTexture(s_Small, s_Small); cmd.SetGlobalFloat(s_On, 1); context.ExecuteCommandBuffer(cmd); CommandBufferPool.Release(cmd);
            }
            public override void OnCameraCleanup(CommandBuffer cmd) => cmd.ReleaseTemporaryRT(s_Small);
        }
    }
}
