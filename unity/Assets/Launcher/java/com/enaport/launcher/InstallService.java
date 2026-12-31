/* InstallService - turns the player's own copy of the game into data this app can play, on the phone.
 *
 * Runs two native programs from this app's library folder: ena-stage (the game's code) and ena-convert (levels, pictures, sound banks). The second one asks for the bytes it needs
 * ("read <offset> <length> <name>") and this service reads them from the folder the player chose, so nothing big is copied first. The videos are turned into H.264 here (VideoConverter).
 * A foreground service with a wake lock, so it goes on with the screen off. Stopped or killed halfway, starting it again carries on. From an earlier port by the author.
 *
 * DELETE: every big original is deleted from the player's folder as soon as its converted copy is stored ("gone <name>"), the rest at the very end: what carrying on after a stop needs stays until then.
 *
 * The game's own DLLs stay in the app's private folder: after an update of the app its code is prepared again from them, in seconds, without the player's folder.
 *
 * GPL-3.0-or-later. */
package com.enaport.launcher;

import android.app.ActivityManager;
import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.app.Service;
import android.content.Context;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.content.pm.ServiceInfo;
import android.content.res.AssetManager;
import android.os.Build;
import android.os.IBinder;
import android.os.ParcelFileDescriptor;
import android.os.PowerManager;

import java.io.BufferedReader;
import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.InputStreamReader;
import java.io.OutputStream;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.nio.channels.FileChannel;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.List;
import java.util.Locale;
import java.util.Map;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.atomic.AtomicInteger;

public class InstallService extends Service {
    static final String AGAIN = "again", DELETE = "delete", CODE = "code", EXTRAS = "extras", STOP = "stop", CHANNEL = "install";
    static final String LEVELS = "level1,level2,level3,level4,level5,level6,level7,level8,level9,level10,level11";
    static final String FORMAT = "1";      /* one higher when the converted files change so that players have to set up again */

    /* What the launcher shows. */
    static volatile boolean running;
    static volatile int done, total;
    static volatile String step = "";
    static volatile String error;          /* why the last run ended badly, or null */
    static volatile boolean adding;        /* the Supporter Edition, for a game that is set up already */
    static volatile String extrasError;    /* the same for the Supporter Edition: the game itself is fine then */

    private volatile Process process;
    private volatile boolean stopping;

    private static final String ENDED = "Android ended the set-up, probably because memory ran out. Close other apps, then carry on", COPY = ": copy the game to the phone again";
    static File root(Context c) { return c.getExternalFilesDir(null); }
    static File marker(Context c) { return new File(root(c), "play/installed.txt"); }
    static File begun(Context c) { return new File(root(c), "play/setup-begun.txt"); }
    static File codeMarker(Context c) { return new File(root(c), "game/made-by.txt"); }
    static File originals(Context c) { return new File(c.getFilesDir(), "Managed"); }
    static boolean installed(Context c) { return marker(c).isFile(); }
    static boolean outdated(Context c) { return installed(c) && !FORMAT.equals(line(marker(c))); }
    static boolean unfinished(Context c) { return !installed(c) && begun(c).isFile(); }
    /* The app was updated since the game's code was prepared: both must come from the same version. */
    static boolean codeOutdated(Context c) { return installed(c) && !appBuild(c).equals(line(codeMarker(c))); }
    private static String line(File f) { try (BufferedReader r = new BufferedReader(new java.io.FileReader(f))) { return r.readLine(); } catch (IOException e) { return null; } }
    private static String appBuild(Context c) {
        try { return String.valueOf(c.getPackageManager().getPackageInfo(c.getPackageName(), 0).lastUpdateTime); } catch (PackageManager.NameNotFoundException e) { return "?"; }
    }

    @Override public IBinder onBind(Intent i) { return null; }

    @Override public int onStartCommand(Intent i, int flags, int id) {
        if (i == null || i.getBooleanExtra(STOP, false)) { halt(); if (!running) stopSelf(); return START_NOT_STICKY; }
        if (running) return START_NOT_STICKY;
        running = true; stopping = false; done = total = 0; step = "Preparing"; error = null;
        notes().createNotificationChannel(new NotificationChannel(CHANNEL, "Game setup", NotificationManager.IMPORTANCE_LOW));
        if (Build.VERSION.SDK_INT >= 29) startForeground(1, notification(), ServiceInfo.FOREGROUND_SERVICE_TYPE_DATA_SYNC);
        else startForeground(1, notification());
        boolean again = i.getBooleanExtra(AGAIN, false), code = i.getBooleanExtra(CODE, false), delete = i.getBooleanExtra(DELETE, false), extras = i.getBooleanExtra(EXTRAS, false);
        adding = extras; if (!code) extrasError = null;
        new Thread(() -> {
            PowerManager.WakeLock wake = ((PowerManager) getSystemService(POWER_SERVICE)).newWakeLock(PowerManager.PARTIAL_WAKE_LOCK, "enaport:install");
            wake.acquire(5 * 60 * 60 * 1000L);
            String bad;
            long t0 = System.currentTimeMillis();
            Notes.begin(this, extras ? "adding the Supporter Edition" : code ? "the code after an update" : again ? "set-up from the start" : unfinished(this) ? "set-up carries on" : "set-up");
            Notes.i("deleting the originals as it goes: " + delete);
            Thread watch = new Thread(() -> {      /* once a minute: how far, room, memory, heat */
                try { while (true) { Thread.sleep(60000); Notes.i(status() + "; " + Notes.state(this) + Notes.memory(process)); } } catch (InterruptedException ignored) { }
            }, "watch");
            watch.start();
            try { bad = extras ? addExtras() : code ? updateCode() : convert(again, delete); } catch (Exception e) { Notes.e("setup", e); bad = e.getMessage() != null ? e.getMessage() : e.toString(); }
            wake.release();
            watch.interrupt();
            if (stopping) bad = null;
            Notes.i("ended after " + (System.currentTimeMillis() - t0) / 1000 + " s: " + (stopping ? "stopped" : bad == null ? "ready" : bad) + "; " + Notes.state(this));
            if (extras) extrasError = bad; else error = bad;
            running = adding = false;
            stopForeground(STOP_FOREGROUND_REMOVE);
            if (!stopping && !code) notes().notify(2, base(extras ? bad == null ? "The Supporter Edition is ready" : "The Supporter Edition wasn't added" : bad == null ? "The game is ready to play" : "The game setup stopped").setAutoCancel(true).build());
            stopSelf();
        }, "install").start();
        return START_NOT_STICKY;
    }

    /* Android allows this kind of service six hours a day; what is done stays done. */
    @Override public void onTimeout(int id, int type) { halt(); }
    @Override public void onDestroy() { halt(); super.onDestroy(); }

    private void halt() { stopping = true; Process p = process; if (p != null) p.destroyForcibly(); }
    private NotificationManager notes() { return (NotificationManager) getSystemService(NOTIFICATION_SERVICE); }

    private File work() { return new File(getFilesDir(), "setup"); }
    private File unpackKit() throws IOException { File kit = new File(work(), "kit"); KitActivity.deleteTree(kit); unpack(getAssets(), "setup", kit); return kit; }

    private String updateCode() throws Exception {
        if (!new File(originals(this), "Assembly-CSharp.dll").isFile()) return "the game's code is gone: set up the game again";
        File kit = unpackKit();
        String bad = code(kit);
        if (bad == null && !stopping) helpers(kit);
        if (bad == null) KitActivity.deleteTree(work());
        return bad;
    }

    /* The game's code, from the player's DLLs in `originals`, and what else belongs to this version of the app. */
    private String code(File kit) throws Exception {
        File out = new File(work(), "game"), game = new File(root(this), "game"), play = new File(root(this), "play");
        KitActivity.deleteTree(out);
        String bad = run(cmd("libenastage.so", originals(this), new File(kit, "hot-assemblies.txt"), out, new File(kit, "ours"), "--sound", "--phone"), null, null, null, false);
        if (stopping) return null;
        if (bad != null) return bad.startsWith(ENDED) ? bad : "the game's code couldn't be prepared (" + bad + ")";
        game.mkdirs(); play.mkdirs();
        codeMarker(this).delete();
        for (File f : game.listFiles()) if (f.getName().endsWith(".dll")) f.delete();
        for (File f : out.listFiles()) copy(f, new File(game, f.getName()));
        copy(new File(kit, "hot-assemblies.txt"), new File(game, "list.txt"));
        copy(new File(kit, "hot-assemblies.txt"), new File(play, "list.txt"));
        for (String n : new String[]{"shaders", "shaders.txt"}) copy(new File(kit, n), new File(play, n));
        KitActivity.deleteTree(out);
        write(codeMarker(this), appBuild(this) + "\n");
        return null;
    }

    /* What helps the game draw less, from the finished files: "walls", the big surfaces of the models, with which it leaves out what stands behind something (Hide.cs), and "thin", simpler versions of the heaviest models for far away (Thin.cs). Without them everything is drawn in full, so a failure here stops nothing. */
    private void helpers(File kit) {
        for (String what : new String[]{"walls", "thin"}) {
            File play = new File(root(this), "play"), made = new File(work(), what), to = new File(play, what);
            try {
                String bad = null;
                for (int go = 1; go <= 3; go++) {      /* once in a long while the converter crashes as it starts (seen once in 40 and more starts); the next one works */
                    bad = finish(run(cmd("libenaconvert.so", what, play, new File(kit, "classdata.tpk"), made), null, null, null, false));
                    if (stopping) return;
                    if (bad == null) break;
                    Notes.w(what + ", try " + go + ": " + bad, null);
                }
                if (bad != null) { Notes.w(what + ": " + bad, null); to.delete(); continue; }
                copy(made, to);
                made.delete();
            } catch (Exception e) { Notes.w(what, e); to.delete(); }
        }
        if (!stopping) Music.lighten(this, new File(root(this), "play"), work());
    }

    /* Returns what went wrong, or null. */
    private String convert(boolean again, boolean delete) throws Exception {
        GameFolder from = GameFolder.saved(this, new Ini(new File(root(this), "config/install.ini")));
        if (from == null) return "the game folder can't be read any more: choose it again";
        Map<String, GameFolder.Entry> files = new HashMap<>();      /* by path in small letters */
        StringBuilder list = new StringBuilder();
        Map<String, GameFolder.Entry> top = from.list(from.id);
        collect(from, top, "", files, list);
        for (String n : ("globalgamemanagers,globalgamemanagers.assets,resources.assets,runtimeinitializeonloads.json,streamingassets/aa/catalog.json,streamingassets/aa/settings.json," + LEVELS).split(","))
            if (!files.containsKey(n)) return n + " is missing from the game folder" + COPY;

        long bytes = 0;
        for (GameFolder.Entry f : files.values()) bytes += f.size;
        GameFolder.Entry gg = files.get("globalgamemanagers"), l1 = files.get("level1");      /* their sizes tell the game's versions apart */
        Notes.i("the game folder: " + files.size() + " files, " + (bytes >> 20) + " MB, globalgamemanagers " + gg.size + ", level1 " + l1.size);

        File work = work(), videos = new File(work, "videos"), cache = new File(work, "cache"), play = new File(root(this), "play");
        File kit = unpackKit();
        Extras x = Extras.saved(this, new Ini(new File(root(this), "config/install.ini")));
        boolean dlc = x != null && x.both() && Extras.wanted(new Ini(new File(root(this), "config/install.ini")));
        if (again) { keepExtras(play, !dlc); KitActivity.deleteTree(play); KitActivity.deleteTree(videos); KitActivity.deleteTree(cache); KitActivity.deleteTree(originals(this)); }
        marker(this).delete();
        for (File f : new File[]{videos, cache, play, originals(this)}) if (!f.isDirectory() && !f.mkdirs()) return "no room for " + f.getName();
        write(begun(this), FORMAT + "\n");
        restoreExtras(play);

        /* The game's code: small, prepared first, so that a version we can't handle shows at once. */
        for (Map.Entry<String, GameFolder.Entry> k : from.list(top.get("Managed").id).entrySet()) {
            if (stopping) return null;
            if (!k.getValue().dir) from.copy(k.getValue(), new File(originals(this), k.getKey()));
        }
        if (!new File(originals(this), "Assembly-CSharp.dll").isFile()) return "Managed/Assembly-CSharp.dll is missing from the game folder" + COPY;
        String bad = code(kit);
        if (bad != null || stopping) return bad;
        from.copy(top.get("RuntimeInitializeOnLoads.json"), new File(play, "RuntimeInitializeOnLoads.json"));
        write(new File(play, "start.txt"), "Menu\n");

        File names = new File(work, "files.txt"), data = originals(this).getParentFile(), tpk = new File(kit, "classdata.tpk");
        write(names, list.toString());
        step = "Sound and texts";
        List<String> aa = cmd("libenaconvert.so", "aa", data, tpk, new File(play, "aa"), "--ask", names);
        if (delete) aa.add("--gone");
        bad = finish(run(aa, from, files, null, delete));
        if (bad != null || stopping) return bad;

        /* The clips of bundles that are already there are not listed any more. */
        step = "Reading the game"; done = total = 0;
        List<Clip> clips = new ArrayList<>();
        Map<String, Integer> alone = new HashMap<>();      /* files with nothing but videos in them, and how many of those are still to be converted */
        bad = finish(run(cmd("libenaconvert.so", "videos", data, tpk, LEVELS, "--have", play, "--videos", videos, "--ask", names), from, files, line -> {
            if (line.startsWith("alone ")) alone.put(line.substring(6).toLowerCase(Locale.ROOT), 0);
            if (!line.startsWith("video ")) return;
            String[] w = line.split(" ", 7);
            Clip c = new Clip(); c.file = w[1]; c.at = Long.parseLong(w[2]); c.size = Long.parseLong(w[3]); c.name = w[6];
            clips.add(c);
        }, false));
        if (bad != null || stopping) return bad;
        videos(from, files, clips, videos, delete ? alone : new HashMap<>());
        if (stopping) return null;
        if (delete) {
            StringBuilder left = new StringBuilder();
            for (String l : list.toString().split("\n")) if (files.containsKey(l.substring(l.indexOf(' ') + 1).toLowerCase(Locale.ROOT))) left.append(l).append('\n');
            write(names, left.toString());
        }

        step = "Levels and pictures"; done = total = 0;
        int jobs = effort()[0], memory = effort()[1];
        List<String> pack = cmd("libenaconvert.so", "pack", data, tpk, LEVELS, kit, play, "--astc", cache, "--videos", videos, "--quality", "10", "--jobs", jobs, "--memory", memory, "--tidy", "--resume", "--ask", names);
        if (delete) pack.add("--gone");
        bad = finish(run(pack, from, files, null, delete));
        if (bad != null || stopping) return bad;
        helpers(kit);
        if (stopping) return null;
        write(marker(this), FORMAT + "\n");
        begun(this).delete();
        /* The Supporter Edition last: if something is wrong with it, the game is ready all the same, and nothing more is deleted. */
        if (dlc && !Extras.added(this)) {
            extrasError = extras(kit, x);
            if (extrasError != null) Notes.w("Supporter Edition: " + extrasError, null);
            if (extrasError != null || stopping) return null;
        }
        KitActivity.deleteTree(work);
        if (delete) try { step = "Deleting the game files"; done = total = 0; from.delete(from.id); } catch (Exception e) { Notes.w("deleting the rest", e); }
        return null;
    }

    /* How many pictures at once, and how much memory for them (MB). */
    private int[] effort() {
        ActivityManager.MemoryInfo m = new ActivityManager.MemoryInfo();
        ((ActivityManager) getSystemService(ACTIVITY_SERVICE)).getMemoryInfo(m);
        long gb = m.totalMem >> 30;
        return new int[]{Math.max(1, Math.min(Runtime.getRuntime().availableProcessors() - 1, gb < 5 ? 3 : gb < 7 ? 4 : 7)), gb < 5 ? 200 : gb < 7 ? 300 : 500};
    }

    /* Setting up again empties `play`. The extras stay unless they are about to be converted again too. */
    private File kept() { return new File(root(this), "supporter-kept"); }
    private void keepExtras(File play, boolean keep) {
        if (!Extras.added(this)) return;
        if (!keep) { Extras.note(this).delete(); return; }
        File[] all = new File(play, "aa/" + Extras.BUNDLE).listFiles((d, n) -> n.startsWith("supportercontent") && n.endsWith(".bundle"));
        if (all != null) for (File f : all) { kept().mkdirs(); if (!f.renameTo(new File(kept(), f.getName()))) Notes.w("keeping " + f.getName() + " failed", null); }
    }
    private void restoreExtras(File play) {
        File[] all = kept().listFiles();
        if (all == null) return;
        File to = new File(play, "aa/" + Extras.BUNDLE);
        to.mkdirs();
        for (File f : all) if (!f.renameTo(new File(to, f.getName()))) Notes.w("bringing back " + f.getName() + " failed", null);
        kept().delete();
    }

    /* For a game that is set up already. */
    private String addExtras() throws Exception {
        if (!installed(this)) return "set up the game first";
        Extras x = Extras.saved(this, new Ini(new File(root(this), "config/install.ini")));
        if (x == null || !x.both()) return "its files can't be found any more: choose the folder again";
        String bad = extras(unpackKit(), x);
        if (bad == null && !stopping) KitActivity.deleteTree(work());
        return bad;
    }

    /* Checks the bonus files only owners have, converts the videos and pictures, then leaves the note that unlocks them in the game. */
    private String extras(File kit, Extras x) throws Exception {
        File play = new File(root(this), "play"), videos = new File(work(), "extras"), cache = new File(work(), "extras-pictures"), to = new File(play, "aa/" + Extras.BUNDLE + "/" + x.bundleName);
        Extras.note(this).delete();
        step = "Checking the bonus files"; done = 0;
        long all = 0;
        Map<String, Long> sizes = new HashMap<>();
        for (Map.Entry<String, GameFolder.Entry> e : x.bonus.entrySet()) { sizes.put(e.getKey(), e.getValue().size); all += e.getValue().size; }
        total = (int) (all >> 10);
        long[] read = {0};
        List<String> wrong = Bonus.missing(java.nio.file.Files.readAllLines(new File(kit, "supporter-files.txt").toPath()), sizes,
                n -> new ParcelFileDescriptor.AutoCloseInputStream(x.folder.open(x.bonus.get(n))), n -> { read[0] += n; done = (int) (read[0] >> 10); show(); return !stopping; });
        if (stopping) return null;
        Notes.i("bonus files: " + x.bonus.size() + " there, " + wrong.size() + " missing or changed" + (wrong.isEmpty() ? "" : ", for example " + wrong.get(0)));
        if (!wrong.isEmpty()) return (wrong.size() == 1 ? "a bonus file is" : wrong.size() + " bonus files are") + " missing or changed (" + wrong.get(0) + "). Copy the whole SupporterEdition folder from your PC again";
        if (!new String(java.nio.file.Files.readAllBytes(new File(play, "aa/catalog.json").toPath()), "UTF-8").contains(x.bundleName)) return "it belongs to another version of the game than the one set up here";

        if (!videos.isDirectory() && !videos.mkdirs()) return "no room for the videos";
        long have = 0;
        for (File f : videos.listFiles()) if (f.getName().endsWith(".mp4")) have += f.length(); else f.delete();      /* stopped halfway */
        long need = Math.max(EXTRAS_ROOM / 2, EXTRAS_ROOM - have), free = root(this).getUsableSpace();
        if (free < need) return String.format(Locale.getDefault(), "it needs about %.1f GB free, there are %.1f", need / 1073741824.0, free / 1073741824.0);

        step = "Supporter videos and pictures"; done = total = 0;
        String name = "StreamingAssets/aa/" + Extras.BUNDLE + "/" + x.bundleName;
        File names = new File(work(), "extras.txt");
        write(names, x.bundle.size + " " + name + "\n");
        Map<String, GameFolder.Entry> files = new HashMap<>();
        files.put(name.toLowerCase(Locale.ROOT), x.bundle);
        String bad = finish(run(cmd("libenaconvert.so", "supporter", originals(this).getParentFile(), new File(kit, "classdata.tpk"), to, "--astc", cache, "--videos", videos, "--quality", "10", "--jobs", effort()[0], "--memory", effort()[1], "--ask", names), x.folder, files, new Lines() {
            @Override public void take(String line) { }
            @Override public boolean clip(String n) { return film(videos, n); }
        }, false));
        if (stopping) return null;
        if (bad != null) return bad;
        write(Extras.note(this), "1\n");
        KitActivity.deleteTree(videos); KitActivity.deleteTree(cache);
        return null;
    }
    static final long EXTRAS_ROOM = 1600L << 20;      /* the converted videos and the bundle made from them, for a moment both */

    /* One video, which the converter has put there as <name>.webm. If this phone can't convert it, it stays as it is: it plays, slowly. */
    private boolean film(File dir, String name) {
        File f = new File(dir, name + ".webm");
        long t0 = System.currentTimeMillis();
        try (FileInputStream in = new FileInputStream(f)) {
            int n = VideoConverter.convert(in.getChannel(), 0, f.length(), dir, name, (pictures, of) -> !stopping, true);
            Notes.i("video " + name + ": " + n + " pictures in " + (System.currentTimeMillis() - t0) + " ms");
            return true;
        } catch (VideoConverter.Stopped e) { return false; }
        catch (Exception e) { Notes.w("video " + name + " stays as it is", e); return false; }
    }

    /* A converter that ends without the word "finished" did not finish, whatever its exit code. */
    private boolean finished;
    private String finish(String bad) { return bad == null && !finished && !stopping ? "the converter ended early" : bad; }

    /* All files but the code, by their path in the game's data folder. */
    private static void collect(GameFolder from, Map<String, GameFolder.Entry> dir, String path, Map<String, GameFolder.Entry> files, StringBuilder list) {
        for (Map.Entry<String, GameFolder.Entry> f : dir.entrySet()) {
            String n = path + f.getKey();
            if (!f.getValue().dir) { files.put(n.toLowerCase(Locale.ROOT), f.getValue()); list.append(f.getValue().size).append(' ').append(n).append('\n'); }
            else if (!n.equals("Managed")) collect(from, from.list(f.getValue().id), n + "/", files, list);
        }
    }

    private static final class Clip { String file, name; long at, size; }

    /* A clip this phone can't convert stays as it was: it plays, slowly and without its see-through parts.
     * alone: files to delete once all their clips are converted; one with a clip that stays is still needed. */
    private void videos(GameFolder from, Map<String, GameFolder.Entry> files, List<Clip> clips, File to, Map<String, Integer> alone) throws Exception {
        step = "Videos"; done = 0;
        long all = 0;
        for (Clip c : clips) all += c.size;
        total = (int) (all >> 10);
        for (File f : to.listFiles()) if (f.getName().endsWith(".part")) f.delete();
        Map<String, Long> big = new HashMap<>();
        for (Clip c : clips) { String f = c.file.toLowerCase(Locale.ROOT); big.merge(f, c.size, Long::sum); alone.computeIfPresent(f, (k, n) -> n + 1); }
        clips.sort(java.util.Comparator.comparingLong((Clip c) -> big.get(c.file.toLowerCase(Locale.ROOT))).thenComparing(c -> c.file));      /* small files first: deleting them makes room for the big ones */
        for (String f : new ArrayList<>(alone.keySet())) if (alone.get(f) == 0) drop(from, files, f);
        int[] at = {0};
        AtomicInteger failed = new AtomicInteger();
        ExecutorService pool = Executors.newFixedThreadPool(2);
        for (Clip c : clips) pool.execute(() -> {
            if (stopping) return;
            long t0 = System.currentTimeMillis();
            int kb = (int) (c.size >> 10), n = 0;
            long[] seen = {0};
            String file = c.file.toLowerCase(Locale.ROOT);
            if (!converted(to, c.name))
                try (ParcelFileDescriptor fd = from.open(files.get(file)); FileInputStream in = new FileInputStream(fd.getFileDescriptor())) {
                    n = VideoConverter.convert(in.getChannel(), c.at, c.size, to, c.name, (pictures, of) -> {
                        if (pictures > 0) { long before = seen[0] * kb / of; seen[0] += pictures; progress(at, (int) (seen[0] * kb / of - before)); }
                        return !stopping;
                    });
                } catch (VideoConverter.Stopped e) { return; }
                catch (Exception e) { failed.incrementAndGet(); Notes.w("video " + c.name + " stays as it is", e); }
            if (n == 0) progress(at, kb);
            synchronized (alone) {
                if (alone.containsKey(file) && converted(to, c.name)) try {
                    if (n > 0) for (boolean split : new boolean[]{true, false}) { File f = VideoConverter.target(to, c.name, split); if (f.isFile()) try (java.io.RandomAccessFile o = new java.io.RandomAccessFile(f, "rw")) { o.getFD().sync(); } }
                    if (alone.merge(file, -1, Integer::sum) == 0) drop(from, files, file);
                } catch (IOException e) { Notes.w("storing " + c.name, e); }      /* then its original stays */
            }
            Notes.i("video " + c.name + ": " + n + " pictures in " + (System.currentTimeMillis() - t0) + " ms");
        });
        pool.shutdown();
        while (!pool.awaitTermination(1, TimeUnit.SECONDS)) { }
        if (failed.get() > 0) Notes.w(failed.get() + " of " + clips.size() + " videos could not be converted", null);
    }
    private static boolean converted(File to, String clip) { return VideoConverter.target(to, clip, true).isFile() || VideoConverter.target(to, clip, false).isFile(); }

    /* An original that isn't needed any more. If deleting fails it only costs space. */
    private static void drop(GameFolder from, Map<String, GameFolder.Entry> files, String name) {
        GameFolder.Entry e;
        synchronized (files) { e = files.remove(name); }
        try { if (e != null) { from.delete(e.id); Notes.i("deleted " + name); } } catch (Exception x) { Notes.w("deleting " + name, x); }
    }
    private void progress(int[] at, int more) { synchronized (at) { at[0] = Math.min(total, at[0] + more); done = at[0]; } show(); }

    private List<String> cmd(String program, Object... args) {
        List<String> l = new ArrayList<>();
        l.add(new File(getApplicationInfo().nativeLibraryDir, program).getPath());
        for (Object a : args) l.add(a instanceof File ? ((File) a).getPath() : String.valueOf(a));
        return l;
    }

    private interface Lines { void take(String line); default boolean clip(String name) { return false; } }

    /* Runs a converter, answers what it asks and reads its progress. Returns what went wrong, or null. */
    private String run(List<String> command, GameFolder from, Map<String, GameFolder.Entry> files, Lines lines, boolean delete) throws Exception {
        ProcessBuilder pb = new ProcessBuilder(command).redirectErrorStream(true);
        pb.environment().put("TMPDIR", getCacheDir().getPath());
        pb.environment().put("HOME", getFilesDir().getPath());
        /* Hexadecimal. 1 GB at most: enough with twice the memory for pictures (0.75 is not). The other two make the program clean up sooner instead of growing up to that. Measured: docs/STATUS.md */
        pb.environment().put("DOTNET_GCHeapHardLimit", "0x40000000");
        pb.environment().put("DOTNET_GCgen0size", "0x2000000");
        pb.environment().put("DOTNET_GCConserveMemory", "5");
        if (stopping) return null;
        finished = false;
        Process p = process = pb.start();
        Map<String, ParcelFileDescriptor> open = new HashMap<>();
        Map<String, FileChannel> channels = new HashMap<>();
        OutputStream to = p.getOutputStream();
        String bad = null, last = "";
        try (BufferedReader r = new BufferedReader(new InputStreamReader(p.getInputStream(), "UTF-8"))) {
            for (String line; (line = r.readLine()) != null; ) {
                if (line.startsWith("read ")) {
                    String[] w = line.split(" ", 4);
                    long at = Long.parseLong(w[1]);
                    int n = Integer.parseInt(w[2]);
                    String name = w[3].toLowerCase(Locale.ROOT);
                    ByteBuffer b = ByteBuffer.allocate(4 + n).order(ByteOrder.LITTLE_ENDIAN);
                    b.position(4);
                    int got = -1;
                    try {
                        FileChannel ch = channels.get(name);
                        if (ch == null) { ParcelFileDescriptor fd = from.open(files.get(name)); open.put(name, fd); channels.put(name, ch = new FileInputStream(fd.getFileDescriptor()).getChannel()); }
                        while (b.hasRemaining()) { int k = ch.read(b, at + b.position() - 4); if (k <= 0) break; }
                        if (!b.hasRemaining()) got = n;
                    } catch (Exception e) { Notes.w("reading " + name, e); }
                    b.putInt(0, got);
                    to.write(b.array(), 0, got < 0 ? 4 : 4 + n);
                    to.flush();
                    continue;
                }
                if (line.startsWith("clip ")) {
                    to.write(ByteBuffer.allocate(4).order(ByteOrder.LITTLE_ENDIAN).putInt(lines != null && lines.clip(line.substring(5)) ? 1 : 0).array());
                    to.flush();
                    continue;
                }
                if (line.startsWith("progress ")) {
                    String[] w = line.split(" ");
                    done = Integer.parseInt(w[1]); total = Integer.parseInt(w[2]);
                    show();
                    continue;
                }
                if (line.startsWith("gone ")) {
                    if (!delete) continue;
                    String name = line.substring(5).toLowerCase(Locale.ROOT);
                    channels.remove(name);
                    ParcelFileDescriptor fd = open.remove(name);
                    if (fd != null) fd.close();
                    drop(from, files, name);
                    continue;
                }
                if (lines != null) lines.take(line);
                last = line;
                Notes.i(line);
                if (line.equals("finished")) finished = true;
                else if (line.startsWith("error ")) bad = line.substring(6);
                else if (line.regionMatches(true, 0, "Unhandled exception", 0, 19))      /* the phone writes it with a capital E */
                    bad = line.substring(line.indexOf(':') + 1).trim();
            }
        } catch (IOException e) { if (!stopping) { p.destroyForcibly(); throw e; } }
        finally { for (ParcelFileDescriptor fd : open.values()) try { fd.close(); } catch (IOException ignored) { } }
        int code = p.waitFor();
        process = null;
        if (code == 0 && bad == null) return null;
        if (bad == null && (code == 137 || code == 9)) return ENDED;
        return bad != null ? bad : "the converter stopped (" + code + "): " + last;
    }

    private static void write(File f, String s) throws IOException { try (OutputStream o = new FileOutputStream(f)) { o.write(s.getBytes("UTF-8")); } }
    private static void copy(File a, File b) throws IOException { try (InputStream in = new FileInputStream(a); OutputStream o = new FileOutputStream(b)) { KitActivity.pipe(in, o); } }

    /* A folder of the APK's assets, as files: the converters are separate programs and can't read them in place. */
    private static void unpack(AssetManager am, String path, File to) throws IOException {
        String[] kids = am.list(path);
        if (kids != null && kids.length > 0) { to.mkdirs(); for (String k : kids) unpack(am, path + "/" + k, new File(to, k)); return; }
        try (InputStream in = am.open(path); OutputStream o = new FileOutputStream(to)) { KitActivity.pipe(in, o); }
    }

    private Notification.Builder base(String title) {
        return new Notification.Builder(this, CHANNEL).setSmallIcon(android.R.drawable.stat_sys_download).setContentTitle(title)
                .setContentIntent(PendingIntent.getActivity(this, 0, new Intent(this, LauncherActivity.class), PendingIntent.FLAG_IMMUTABLE));
    }
    static String status() { int d = done, t = total; return step + (t == 0 ? "…" : ": " + (int) (d * 100L / t) + "%"); }
    private long shown;
    private synchronized void show() { long now = System.currentTimeMillis(); if (now - shown > 1000) { shown = now; notes().notify(1, notification()); } }
    private Notification notification() {
        int d = done, t = total;
        return base(adding ? "Adding the Supporter Edition" : "Setting up the game").setOngoing(true).setOnlyAlertOnce(true).setProgress(t, d, t == 0).setContentText(status()).build();
    }
}
