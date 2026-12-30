/* Report - one zip with what helps to find a problem: the logs of the game and of the set-up, why Android says the app ended, what the phone is, the settings, which files are there.
 *
 * The phone's owner is not in it: not the name given to the phone, not the folder the game came from, no accounts. The saved games only if the player leaves that switch on. GPL-3.0-or-later. */
package com.enaport.launcher;

import android.app.ActivityManager;
import android.app.ApplicationExitInfo;
import android.content.Context;
import android.content.pm.PackageInfo;
import android.content.pm.PackageManager;
import android.os.Build;
import android.util.DisplayMetrics;
import android.view.Display;

import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.text.SimpleDateFormat;
import java.util.Collections;
import java.util.Date;
import java.util.List;
import java.util.Locale;
import java.util.TreeMap;
import java.util.zip.ZipEntry;
import java.util.zip.ZipOutputStream;

final class Report {
    static File folder(Context c) { return new File(c.getCacheDir(), "report"); }

    static String app(Context c) {
        try {
            PackageInfo p = c.getPackageManager().getPackageInfo(c.getPackageName(), 0);
            return "BBQ Port " + p.versionName + " (build " + (Build.VERSION.SDK_INT >= 28 ? p.getLongVersionCode() : p.versionCode) + ")";
        } catch (PackageManager.NameNotFoundException e) { return "BBQ Port ?"; }
    }
    static String phone(Context c) {
        return Build.MANUFACTURER + " " + Build.MODEL + " (" + Build.DEVICE + "), " + (Build.VERSION.SDK_INT >= 31 ? Build.SOC_MANUFACTURER + " " + Build.SOC_MODEL : Build.HARDWARE) + ", Android " + Build.VERSION.RELEASE
                + " (" + Build.VERSION.SDK_INT + "), patch " + Build.VERSION.SECURITY_PATCH + ", " + Runtime.getRuntime().availableProcessors() + " cores, build " + Build.DISPLAY;
    }

    /* ---- why the app ended ---- */
    static List<ApplicationExitInfo> ends(Context c) {
        if (Build.VERSION.SDK_INT < 30) return Collections.emptyList();
        try { return ((ActivityManager) c.getSystemService(Context.ACTIVITY_SERVICE)).getHistoricalProcessExitReasons(c.getPackageName(), 0, 16); } catch (RuntimeException e) { return Collections.emptyList(); }
    }
    static String why(ApplicationExitInfo e) {
        switch (e.getReason()) {
            case ApplicationExitInfo.REASON_CRASH: return "crashed (Java)";
            case ApplicationExitInfo.REASON_CRASH_NATIVE: return "crashed (native)";
            case ApplicationExitInfo.REASON_ANR: return "stopped answering";
            case ApplicationExitInfo.REASON_LOW_MEMORY: return "ended by Android: memory ran out";
            case ApplicationExitInfo.REASON_SIGNALED: return "ended by signal " + e.getStatus();
            case ApplicationExitInfo.REASON_EXIT_SELF: return "closed itself (" + e.getStatus() + ")";
            case ApplicationExitInfo.REASON_USER_REQUESTED: return "closed by the user";
            case ApplicationExitInfo.REASON_USER_STOPPED: return "user stopped";
            case ApplicationExitInfo.REASON_EXCESSIVE_RESOURCE_USAGE: return "ended by Android: used too much";
            case ApplicationExitInfo.REASON_INITIALIZATION_FAILURE: return "could not start";
            default: return "reason " + e.getReason();
        }
    }
    /* When the game itself last ended badly, or 0. Phones without a report of their own for full memory say "signal 9"; that counts only for a game that was on the screen. */
    static long badEnd(Context c) {
        if (Build.VERSION.SDK_INT < 30) return 0;
        for (ApplicationExitInfo e : ends(c)) {
            if (!c.getPackageName().equals(e.getProcessName())) continue;
            int r = e.getReason();
            boolean front = e.getImportance() <= ActivityManager.RunningAppProcessInfo.IMPORTANCE_FOREGROUND;
            boolean bad = r == ApplicationExitInfo.REASON_CRASH || r == ApplicationExitInfo.REASON_CRASH_NATIVE || r == ApplicationExitInfo.REASON_ANR
                    || front && (r == ApplicationExitInfo.REASON_LOW_MEMORY || r == ApplicationExitInfo.REASON_SIGNALED && e.getStatus() == 9);
            return bad ? e.getTimestamp() : 0;      /* only the last time counts */
        }
        return 0;
    }

    /* ---- the zip ---- */
    static File make(Context c, String words, boolean saves) throws IOException {
        File root = c.getExternalFilesDir(null), dir = folder(c), zip = new File(dir, "BBQ-report-" + new SimpleDateFormat("yyyyMMdd-HHmmss", Locale.ROOT).format(new Date()) + ".zip");
        KitActivity.deleteTree(dir);
        dir.mkdirs();
        try (ZipOutputStream z = new ZipOutputStream(new FileOutputStream(zip))) {
            text(z, "report.txt", head(c, words, saves));
            File[] logs = Notes.folder(c).listFiles();
            if (logs != null) for (File f : logs) if (f.isFile()) file(z, "logs/" + f.getName(), f);
            text(z, "settings.txt", settings(root));
            text(z, "files.txt", files(root));
            if (Build.VERSION.SDK_INT >= 30) {
                int n = 0;
                for (ApplicationExitInfo e : ends(c)) {
                    if (n >= 6) break;
                    try (InputStream in = e.getTraceInputStream()) {
                        if (in == null) continue;
                        z.putNextEntry(new ZipEntry("ends/" + ++n + "-" + new SimpleDateFormat("yyyyMMdd-HHmmss", Locale.ROOT).format(new Date(e.getTimestamp())) + (e.getReason() == ApplicationExitInfo.REASON_CRASH_NATIVE ? ".pb" : ".txt")));
                        KitActivity.pipe(in, z);
                        z.closeEntry();
                    } catch (IOException ignored) { }
                }
            }
            /* Android gives an app only its own lines. */
            z.putNextEntry(new ZipEntry("android-log.txt"));
            try {
                Process p = new ProcessBuilder("logcat", "-d", "-v", "threadtime", "-t", "6000").redirectErrorStream(true).start();
                p.getOutputStream().close();
                try (InputStream in = p.getInputStream()) { KitActivity.pipe(in, z); }
            } catch (IOException e) { z.write(("no log: " + e).getBytes("UTF-8")); }
            z.closeEntry();
            if (saves) tree(z, "saves/", new File(root, "saves"));
        } catch (IOException e) { zip.delete(); throw e; }
        return zip;
    }

    private static String head(Context c, String words, boolean saves) {
        StringBuilder s = new StringBuilder();
        s.append(app(c)).append('\n').append(phone(c)).append('\n').append(new SimpleDateFormat("yyyy-MM-dd HH:mm:ss Z", Locale.ROOT).format(new Date())).append('\n').append(Notes.state(c)).append('\n');
        Display d = ((android.hardware.display.DisplayManager) c.getSystemService(Context.DISPLAY_SERVICE)).getDisplay(Display.DEFAULT_DISPLAY);
        DisplayMetrics m = new DisplayMetrics();
        d.getRealMetrics(m);
        s.append("screen ").append(m.widthPixels).append('x').append(m.heightPixels).append(", ").append(Math.round(d.getRefreshRate())).append(" Hz of");
        for (Display.Mode x : d.getSupportedModes()) s.append(' ').append(Math.round(x.getRefreshRate()));
        s.append("\ngame: ").append(InstallService.installed(c) ? InstallService.outdated(c) ? "set up by an older app" : InstallService.codeOutdated(c) ? "ready, but the update isn't finished" : "ready" : InstallService.unfinished(c) ? "set-up not finished" : "not set up");
        if (InstallService.error != null) s.append("; the set-up stopped: ").append(InstallService.error);
        s.append("\nsaved games: ").append(saves ? "included" : "left out by the player").append("\n\nWhat happened, in the player's words:\n").append(words == null || words.trim().isEmpty() ? "(nothing written)" : words.trim()).append("\n\nHow the app ended, newest first:\n");
        if (Build.VERSION.SDK_INT < 30) s.append("(Android tells this from version 11 on)\n");
        else for (ApplicationExitInfo e : ends(c))
            s.append(new SimpleDateFormat("yyyy-MM-dd HH:mm:ss", Locale.ROOT).format(new Date(e.getTimestamp()))).append("  ").append(e.getProcessName().endsWith(":launcher") ? "launcher" : "game").append("  ").append(why(e))
                    .append(", memory ").append(e.getPss() >> 10).append(" MB, importance ").append(e.getImportance()).append(e.getDescription() == null ? "" : ", " + e.getDescription()).append('\n');
        return s.toString();
    }

    /* The settings, without the folder the player's copy of the game was in. */
    private static String settings(File root) {
        StringBuilder s = new StringBuilder();
        for (String n : new String[]{"controls.ini", "performance.ini", "install.ini"}) {
            s.append("[").append(n).append("]\n");
            for (String l : new Ini(new File(root, "config/" + n)).lines()) { String k = Ini.keyOf(l); if (k != null && !k.equalsIgnoreCase("tree") && !k.equalsIgnoreCase("folder")) s.append(l).append('\n'); }
        }
        org.json.JSONObject all = new GamePrefs(root).read();      /* the game's own: its picture options only */
        s.append("[preferences.json]\nvideo = ").append(all == null ? "not there or not readable" : String.valueOf(all.opt("video"))).append('\n');
        return s.toString();
    }

    /* What is there and how big: shows a set-up that isn't whole. */
    private static String files(File root) {
        TreeMap<String, Long> all = new TreeMap<>();
        for (String n : new String[]{"play", "game", "saves", "buttons"}) sizes(new File(root, n), n, all);
        StringBuilder s = new StringBuilder();
        for (java.util.Map.Entry<String, Long> f : all.entrySet()) s.append(String.format(Locale.ROOT, "%12d  %s\n", f.getValue(), f.getKey()));
        return s.toString();
    }
    private static void sizes(File f, String name, TreeMap<String, Long> all) {
        File[] kids = f.listFiles();
        if (kids == null) { if (f.isFile()) all.put(name, f.length()); return; }
        for (File k : kids) sizes(k, name + "/" + k.getName(), all);
    }

    private static void text(ZipOutputStream z, String name, String s) throws IOException { z.putNextEntry(new ZipEntry(name)); z.write(s.getBytes("UTF-8")); z.closeEntry(); }
    private static void file(ZipOutputStream z, String name, File f) throws IOException {
        try (InputStream in = new FileInputStream(f)) { z.putNextEntry(new ZipEntry(name)); KitActivity.pipe(in, z); z.closeEntry(); }
    }
    private static void tree(ZipOutputStream z, String path, File dir) throws IOException {
        File[] kids = dir.listFiles();
        if (kids != null) for (File f : kids) if (f.isDirectory()) tree(z, path + f.getName() + "/", f); else file(z, path + f.getName(), f);
    }
}
