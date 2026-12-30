using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace EnaPort
{
    // The far sky: things on a layer of their own (a city, clouds), seen by a camera far away, become a picture that the sky's shader (CameraSky) shows behind everything. The game's own pass does that in
    // every frame of every level, at 8 bytes a pixel, and keeps a depth nobody reads. Ours gives the same picture for less:
    //  - no picture at all where the level's sky doesn't read it, or where nothing lies on that layer (CameraSky then draws the plain sky itself);
    //  - 4 bytes a pixel, the format the 3D picture has anyway. That has no "nothing here" mark, and needs none: the plain sky is always drawn first and fills everything;
    //  - its depth is thrown away afterwards; and the sky's shader, drawn into the picture, no longer reads that same picture (a PC gives it zeros, on a phone the result isn't defined).
    //  - where nothing speaks against it (Direct), no picture at all: the far things are drawn into the 3D picture itself, after its solid things and the plain sky, only where the level drew nothing solid (a mark in the stencil, FarMark.shader). So what a wall
    //    hides costs nothing, and the full-size picture, its store and the copy back are gone. Test line: "screens <s> far" goes back to the picture of its own.
    // The game's pass stays in the list, switched off, and takes over when Screens.On is false. GPL-3.0-or-later.
    public sealed class FarSky : ScriptableRendererFeature
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic; static readonly int s_Read = Shader.PropertyToID("_SkyboxCameraColor"), s_Own = Shader.PropertyToID("_EnaFarSky"), s_Eye = Shader.PropertyToID("_WorldSpaceCameraPos");
        public static bool Off; public static int Layers; public static bool Things = true, Readers; public static string Last = ""; public static bool Odd;      // Off: for the picture test. Things: something is on those layers. Readers: something else than the sky shows the picture (both from Screens.Look). Odd: a far thing reads the depth copy, ignores depth or uses the stencil: it needs the picture of its own
        public RenderPassEvent When; public int Mask; Pass m_Pass; static Texture2D s_Nothing; static PropertyInfo s_Offset, s_Factor; static Type s_Extra;

        public static FarSky Like(ScriptableRendererFeature theirs)
        {
            var set = theirs.GetType().GetField("settings", Any).GetValue(theirs); var f = CreateInstance<FarSky>(); f.name = "EnaPort far sky"; f.When = (RenderPassEvent)set.GetType().GetProperty("PassEvent").GetValue(set); f.Mask = (LayerMask)set.GetType().GetProperty("SkyboxLayers").GetValue(set); Layers |= f.Mask;
            var a = theirs.GetType().Assembly; var state = a.GetType("JoelG.ENA4.Rendering.CustomSkyboxState", true); s_Offset = state.GetProperty("CurrentOffset"); s_Factor = state.GetProperty("CurrentScaleFactor"); s_Extra = a.GetType("JoelG.ENA4.Rendering.CustomRendering.AdditionalCameraData", true);
            f.Create(); return f;
        }
        public override void Create() => m_Pass = new Pass { renderPassEvent = When, Mask = Mask };

        static readonly Dictionary<Camera, bool> s_Uses = new Dictionary<Camera, bool>();
        static bool Uses(Camera c)      // the game's own switch for a camera, set in the editor and never changed
        {
            if (s_Uses.TryGetValue(c, out bool b)) return b; var x = c.GetComponent(s_Extra); return s_Uses[c] = x == null || (bool)s_Extra.GetProperty("UseCustomSkyboxes").GetValue(x);
        }
        static bool Shows(Material m) => m != null && m.shader != null && m.shader.name == "EnaPort/CameraSky";
        public static bool Reads(Material m) => Shows(m);

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            var c = data.cameraData.camera; if (c.clearFlags != CameraClearFlags.Skybox || c.cameraType != CameraType.Game || !Uses(c)) return;
            if (s_Nothing == null) { s_Nothing = new Texture2D(1, 1, TextureFormat.RGBA32, false) { name = "EnaPort nothing", hideFlags = HideFlags.HideAndDontSave }; s_Nothing.SetPixel(0, 0, Color.clear); s_Nothing.Apply(false, true); }
            var sky = c.TryGetComponent<Skybox>(out var s) && s.enabled && s.material != null ? s.material : RenderSettings.skybox;
            Last = Off ? "off" : !Shows(sky) && !Readers ? "nobody reads it" : !Things ? "nothing in it" : "drawn"; if (Last != "drawn") { Shader.SetGlobalTexture(s_Read, s_Nothing); return; }
            m_Pass.Direct = Shows(sky) && !Readers && !Odd && Fine() && Screens.Back != "far"; m_Pass.renderPassEvent = m_Pass.Direct ? RenderPassEvent.BeforeRenderingSkybox + 1 : When; if (m_Pass.Direct) { Shader.SetGlobalTexture(s_Read, s_Nothing); Last = "drawn straight in"; }
            if (m_Pass.Direct) renderer.EnqueuePass(m_First); renderer.EnqueuePass(m_Pass);
        }
        static Material s_Mark; static bool s_Looked;
        static bool Fine()      // Vulkan (and the PC): not tried with OpenGL
        {
            if (!s_Looked) { s_Looked = true; if (SystemInfo.usesReversedZBuffer) foreach (var sh in Resources.FindObjectsOfTypeAll<Shader>()) if (sh.name == "EnaPort/FarMark") s_Mark = new Material(sh) { hideFlags = HideFlags.HideAndDontSave }; }
            return s_Mark != null;
        }

        // after the solid things and before the plain sky, which writes a depth of its own a little above "nothing"
        readonly Marker m_First = new Marker();
        sealed class Marker : ScriptableRenderPass
        {
            public Marker() { renderPassEvent = RenderPassEvent.BeforeRenderingSkybox - 1; }
            public override void Execute(ScriptableRenderContext context, ref RenderingData data) { var cmd = CommandBufferPool.Get("EnaPort far sky mark"); cmd.DrawProcedural(Matrix4x4.identity, s_Mark, 0, MeshTopology.Triangles, 3); context.ExecuteCommandBuffer(cmd); CommandBufferPool.Release(cmd); }
        }

        sealed class Pass : ScriptableRenderPass
        {
            public int Mask; public bool Direct; static readonly List<ShaderTagId> s_Tags = new List<ShaderTagId> { new ShaderTagId("UniversalForward"), new ShaderTagId("LightweightForward"), new ShaderTagId("SRPDefaultUnlit") }; static GraphicsFormat s_Format;
            public override void Execute(ScriptableRenderContext context, ref RenderingData data)
            {
                if (s_Format == GraphicsFormat.None) s_Format = SystemInfo.IsFormatSupported(GraphicsFormat.B10G11R11_UFloatPack32, FormatUsage.Linear | FormatUsage.Blend) ? GraphicsFormat.B10G11R11_UFloatPack32 : GraphicsFormat.R16G16B16A16_SFloat;
                var cam = data.cameraData.camera; var size = data.cameraData.cameraTargetDescriptor; Matrix4x4 view = cam.worldToCameraMatrix, lens = cam.projectionMatrix; var at = cam.transform.position; int mask = cam.cullingMask; var cmd = CommandBufferPool.Get("EnaPort far sky");
                if (Direct) { Straight(context, ref data, cam, view, lens, at, mask, cmd); return; }
                cmd.GetTemporaryRT(s_Own, size.width, size.height, 32, FilterMode.Bilinear, s_Format); cmd.SetGlobalTexture(s_Read, s_Nothing);
                cmd.SetRenderTarget(s_Own, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.DontCare); cmd.ClearRenderTarget(true, true, Color.clear); context.ExecuteCommandBuffer(cmd); cmd.Clear();
                var draw = CreateDrawingSettings(s_Tags, ref data, SortingCriteria.CommonTransparent); var only = new FilteringSettings(RenderQueueRange.all, Mask); var rect = cam.pixelRect;
                var far = Matrix4x4.Perspective(cam.fieldOfView, rect.width / rect.height, cam.nearClipPlane * .05f, cam.farClipPlane); var eye = at * (float)s_Factor.GetValue(null) + (Vector3)s_Offset.GetValue(null); var from = view * Matrix4x4.Translate(at - eye);
                cam.cullingMask = Mask; cam.cullingMatrix = far * from; cmd.SetGlobalVector(s_Eye, eye); cmd.SetViewProjectionMatrices(from, far); context.ExecuteCommandBuffer(cmd); cmd.Clear();
                if (cam.TryGetCullingParameters(out var q)) { var seen = context.Cull(ref q); context.DrawSkybox(cam); context.DrawRenderers(seen, ref draw, ref only); }
                cam.ResetCullingMatrix(); cam.cullingMask = mask; cam.ResetWorldToCameraMatrix();
                cmd.SetViewProjectionMatrices(view, lens); cmd.SetGlobalVector(s_Eye, at); cmd.SetGlobalTexture(s_Read, s_Own); context.ExecuteCommandBuffer(cmd); CommandBufferPool.Release(cmd);
            }
            // Into the 3D picture, with the lens and depth the picture of its own has. The mark, not the depth, keeps the far things behind the level: the eye may almost touch them (the ground of Uncanny Streets' far sky), and then no depth is
            // far enough. A first version squeezed their depth instead and that ground covered the real one with its litter and shadows. Afterwards their depth is wiped, as if they had never been there: see-through things and the depth copy need that.
            // "Not 0", because a shader with a stencil number of its own (Ref [_StencilRef], 0 everywhere here) keeps that number and only takes the rest of the block.
            void Straight(ScriptableRenderContext context, ref RenderingData data, Camera cam, Matrix4x4 view, Matrix4x4 lens, Vector3 at, int mask, CommandBuffer cmd)
            {
                var rect = cam.pixelRect; var far = Matrix4x4.Perspective(cam.fieldOfView, rect.width / rect.height, cam.nearClipPlane * .05f, cam.farClipPlane); var eye = at * (float)s_Factor.GetValue(null) + (Vector3)s_Offset.GetValue(null); var from = view * Matrix4x4.Translate(at - eye);
                cam.cullingMask = Mask; cam.cullingMatrix = far * from; bool any = cam.TryGetCullingParameters(out var q); CullingResults seen = default; if (any) seen = context.Cull(ref q); cam.ResetCullingMatrix(); cam.cullingMask = mask;
                if (any)
                {
                    var draw = CreateDrawingSettings(s_Tags, ref data, SortingCriteria.CommonTransparent); var only = new FilteringSettings(RenderQueueRange.all, Mask); var marked = new RenderStateBlock(RenderStateMask.Stencil) { stencilReference = 0, stencilState = new StencilState(true, 128, 128, CompareFunction.NotEqual, StencilOp.Keep, StencilOp.Keep, StencilOp.Keep) };
                    cmd.DisableShaderKeyword(ShaderKeywordStrings.MainLightShadows); cmd.DisableShaderKeyword(ShaderKeywordStrings.MainLightShadowCascades);      // the picture of its own is drawn before the shadows are ready, so without; URP's next step (TransparentSettingsPass) switches them off as well
                    cmd.SetGlobalVector(s_Eye, eye); cmd.SetViewProjectionMatrices(from, far); context.ExecuteCommandBuffer(cmd); cmd.Clear(); context.DrawRenderers(seen, ref draw, ref only, ref marked);
                    cmd.DrawProcedural(Matrix4x4.identity, s_Mark, 1, MeshTopology.Triangles, 3); cmd.SetViewProjectionMatrices(view, lens); cmd.SetGlobalVector(s_Eye, at); context.ExecuteCommandBuffer(cmd);
                }
                CommandBufferPool.Release(cmd);
            }
            public override void OnCameraCleanup(CommandBuffer cmd) { if (!Direct) cmd.ReleaseTemporaryRT(s_Own); }
        }
    }
}
