/* Extras - the Supporter Edition's parts in the folder the player chose, and whether it was added.
 * Two parts: the bonus files (folder SupporterEdition, only owners have it) and the bundle with its videos and pictures (in the game's data folder, everybody has it).
 *
 * GPL-3.0-or-later. */
package com.enaport.launcher;

import android.app.Activity;
import android.content.Context;
import android.content.Intent;
import android.net.Uri;
import android.provider.DocumentsContract;
import android.widget.Toast;

import java.io.File;
import java.util.HashMap;
import java.util.Locale;
import java.util.Map;

public final class Extras {
    static final String BUNDLE = "StandaloneWindows64";

    GameFolder folder;
    String bonusId;                                               /* the folder with the bonus files */
    final Map<String, GameFolder.Entry> bonus = new HashMap<>();
    GameFolder.Entry bundle;
    String bundleName;
    private int looked;

    boolean both() { return !bonus.isEmpty() && bundle != null; }

    /* Written by the set-up once everything was checked and converted. In the app's private folder; the game reads it (Supporter.cs). */
    static File note(Context c) { return new File(c.getFilesDir(), "supporter.txt"); }
    static boolean added(Context c) { return note(c).isFile(); }

    /* What was seen in the folder when it was chosen: "both", "bonus", "bundle", "none"; empty = never looked. */
    static String seen(Ini ini) { return ini.get("extras", ""); }

    /* Looks through a folder just chosen and remembers it. */
    static Extras pick(Context c, Uri tree, Ini ini) {
        try { c.getContentResolver().takePersistableUriPermission(tree, Intent.FLAG_GRANT_READ_URI_PERMISSION); } catch (SecurityException e) { Notes.w("keeping the folder", e); }
        Extras x = in(c, tree);
        ini.set("extras", x.both() ? "both" : !x.bonus.isEmpty() ? "bonus" : x.bundle != null ? "bundle" : "none");
        ini.set("extras_tree", tree.toString());
        ini.set("extras_folder", x.bonusId == null ? "" : x.bonusId);
        return x;
    }

    /* The same for the game's folder. Extras chosen on their own before stay chosen if the game's folder has none. */
    static void pickWithGame(Context c, Uri tree, Ini ini) {
        if (seen(ini).equals("both") && !in(c, tree).both()) { Extras x = saved(c, ini); if (x != null && x.both()) return; }
        pick(c, tree, ini);
    }

    /* Whether the set-up converts them along with the game. The player can switch it off. */
    static boolean wanted(Ini ini) { return !"off".equals(ini.get("convert_dlc", "on")); }

    /* The folder chosen before, looked through again; null if none or if it can't be read. */
    static Extras saved(Context c, Ini ini) {
        String t = ini.get("extras_tree", "");
        if (t.isEmpty()) return null;
        try { return in(c, Uri.parse(t)); } catch (RuntimeException e) { Notes.w("looking for the Supporter Edition", e); return null; }
    }

    private static Extras in(Context c, Uri tree) {
        Extras x = new Extras();
        String id = DocumentsContract.getTreeDocumentId(tree);
        x.folder = GameFolder.at(c, tree, id);
        x.look(id, 7);
        return x;
    }

    private void look(String id, int depth) {
        if (looked++ > 300) return;
        for (Map.Entry<String, GameFolder.Entry> e : folder.list(id).entrySet()) {
            String n = e.getKey().toLowerCase(Locale.ROOT);
            GameFolder.Entry f = e.getValue();
            if (!f.dir) { if (n.startsWith("supportercontent") && n.endsWith(".bundle")) { bundle = f; bundleName = e.getKey(); } }
            else if (n.equals("supporteredition") || n.equals("downloadables")) { bonusId = f.id; collect(f.id, "", 5); }
            else if (depth > 0 && !n.equals("managed") && !n.equals("plugins") && !n.equals("resources") && !n.equals("monobleedingedge")) look(f.id, depth - 1);
        }
    }
    private void collect(String id, String path, int depth) {
        for (Map.Entry<String, GameFolder.Entry> e : folder.list(id).entrySet()) {
            if (!e.getValue().dir) bonus.put(path + e.getKey(), e.getValue());
            else if (depth > 0) collect(e.getValue().id, path + e.getKey() + "/", depth - 1);
        }
    }

    /* Called by the game's "View Bonus Files" (Supporter.cs): opens them in the phone's file manager, if they are still on the phone. */
    public static void show(Activity a) {
        a.runOnUiThread(() -> {
            try {
                Ini ini = new Ini(new File(InstallService.root(a), "config/install.ini"));
                String t = ini.get("extras_tree", ""), id = ini.get("extras_folder", "");
                if (!t.isEmpty() && !id.isEmpty() && GameFolder.at(a, Uri.parse(t), id).exists()) {
                    a.startActivity(new Intent(Intent.ACTION_VIEW).setDataAndType(DocumentsContract.buildDocumentUri(Uri.parse(t).getAuthority(), id), DocumentsContract.Document.MIME_TYPE_DIR));
                    return;
                }
            } catch (RuntimeException e) { Notes.w("showing the bonus files", e); }
            Toast.makeText(a, "The bonus files can't be opened here. On your PC they are in the game's folder, under SupporterEdition.", Toast.LENGTH_LONG).show();
        });
    }
}
