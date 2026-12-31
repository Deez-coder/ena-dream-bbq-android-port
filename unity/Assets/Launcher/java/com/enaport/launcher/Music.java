package com.enaport.launcher;

import android.content.Context;
import java.io.File;

/*
 * Music that takes half the work to play, for a level with many layers of it at once (Uncanny Streets Bright: 27, a tenth of a weak phone's work there). Its sound bank is repacked from Vorbis into
 * FMOD's own ADPCM, once, with the FMOD library that is in the app anyway: tools/music/music.cpp. About 80 MB more. Without it the game plays the old file, so a failure here stops nothing. GPL-3.0-or-later.
 */
final class Music {
    private static final String[] BANKS = {"01_UncannyBrightMusic.bank"};
    private static final long ROOM = 500L << 20;      /* old and new are there together for a moment, and the phone keeps some */

    static native String repack(String from, String to, String scraps, int threads);

    static void lighten(Context c, File play, File work) {
        File mark = new File(c.getFilesDir(), "music-tried.txt");      /* there while it works: if this process dies of it, it isn't tried again */
        try {
            File[] groups = new File(play, "aa/banks").listFiles();
            if (groups == null) return;
            for (File g : groups) for (String n : BANKS) {
                File f = new File(g, n), made = new File(g, n + ".part");
                made.delete();
                if (!f.isFile()) continue;
                if (light(f)) { Notes.i("music " + n + ": repacked already"); continue; }
                if (mark.exists()) { Notes.w("music: left as it is, the last try ended badly", null); return; }
                if (g.getUsableSpace() < ROOM) { Notes.w("music: left as it is, too little room", null); return; }
                work.mkdirs();
                if (!mark.createNewFile()) return;
                long t0 = System.currentTimeMillis();
                String said;
                System.loadLibrary("fmod");
                Class<?> fmod = Class.forName("org.fmod.FMOD");      /* FMOD's Java part comes with the app, not with this source */
                fmod.getMethod("init", Context.class).invoke(null, c.getApplicationContext());
                try {
                    System.loadLibrary("music");
                    said = repack(f.getPath(), made.getPath(), work.getPath(), Math.max(2, Math.min(4, Runtime.getRuntime().availableProcessors() / 2)));
                } finally { fmod.getMethod("close").invoke(null); }
                if (said.startsWith("ok ") && !made.renameTo(f)) said = "can't put it in its place";
                if (said.startsWith("ok ")) Notes.i("music " + n + ": " + said + ", " + (System.currentTimeMillis() - t0) / 1000 + " s"); else { made.delete(); Notes.w("music " + n + ": " + said, null); }
                mark.delete();
            }
        } catch (Exception | LinkageError e) { mark.delete(); Notes.w("music", e); }
    }

    /* Whether the sounds in this bank are FADPCM (16) by now: the kind stands 24 bytes into the sound part, whose place is in the bank's head. */
    private static boolean light(File f) throws java.io.IOException {
        try (java.io.RandomAccessFile r = new java.io.RandomAccessFile(f, "r")) {
            byte[] b = new byte[(int) Math.min(4 << 20, r.length())];
            r.readFully(b);
            for (int i = 0; i + 28 < b.length; i++) if (b[i] == 'F' && b[i + 1] == 'S' && b[i + 2] == 'B' && b[i + 3] == '5') return b[i + 24] == 16;
            return false;
        }
    }
}
