using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace EnaPort
{
    // The game draws a soft black line, 12 pixels wide, around everything on layer 29: the tiny people of Lost Village, Rainbow Road and one in Uncanny Streets Bright. Its package fills and blurs two pictures of the whole
    // screen each frame, also with nobody there. Ours does nothing at all until one is seen, works at half size, and only in the part of the screen where they are. GPL-3.0-or-later.
    public sealed class Outlines : ScriptableRendererFeature
    {
        public const int Layer = 29; const float Wide = 12, Strength = 1.6f; const int Step = 2;      // the game's own values; the width is meant for a picture 1080 high
        public static string Last = "none"; public static bool On = true;      // for the log; the player's switch (launcher, "Graphics", Speed.cs)
        static readonly List<Renderer> s_People = new List<Renderer>(); static readonly Plane[] s_View = new Plane[6]; static bool s_Seen; static Vector4 s_Box; static Shader s_Shader; static Material s_Mat;
        static readonly int s_Shape = Shader.PropertyToID("_EnaLineShape"), s_Half = Shader.PropertyToID("_EnaLineHalf"), s_Soft = Shader.PropertyToID("_EnaLineSoft"), s_BoxId = Shader.PropertyToID("_EnaLineBox"), s_Size = Shader.PropertyToID("_EnaLineSize"), s_StepId = Shader.PropertyToID("_EnaLineStep"), s_WideId = Shader.PropertyToID("_EnaLineWide"), s_StrengthId = Shader.PropertyToID("_EnaLineStrength");
        Small m_Small; Show m_Show;

        public static Outlines New() { var f = CreateInstance<Outlines>(); f.name = "EnaPort outlines"; f.Create(); return f; }
        public override void Create() { m_Small = new Small { renderPassEvent = RenderPassEvent.BeforeRenderingTransparents }; m_Show = new Show { renderPassEvent = RenderPassEvent.BeforeRenderingTransparents }; }
        public static int Known => s_People.Count; public static void Found(List<Renderer> people) { s_People.Clear(); s_People.AddRange(people); }      // from Screens.Look

        // before each camera culls: does it see one, and where on the screen?
        public static void Before(Camera cam, bool on)
        {
            s_Seen = false; if (!on || s_People.Count == 0 || cam.cameraType != CameraType.Game || (cam.cullingMask & 1 << Layer) == 0) { if (cam.targetTexture == null) Last = "none"; return; }
            float l = 1, b = 1, r = -1, t = -1; int n = 0; bool planes = false; var to = Matrix4x4.identity;
            foreach (var p in s_People)
            {
                if (p == null || !p.isVisible || !p.enabled || !p.gameObject.activeInHierarchy) continue;
                if (!planes) { GeometryUtility.CalculateFrustumPlanes(cam, s_View); to = cam.projectionMatrix * cam.worldToCameraMatrix; planes = true; }
                var box = p.bounds; if (!GeometryUtility.TestPlanesAABB(s_View, box)) continue; n++;
                for (int i = 0; i < 8; i++)
                {
                    var c = to * new Vector4(box.center.x + ((i & 1) == 0 ? -box.extents.x : box.extents.x), box.center.y + ((i & 2) == 0 ? -box.extents.y : box.extents.y), box.center.z + ((i & 4) == 0 ? -box.extents.z : box.extents.z), 1);
                    if (c.w < .05f) { l = b = -1; r = t = 1; break; }      // reaches behind the camera
                    float x = c.x / c.w, y = c.y / c.w; if (x < l) l = x; if (x > r) r = x; if (y < b) b = y; if (y > t) t = y;
                }
            }
            if (n > 0 && s_Mat == null)
            {
                if (s_Shader == null) foreach (var s in Resources.FindObjectsOfTypeAll<Shader>()) if (s.name == "EnaPort/Outline") s_Shader = s;
                if (s_Shader == null) { s_People.Clear(); return; } s_Mat = new Material(s_Shader) { hideFlags = HideFlags.HideAndDontSave };
            }
            float h = Wide * 2.5f / 1080, w = h / cam.aspect; s_Box = new Vector4(Mathf.Max(l - w, -1), Mathf.Max(b - h, -1), Mathf.Min(r + w, 1), Mathf.Min(t + h, 1)); s_Seen = n > 0 && s_Box.x < s_Box.z && s_Box.y < s_Box.w;
            if (cam.targetTexture == null) Last = s_Seen ? n + " seen" : "none";
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data) { if (s_Seen) { m_Small.Needs(); renderer.EnqueuePass(m_Small); renderer.EnqueuePass(m_Show); } }

        sealed class Small : ScriptableRenderPass
        {
            static readonly List<ShaderTagId> s_Tags = new List<ShaderTagId> { new ShaderTagId("UniversalForward"), new ShaderTagId("UniversalForwardOnly"), new ShaderTagId("LightweightForward"), new ShaderTagId("SRPDefaultUnlit") }; int m_W, m_H; float m_High;
            public void Needs() => ConfigureInput(ScriptableRenderPassInput.Depth);
            public override void Configure(CommandBuffer cmd, RenderTextureDescriptor size)
            {
                m_W = (size.width + Step - 1) / Step; m_H = (size.height + Step - 1) / Step; m_High = size.height; foreach (var id in new[] { s_Shape, s_Half, s_Soft }) cmd.GetTemporaryRT(id, m_W, m_H, 0, FilterMode.Bilinear, RenderTextureFormat.R8);
                ConfigureTarget(s_Shape); ConfigureClear(ClearFlag.Color, Color.clear);
            }
            public override void Execute(ScriptableRenderContext context, ref RenderingData data)
            {
                var cmd = CommandBufferPool.Get("EnaPort outlines"); cmd.SetGlobalVector(s_BoxId, s_Box); cmd.SetGlobalVector(s_Size, new Vector4(m_W, m_H)); cmd.SetGlobalFloat(s_StepId, Step); cmd.SetGlobalFloat(s_WideId, Mathf.Max(Wide * m_High / 1080 / Step, 1)); cmd.SetGlobalFloat(s_StrengthId, Strength); context.ExecuteCommandBuffer(cmd); cmd.Clear();
                var draw = CreateDrawingSettings(s_Tags, ref data, SortingCriteria.CommonOpaque); draw.overrideMaterial = s_Mat; draw.overrideMaterialPassIndex = 0; draw.perObjectData = PerObjectData.None; var only = new FilteringSettings(RenderQueueRange.all, 1 << Layer); context.DrawRenderers(data.cullResults, ref draw, ref only);
                cmd.SetGlobalTexture(s_Shape, s_Shape); Blur(cmd, s_Half, 1); cmd.SetGlobalTexture(s_Half, s_Half); Blur(cmd, s_Soft, 2); cmd.SetGlobalTexture(s_Soft, s_Soft); context.ExecuteCommandBuffer(cmd); CommandBufferPool.Release(cmd);
            }
            static void Blur(CommandBuffer cmd, int to, int pass) { cmd.SetRenderTarget(to, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store); cmd.ClearRenderTarget(false, true, Color.clear); cmd.DrawProcedural(Matrix4x4.identity, s_Mat, pass, MeshTopology.Triangles, 6); }
            public override void OnCameraCleanup(CommandBuffer cmd) { cmd.ReleaseTemporaryRT(s_Shape); cmd.ReleaseTemporaryRT(s_Half); cmd.ReleaseTemporaryRT(s_Soft); }
        }

        sealed class Show : ScriptableRenderPass
        {
            public override void Execute(ScriptableRenderContext context, ref RenderingData data) { var cmd = CommandBufferPool.Get("EnaPort outlines"); cmd.DrawProcedural(Matrix4x4.identity, s_Mat, 3, MeshTopology.Triangles, 6); context.ExecuteCommandBuffer(cmd); CommandBufferPool.Release(cmd); }
        }
    }
}
