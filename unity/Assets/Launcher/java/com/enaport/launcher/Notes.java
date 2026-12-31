/* Notes - the launcher's own log: <files>/logs/setup-<date>.txt, one per run of the set-up, the newest five are kept. Every line also goes to Android's log. Part of what Report sends. GPL-3.0-or-later. */
package com.enaport.launcher;

import android.app.ActivityManager;
import android.content.Context;
import android.content.Intent;
import android.content.IntentFilter;
import android.os.Build;
import android.os.StatFs;
import android.util.Log;

import java.io.BufferedReader;
import java.io.File;
import java.io.FileReader;
import java.io.FileWriter;
import java.io.IOException;
import java.text.SimpleDateFormat;
import java.util.Arrays;
import java.util.Date;
import java.util.Locale;

final class Notes {
    static final String TAG = "EnaSetup";
    private static File file;
    private static final SimpleDateFormat CLOCK = new SimpleDateFormat("HH:mm:ss.SSS", Locale.ROOT);

    static File folder(Context c) { return new File(c.getExternalFilesDir(null), "logs"); }

    static synchronized void begin(Context c, String kind) {
        File dir = folder(c);
        dir.mkdirs();
        File[] old = dir.listFiles((d, n) -> n.startsWith("setup-"));
        if (old != null) { Arrays.sort(old); for (int i = 0; i < old.length - 4; i++) old[i].delete(); }
        file = new File(dir, "setup-" + new SimpleDateFormat("yyyyMMdd-HHmmss", Locale.ROOT).format(new Date()) + ".txt");
        i(Report.app(c) + ", " + new SimpleDateFormat("yyyy-MM-dd Z", Locale.ROOT).format(new Date()) + ": " + kind);
        i(Report.phone(c));
        i(state(c));
    }

    /* A line from outside a set-up: into this run's log, or a new one. */
    static synchronized void note(Context c, String s) { if (file == null) begin(c, "a note"); i(s); }
    static void i(String s) { Log.i(TAG, s); add(s); }
    static void w(String s, Throwable t) { Log.w(TAG, s, t); add("WARNING " + s + (t == null ? "" : "\n" + Log.getStackTraceString(t))); }
    static void e(String s, Throwable t) { Log.e(TAG, s, t); add("ERROR " + s + (t == null ? "" : "\n" + Log.getStackTraceString(t))); }

    private static synchronized void add(String s) {
        if (file == null || file.length() > (4 << 20)) return;
        try (FileWriter w = new FileWriter(file, true)) { w.write(CLOCK.format(new Date()) + " " + s + "\n"); } catch (IOException ignored) { }
    }

    /* Room, memory and heat now. */
    static String state(Context c) {
        ActivityManager.MemoryInfo m = new ActivityManager.MemoryInfo();
        ((ActivityManager) c.getSystemService(Context.ACTIVITY_SERVICE)).getMemoryInfo(m);
        Intent b = c.registerReceiver(null, new IntentFilter(Intent.ACTION_BATTERY_CHANGED));
        return String.format(Locale.ROOT, "%.1f GB of storage free, memory %d of %d MB free%s, battery %d %% at %.1f C%s", new StatFs(c.getExternalFilesDir(null).getPath()).getAvailableBytes() / 1073741824.0,
                m.availMem >> 20, m.totalMem >> 20, m.lowMemory ? " (low)" : "", b == null ? -1 : b.getIntExtra("level", -1), b == null ? 0 : b.getIntExtra("temperature", 0) / 10.0,
                Build.VERSION.SDK_INT < 29 ? "" : ", slowed by heat: " + ((android.os.PowerManager) c.getSystemService(Context.POWER_SERVICE)).getCurrentThermalStatus() + " of 6");
    }

    /* The memory a program of ours holds now and held at most. Its number is only in its text form. */
    static String memory(Process p) {
        java.util.regex.Matcher m = p == null ? null : java.util.regex.Pattern.compile("pid=(\\d+)").matcher(p.toString());
        if (m == null || !m.find()) return "";
        StringBuilder s = new StringBuilder();
        try (BufferedReader r = new BufferedReader(new FileReader("/proc/" + m.group(1) + "/status"))) {
            for (String l; (l = r.readLine()) != null; ) if (l.startsWith("VmHWM") || l.startsWith("VmRSS")) s.append(l.startsWith("VmHWM") ? ", converter at most " : ", now ").append(Long.parseLong(l.replaceAll("\\D", "")) >> 10).append(" MB");
        } catch (IOException | NumberFormatException e) { return ""; }
        return s.toString();
    }
}
