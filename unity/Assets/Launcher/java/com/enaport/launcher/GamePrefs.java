/* GamePrefs - the game's own settings (preferences.json) behind the same calls as an ini file, so the launcher's switches and sliders work on them.
 * A key is the path in the file: "video.frameRateLimit.Value". The game reads the file at its start, and again when it comes back to the front if
 * the file changed (Speed.cs). GPL-3.0-or-later. */
package com.enaport.launcher;

import org.json.JSONObject;

import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.InputStream;
import java.nio.charset.StandardCharsets;

final class GamePrefs extends Ini {
    GamePrefs(File root) { super(new File(root, "preferences.json")); }

    /* null: the game hasn't written it yet, or it can't be read */
    JSONObject read() {
        if (!file.exists()) return null;
        try (InputStream in = new FileInputStream(file)) { return new JSONObject(new String(KitActivity.readAll(in), StandardCharsets.UTF_8)); }
        catch (Exception e) { return null; }
    }
    private static JSONObject inside(JSONObject o, String[] path) { for (int i = 0; o != null && i < path.length - 1; i++) o = o.optJSONObject(path[i]); return o; }

    @Override public String get(String key, String def) {
        String[] p = key.split("\\.");
        JSONObject o = inside(read(), p);
        return o == null || o.isNull(p[p.length - 1]) ? def : o.optString(p[p.length - 1], def);
    }
    /* Changes one value that is already there and keeps its kind; anything else in the file stays. */
    @Override public void set(String key, String value) {
        String[] p = key.split("\\.");
        JSONObject all = read(), o = inside(all, p);
        String n = p[p.length - 1];
        if (o == null || !o.has(n)) return;
        try {
            Object was = o.get(n);
            if (was instanceof Boolean) o.put(n, Boolean.parseBoolean(value));
            else if (was instanceof Number) { double d = Double.parseDouble(value); if (d == Math.rint(d) && !(was instanceof Double)) o.put(n, (long) d); else o.put(n, d); }
            else o.put(n, value);
            File t = new File(file.getPath() + ".new");      /* whole or not at all: the game resets a broken file */
            try (FileOutputStream f = new FileOutputStream(t)) { f.write(all.toString().getBytes(StandardCharsets.UTF_8)); f.getFD().sync(); }
            if (!t.renameTo(file)) Notes.e("the game's settings can't be written", null);
        } catch (Exception e) { Notes.e("the game's settings can't be written", e); }
    }
}
