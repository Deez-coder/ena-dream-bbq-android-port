using System; using System.Collections.Generic; using System.Reflection; using UnityEngine;

namespace EnaPort
{
    // The game's button hints ("E", "Press E to answer") while the player uses touch: pictures and names of our own buttons. tools/stage (5f) lets the game ask here first; null = the game's own answer, which knows Xbox, PlayStation and Switch pictures,
    // so a controller in use gets those. GPL-3.0-or-later.
    public static class Prompts
    {
        static readonly Dictionary<string, object> s_Made = new Dictionary<string, object>(); static ConstructorInfo s_New; static PropertyInfo s_Words; static object s_Input; static Action s_Again; static bool s_Bad;
        public static object For(int action)
        {
            if (s_Bad || !Touch.Prompts) return null;
            try
            {
                var (name, label) = Touch.Called(action); if (s_Made.TryGetValue(name, out var g)) return g;
                if (s_New == null) { var t = Type.GetType("LMirman.RewiredGlyphs.Glyph, LMirman.RewiredGlyphs", true); foreach (var c in t.GetConstructors()) { var p = c.GetParameters(); if (p.Length == 7 && p[2].ParameterType != typeof(Sprite)) s_New = c; } s_Words = t.GetProperty("PreferDescription"); s_Input = Enum.ToObject(s_New.GetParameters()[6].ParameterType, 0); }
                var pic = Touch.Picture(name, label); g = s_New.Invoke(new object[] { -1, label, null, pic, pic, pic, s_Input }); s_Words.SetValue(g, true);      // in the middle of a text: the name, not a picture
                return s_Made[name] = g;
            }
            catch (Exception e) { s_Bad = true; Debug.Log("ENA play: FAIL button hints: " + e); return null; }
        }
        // tests: which controller pictures the game's data has, and what a hint shows now
        public static void List(Action<string> log)
        {
            var t = Type.GetType("LMirman.RewiredGlyphs.InputGlyphs, LMirman.RewiredGlyphs", true); var sign = Type.GetType("LMirman.RewiredGlyphs.SymbolPreference, LMirman.RewiredGlyphs", true); var g = Type.GetType("LMirman.RewiredGlyphs.Glyph, LMirman.RewiredGlyphs", true); var find = t.GetMethod("GetNativeGlyphFromTemplateMap");
            foreach (var s in Enum.GetValues(sign)) { var got = new List<string>(); for (int i = 0; i < 40; i++) { var x = find.Invoke(null, new object[] { s, i, null }); if (x == null) continue; var pic = g.GetProperty("FullSprite").GetValue(x) as Sprite; got.Add($"{i} {g.GetProperty("FullDescription").GetValue(x)} {(pic == null ? "-" : pic.name)}"); } log($"glyphs {s}: {string.Join(", ", got)}"); }
            foreach (var m in UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.Image>()) if (m.sprite != null && m.isActiveAndEnabled && m.sprite.texture != null && m.sprite.texture.name.StartsWith("EnaPort ")) log($"hint: {m.sprite.texture.name} on {m.transform.parent?.name}/{m.name}, {m.rectTransform.rect.size}, says {m.transform.parent?.GetComponentInChildren<TMPro.TMP_Text>()?.text}");
        }
        // touch or controller changed: the game draws its hints anew
        public static void Again()
        {
            try { if (s_Again == null) s_Again = (Action)Delegate.CreateDelegate(typeof(Action), Type.GetType("LMirman.RewiredGlyphs.InputGlyphs, LMirman.RewiredGlyphs", true).GetMethod("MarkGlyphsDirty")); s_Again(); } catch (Exception e) { if (!s_Bad) Debug.Log("ENA play: FAIL button hints: " + e.Message); s_Bad = true; }
        }
    }
}
