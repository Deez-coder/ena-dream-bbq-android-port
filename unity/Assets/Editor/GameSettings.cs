// Puts the game's own project settings (tags, layers, physics, time, quality) into the app. They are read from the player's copy by "ena-convert settings":
// one "<manager>\t<property path>\t<value>" per line. From an earlier port by the author. GPL-3.0-or-later.
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace EnaPort
{
    public static class GameSettings
    {
        public static void Apply(string file)
        {
            int done = 0; var missing = new List<string>();
            foreach (var g in File.ReadAllLines(file).Select(l => l.Split(new[] { '\t' }, 3)).Where(p => p.Length == 3).GroupBy(p => p[0]))
            {
                var o = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath($"ProjectSettings/{g.Key}.asset")[0]);
                foreach (var l in g)
                {
                    var p = o.FindProperty(l[1]); if (p == null) { missing.Add(g.Key + "." + l[1]); continue; }
                    if (l[1].EndsWith(".Array.size")) { p.arraySize = int.Parse(l[2]); o.ApplyModifiedPropertiesWithoutUndo(); done++; continue; }
                    bool yes = l[2] == "true" || l[2] == "True";
                    switch (p.propertyType)
                    {
                        case SerializedPropertyType.String: p.stringValue = l[2]; break;
                        case SerializedPropertyType.Float: p.floatValue = float.Parse(l[2], CultureInfo.InvariantCulture); break;
                        case SerializedPropertyType.Boolean: p.boolValue = yes || l[2] == "1"; break;
                        case SerializedPropertyType.Integer: case SerializedPropertyType.Enum: case SerializedPropertyType.LayerMask: p.longValue = yes ? 1 : l[2] == "false" || l[2] == "False" ? 0 : long.Parse(l[2]); break;
                        default: missing.Add(g.Key + "." + l[1] + " (" + p.propertyType + ")"); continue;
                    }
                    done++;
                }
                o.ApplyModifiedPropertiesWithoutUndo();
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"ENA settings: {done} set, {missing.Count} not in this editor: {string.Join(", ", missing.Select(m => System.Text.RegularExpressions.Regex.Replace(m, @"\[\d+\]", "[]")).Distinct().Take(12))}");
            Debug.Log($"ENA settings: layers {string.Join(",", UnityEditorInternal.InternalEditorUtility.layers)}; quality {string.Join(",", QualitySettings.names)}");
        }
    }
}
