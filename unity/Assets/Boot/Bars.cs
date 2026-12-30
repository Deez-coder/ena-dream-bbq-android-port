using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace EnaPort
{
    // While the game's black bars are up (LetterboxFilter: cutscenes), the level behind them is drawn for nobody: 41 % of the picture on a phone.
    // So before anything else, black strips go right in front of the camera where the bars will be; whatever comes later fails the depth test there and costs next to nothing.
    // Only bars that hide completely count, and the strips stay a little smaller than the bars. GPL-3.0-or-later.
    public sealed class Bars : ScriptableRenderPass
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic; const float Inside = 4;      // pixels
        static readonly Bars s_Pass = new Bars(); static FieldInfo s_Now; static readonly FieldInfo[] s_Of = new FieldInfo[4]; static bool s_Asked; static UnityEngine.Object s_Known; static readonly Image[] s_Bars = new Image[4]; static Canvas s_Canvas;
        static readonly Vector3[] s_Corners = new Vector3[4], s_Points = new Vector3[16]; static Mesh s_Mesh; static Material s_Black; public static float Hidden;      // the share of the picture behind the strips

        Bars() { renderPassEvent = RenderPassEvent.BeforeRenderingOpaques; }

        static bool Find()
        {
            if (!s_Asked)
            {
                s_Asked = true; var t = Type.GetType("JoelG.ENA4.UI.LetterboxFilter, JoelG.ENA4"); s_Now = t?.GetField("instance", Any); int i = 0; foreach (var n in new[] { "top", "bottom", "left", "right" }) s_Of[i++] = t?.GetField(n, Any);
                var sh = Shader.Find("Hidden/Internal-Colored"); if (sh != null) { s_Black = new Material(sh) { hideFlags = HideFlags.HideAndDontSave }; s_Black.SetColor("_Color", Color.black); s_Black.SetInt("_ZWrite", 1); s_Black.SetInt("_ZTest", (int)CompareFunction.Always); s_Black.SetInt("_Cull", 0); s_Black.SetInt("_SrcBlend", 1); s_Black.SetInt("_DstBlend", 0); }
                if (s_Now == null || s_Black == null || Array.IndexOf(s_Of, null) >= 0) { s_Now = null; Screens.Log?.Invoke("bars: not found, the level behind them is drawn"); }
            }
            if (s_Now == null) return false; var now = s_Now.GetValue(null) as Component; if (now == null) return false;
            if (now != s_Known) { s_Known = now; for (int i = 0; i < 4; i++) s_Bars[i] = s_Of[i].GetValue(now) as Image; s_Canvas = now.transform.root.GetComponent<Canvas>(); }
            return s_Canvas != null && s_Canvas.isActiveAndEnabled && s_Canvas.renderMode == RenderMode.ScreenSpaceOverlay;
        }

        // for the camera that draws the level to the screen
        public static void Before(Camera cam, ScriptableRenderer to)
        {
            Hidden = 0; if (!Find()) return; float w = Screen.width, h = Screen.height, near = cam.nearClipPlane * 1.02f; int n = 0; if (cam.orthographic || cam.rect != new Rect(0, 0, 1, 1)) return;
            for (int i = 0; i < 4; i++)
            {
                var b = s_Bars[i]; if (b == null || !b.isActiveAndEnabled || b.color.a < .999f || b.sprite != null && b.sprite.name != "s_Square" || b.canvasRenderer.GetAlpha() < .999f) continue;
                b.rectTransform.GetWorldCorners(s_Corners); float x0 = s_Corners[0].x, y0 = s_Corners[0].y, x1 = s_Corners[2].x, y1 = s_Corners[2].y;
                x0 = x0 <= 0 ? 0 : x0 + Inside; y0 = y0 <= 0 ? 0 : y0 + Inside; x1 = x1 >= w ? w : x1 - Inside; y1 = y1 >= h ? h : y1 - Inside; if (x1 - x0 < 1 || y1 - y0 < 1) continue;
                if (i > 1) Hidden += (x1 - x0) * (y1 - y0) / w / h * (1 - Hidden); else Hidden += (x1 - x0) * (y1 - y0) / w / h;
                for (int k = 0; k < 4; k++) s_Points[n * 4 + k] = cam.ViewportToWorldPoint(new Vector3((k == 1 || k == 2 ? x1 : x0) / w, (k > 1 ? y1 : y0) / h, near)); n++;
            }
            if (n == 0) return; for (int i = n * 4; i < 16; i++) s_Points[i] = s_Points[0];
            if (s_Mesh == null) { s_Mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave }; s_Mesh.MarkDynamic(); s_Mesh.vertices = s_Points; var t = new int[24]; for (int q = 0; q < 4; q++) { int o = q * 6, v = q * 4; t[o] = v; t[o + 1] = v + 1; t[o + 2] = v + 2; t[o + 3] = v; t[o + 4] = v + 2; t[o + 5] = v + 3; } s_Mesh.triangles = t; }
            s_Mesh.vertices = s_Points; to.EnqueuePass(s_Pass);
            if (Screens.Back == "showbars") s_Canvas.enabled = false;      // test: what lies behind the bars; the game switches them on again next frame
        }

        public static string Say()      // test: what the bars look like now
        {
            bool found = Find(); var cam = Camera.main; string said = $"found {found}, canvas {(s_Canvas == null ? "none" : $"{s_Canvas.name} {s_Canvas.isActiveAndEnabled} {s_Canvas.renderMode}")}, camera {(cam == null ? "none" : $"{cam.name} {cam.rect} {cam.targetTexture} {cam.GetUniversalAdditionalCameraData().renderType} orthographic {cam.orthographic}")}";
            foreach (var b in s_Bars) if (b != null) { b.rectTransform.GetWorldCorners(s_Corners); said += $"; {b.name} on {b.isActiveAndEnabled} colour {b.color} picture {(b.sprite == null ? "none" : b.sprite.name)} {b.canvasRenderer.GetAlpha()} {s_Corners[0]} to {s_Corners[2]}"; } return said;
        }

        public override void Execute(ScriptableRenderContext context, ref RenderingData data)
        {
            var cmd = CommandBufferPool.Get("Bars"); cmd.DrawMesh(s_Mesh, Matrix4x4.identity, s_Black, 0, 0); context.ExecuteCommandBuffer(cmd); CommandBufferPool.Release(cmd);
        }
    }
}
