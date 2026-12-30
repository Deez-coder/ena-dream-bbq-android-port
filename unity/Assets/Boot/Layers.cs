using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.UI;

namespace EnaPort
{
    // The game lays whole extra pictures over the screen, also when there is nothing in them. Right after all scripts have had their LateUpdate, so nothing appears a frame late:
    //  - the camera for what ENA holds draws into a picture as big as the screen, which is then mixed over it; with empty hands both are left out;
    //  - the menu's camera does the same for windows, subtitles and full-screen videos, and most of the time there are none;
    //  - Core's dizziness (Core_DizzinessController) lies over the whole screen all the time, fully see-through while its strength is 0, and needs a copy of the picture; both only while it shows.
    // What it needs to know about the level comes from Screens.Look. Off with "screens <s> all" (as the game draws it) or "layers". GPL-3.0-or-later.
    public static class Layers
    {
        internal static readonly List<Graphic> Dizzy = new List<Graphic>(); public static bool DizzyNow, HandsRest; internal static bool HandsElsewhere = true;      // something on the hands' layer that isn't the player's: then that camera always draws
        public static bool MenuRest; internal static bool MenuPrefabs = true; internal static readonly List<Renderer> MenuThings = new List<Renderer>();      // what isn't UI on the menu's layer
        static Camera s_Hands, s_Menu; static Transform s_Player; static Graphic s_Over, s_MenuOver; static IEnumerable<Canvas> s_Canvases; static bool s_Asked; static float s_Next, s_NextMenu; static readonly List<Renderer> s_Held = new List<Renderer>(); static readonly int s_Amount = Shader.PropertyToID("_DizzyAmount");
        static bool Off => !Screens.On || Screens.Back == "all" || Screens.Back == "layers";

        public static void Start()
        {
            var loop = PlayerLoop.GetCurrentPlayerLoop(); var top = loop.subSystemList; for (int i = 0; i < top.Length; i++) if (top[i].type == typeof(UnityEngine.PlayerLoop.PreLateUpdate)) top[i].subSystemList = top[i].subSystemList.Append(new PlayerLoopSystem { type = typeof(Layers), updateDelegate = Late }).ToArray(); PlayerLoop.SetPlayerLoop(loop);
        }
        internal static bool IsDizzy(Graphic g, Material m) { if (m == null || !m.HasProperty(s_Amount) || !g.gameObject.scene.IsValid()) return false; var c = g.GetComponentInParent<Canvas>(true); return c != null && c.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay; }

        static bool Shows(Renderer r) => r != null && r.enabled && !r.forceRenderingOff && !(r is SpriteRenderer s && (s.sprite == null || s.color.a <= 0));
        static bool Holding()
        {
            if (HandsElsewhere || s_Player == null) return true; int mask = s_Hands.cullingMask; s_Player.GetComponentsInChildren(false, s_Held); bool any = false; foreach (var r in s_Held) if ((mask & 1 << r.gameObject.layer) != 0 && Shows(r)) { any = true; break; } s_Held.Clear(); return any;
        }
        // Every canvas with something on it is in the UI's own register
        static bool Menus()
        {
            if (!s_Asked) { s_Asked = true; const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public; s_Canvases = (typeof(GraphicRegistry).GetField("m_Graphics", Any)?.GetValue(GraphicRegistry.instance) as System.Collections.IDictionary)?.Keys as IEnumerable<Canvas>; }
            if (s_Canvases == null || MenuPrefabs) return true; int mask = s_Menu.cullingMask; foreach (var r in MenuThings) if (Shows(r) && r.gameObject.activeInHierarchy) return true;
            foreach (var c in s_Canvases) { if (c == null || !c.isActiveAndEnabled) continue; var root = c.rootCanvas; if (root.renderMode == RenderMode.ScreenSpaceOverlay || root.renderMode == RenderMode.ScreenSpaceCamera && root.worldCamera == null || (mask & 1 << c.gameObject.layer) == 0 && root.worldCamera != s_Menu) continue; if (GraphicRegistry.GetGraphicsForCanvas(c).Count > 0) return true; }
            return false;
        }
        // While it is culled the UI puts off working out its shape and material, and has to be told when that is over: otherwise it stays invisible for good
        static void Cull(Graphic g, bool off) { if (g.canvasRenderer.cull == off) return; g.canvasRenderer.cull = off; g.OnCullingChanged(); }
        static void Lay(Graphic over, bool rest, bool was) { if (over == null) return; if (was && !rest) over.enabled = true; Cull(over, rest); }      // the game asks in Update whether the camera is on, too early for the first picture
        public static void Hold(bool on) { if (s_Player == null) return; foreach (var a in s_Player.GetComponentsInChildren<Animator>()) a.enabled = !on; foreach (var r in s_Player.GetComponentsInChildren<SpriteRenderer>(true)) if (r.gameObject.layer == 31 && r.enabled && r.gameObject.activeInHierarchy) { r.sprite = on ? Resources.FindObjectsOfTypeAll<Sprite>().OrderByDescending(x => x.bounds.size.x).First() : null; r.transform.localScale = Vector3.one; break; } }      // tests: "layers <s> hold" / "drop"
        static void Late()
        {
            DizzyNow = false; foreach (var g in Dizzy) { if (g == null) continue; var m = g.material; bool on = Off || m == null || !m.HasProperty(s_Amount) || m.GetFloat(s_Amount) > 0; Cull(g, !on); DizzyNow |= on && g.isActiveAndEnabled; }
            if ((s_Hands == null || s_Over == null || s_Player == null) && Time.unscaledTime >= s_Next)
            {
                s_Next = Time.unscaledTime + 1; s_Hands = Camera.allCameras.FirstOrDefault(c => c.name == "View Model Camera"); var o = GameObject.Find("ViewModel Output"); s_Over = o != null ? o.GetComponent<RawImage>() : null; var core = Type.GetType("JoelG.ENA4.PlayerCore, JoelG.ENA4"); s_Player = core != null && UnityEngine.Object.FindObjectOfType(core) is Component p ? p.transform : null;
            }
            if ((s_Menu == null || s_MenuOver == null) && Time.unscaledTime >= s_NextMenu) { s_NextMenu = Time.unscaledTime + 1; if (s_Menu == null) { MenuRest = false; s_Menu = Camera.allCameras.FirstOrDefault(c => c.name == "Interface Camera"); } var o = GameObject.Find("UserInterface Output"); s_MenuOver = o != null ? o.GetComponent<RawImage>() : null; }
            if (s_Menu != null && (s_Menu.enabled || MenuRest)) { bool none = !Off && s_MenuOver != null && s_Menu.targetTexture != null && s_MenuOver.mainTexture == s_Menu.targetTexture && !Menus(), was = MenuRest; MenuRest = none; if (s_Menu.enabled == none) s_Menu.enabled = !none; Lay(s_MenuOver, none, was); }
            bool wasResting = HandsRest, rest = !Off && s_Hands != null && s_Over != null && s_Hands.targetTexture != null && s_Over.mainTexture == s_Hands.targetTexture && s_Hands.enabled && !Holding(); if (s_Hands != null && s_Hands.enabled) { HandsRest = rest; if (rest) s_Hands.enabled = false; }      // the game switches it on again in each LateUpdate
            Lay(s_Over, rest, wasResting && s_Hands != null && s_Hands.enabled);
        }

        // tests: what the cameras with a picture of their own have to draw
        public static void Report(Action<string> log, bool dizzy)
        {
            log($"layers: menu {(MenuRest ? "resting" : "drawn")}, other things on its layer {MenuThings.Count}, prefabs {MenuPrefabs}, register {s_Canvases != null}; hands {(HandsRest ? "resting" : "drawn")}, things on their layer elsewhere {HandsElsewhere}; dizziness {Dizzy.Count}, showing {DizzyNow}");
            foreach (var g in Dizzy) if (g != null) { var r = g.canvasRenderer; log($"layers: {g.name}: on {g.isActiveAndEnabled}, cull {r.cull}, alpha {r.GetAlpha()} {r.GetInheritedAlpha()} {g.color}, canvas {g.canvas?.name} {g.canvas?.enabled} order {g.canvas?.sortingOrder}, rect {g.rectTransform.rect}, amount {g.material.GetFloat(s_Amount)}, drawn with {r.materialCount} {(r.materialCount > 0 && r.GetMaterial(0) != null ? r.GetMaterial(0).name + " " + r.GetMaterial(0).shader.name + " " + r.GetMaterial(0).GetFloat(s_Amount) + " same " + (r.GetMaterial(0) == g.material) : "")}, picture {Shader.GetGlobalTexture("_CameraOpaqueTexture")}, sprite {(g as Image)?.sprite} {(g as Image)?.type}"); }
            var river = Type.GetType("JoelG.ENA4.Locations.Core_DizzinessController, JoelG.ENA4"); if (river != null && UnityEngine.Object.FindObjectOfType(river) is Component d) { const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public; if (dizzy) { river.GetField("dizzyRange", Any).SetValue(d, 100f); river.GetField("maxY", Any).SetValue(d, 100f); }      // "layers <s> dizzy": as if in the river
                var way = river.GetField("riverPath", Any).GetValue(d); var path = way.GetType().GetProperty("path").GetValue(way); var get = path.GetType().GetMethod("GetPoint"); int n = (int)path.GetType().GetProperty("NumPoints").GetValue(path); log("layers: the river: " + string.Join(" ", Enumerable.Range(0, 9).Select(i => get.Invoke(path, new object[] { i * (n - 1) / 8 }).ToString()))); }
            foreach (var c in UnityEngine.Object.FindObjectsOfType<Camera>()) if (c.targetTexture != null) { var on = UnityEngine.Object.FindObjectsOfType<Graphic>().Where(g => g.isActiveAndEnabled && g.canvas != null && g.canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay && (c.cullingMask & 1 << g.gameObject.layer) != 0).ToList(); var see = on.Where(g => !g.canvasRenderer.cull && g.color.a * g.canvasRenderer.GetInheritedAlpha() > 0 && !(g is Text t && t.text == "")).ToList(); log($"layers: {c.name}: {on.Count} graphics on, {see.Count} to be seen: {string.Join(", ", see.Take(12).Select(g => (g.transform.parent != null ? g.transform.parent.name + "/" : "") + g.name))}"); }
        }
    }
}
