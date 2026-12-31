/* LauncherActivity - what opens from the app's icon: set the game up from the player's own files, then play. The look is the launcher UI kit's (KitActivity). GPL-3.0-or-later. */
package com.enaport.launcher;

import android.content.Intent;
import android.content.pm.PackageManager;
import android.net.Uri;
import android.os.Build;
import android.widget.Button;
import android.widget.LinearLayout;
import android.widget.ProgressBar;
import android.widget.TextView;

import java.io.File;
import java.util.Locale;

public class LauncherActivity extends KitActivity {
    static final int REQ_FOLDER = 1, REQ_SAVE = 3, REQ_EXTRAS = 4;
    static final double NEED = 6, NEED_DELETE = 3;      /* GB free to start with; tools/setup/serve.py measures them */

    File root, config;
    String words = "";      /* what the player wrote about the problem */

    @Override protected void onCreate(android.os.Bundle b) {
        root = getExternalFilesDir(null);                  /* before super.onCreate: it draws the first page */
        config = new File(root, "config");
        config.mkdirs();
        Thread.UncaughtExceptionHandler android = Thread.getDefaultUncaughtExceptionHandler();
        if (b == null) Thread.setDefaultUncaughtExceptionHandler((t, e) -> { Notes.begin(getApplicationContext(), "the launcher crashed"); Notes.e("in " + t.getName(), e); if (android != null) android.uncaughtException(t, e); });
        super.onCreate(b);
    }

    @Override protected String title() { return "BBQ Port"; }
    @Override protected String subtitle() { return appVersion() + " (build " + appCode() + ") · uses your own copy of the game"; }
    @Override protected String[] tabs() { return new String[]{"Game", "Controls", "Graphics", "Help", "About"}; }
    @Override protected void buildPage(int t) { if (t == 0) gamePage(); else if (t == 1) controlsPage(); else if (t == 2) graphicsPage(); else if (t == 3) helpPage(); else aboutPage(); }

    Ini install() { return new Ini(new File(config, "install.ini")); }

    void gamePage() {
        boolean busy = InstallService.running, have = InstallService.installed(this) && !busy, old = InstallService.outdated(this), code = InstallService.codeOutdated(this);
        LinearLayout card = card();
        card.addView(text("ENA: Dream BBQ", 20, TEXT, true));
        card.addView(space(12));
        card.addView(statusLine("Game", have ? old || code ? "needs an update" : "ready" : busy ? "setting up" : "not set up yet", have && !old && !code ? OK : WARN));
        if (have && Extras.added(this)) card.addView(statusLine(DLC, "added", OK));
        if (have && !old) {
            card.addView(space(16));
            /* After an update of the app the game's code has to be prepared again: seconds. */
            if (code) { card.addView(text("The app was updated. The game needs one short step, about a minute.", 13, DIM, false)); card.addView(space(8)); if (InstallService.error != null) card.addView(warning("It stopped: " + InstallService.error)); }
            Button play = button(code ? "Finish the update" : "▶  Play", ACCENT);
            play.setTextSize(18);
            if (code) play.setOnClickListener(v -> start(InstallService.CODE, false));
            else play.setOnClickListener(v -> play());
            card.addView(play, fullWidth(56));
        }
        content.addView(card);
        if (!busy) crashCard();
        if (busy) progressCard(); else if (!have || old) setupCard(); else { if (!code) extrasCard(); setupCard(); }
    }

    /* Starts the game, or brings it back; after a start that failed it asks first. */
    void play() { if (starting || !failedStart()) launch(); }
    private boolean starting, front;      /* starting: the game was asked for and hasn't covered this page yet */

    /* Unity takes its command line from the extra "unity"; it only counts for a fresh start. Before a fresh start with Vulkan a mark
     * is left, which the game takes away once it runs well or when the player leaves it (GameStart.cs). */
    private void launch() {
        Intent i = new Intent().setClassName(this, "com.unity3d.player.UnityPlayerActivity");
        boolean gles = gles();
        if (gles) i.putExtra("unity", "-force-gles32");
        if (gameProcess() == 0) {
            if (gles) mark().delete();
            else try { config.mkdirs(); mark().createNewFile(); } catch (java.io.IOException e) { Notes.e("no mark for this start", e); }
        }
        starting = true;
        startActivity(i);
    }
    private File mark() { return new File(config, "starting.txt"); }
    private boolean gles() { return "gles".equals(new Ini(new File(config, "performance.ini")).get("api", "vulkan")); }

    /* The mark is still there and the game is gone: it did not start. Asks once what to do, and never switches by itself. True = it asked. */
    private boolean failedStart() {
        if (!mark().exists() || gameProcess() != 0) return false;
        mark().delete();
        if (gles()) return false;
        String how = "";
        for (android.app.ApplicationExitInfo e : Report.ends(this)) if (getPackageName().equals(e.getProcessName())) { how = " (Android: " + Report.why(e) + ")"; break; }
        Notes.note(this, "the game didn't start properly with Vulkan" + how);
        new android.app.AlertDialog.Builder(this).setTitle("The game didn't start properly")
                .setMessage("This phone's graphics driver may not get along with Vulkan. OpenGL can be tried instead. You can change it back under Graphics.")
                .setPositiveButton("Try OpenGL", (d, w) -> {
                    new Ini(new File(config, "performance.ini")).set("api", "gles");
                    Notes.note(this, "the player switched to OpenGL");
                    if (tab == 2) show(tab);
                    launch();
                })
                .setNeutralButton("Try again", (d, w) -> launch()).setNegativeButton("Cancel", null).show();
        return true;
    }
    @Override protected void onResume() {
        super.onResume();
        front = true; starting = false;
        /* A game that just crashed can still be listed for a moment: look once more. */
        if (!failedStart() && mark().exists()) content.postDelayed(() -> { if (front && !starting) failedStart(); }, 2000);
    }
    @Override protected void onPause() { super.onPause(); front = false; starting = false; }

    /* The game looks for this file once, when it starts (Check.cs). */
    void pictureTest(String kind) {
        int game = gameProcess();
        if (!kind.equals("here") && game != 0) {      // the tour needs a fresh start: it keeps its saves apart from the player's
            new android.app.AlertDialog.Builder(this).setTitle("The game is still open").setMessage("It has to be closed for this test. Anything since your last save is lost.")
                .setNegativeButton("Cancel", null).setPositiveButton("Close it and test", (d, w) -> {
                    int now = gameProcess(); if (now != 0) android.os.Process.killProcess(now);
                    mark().delete();      /* we ended it: not a failed start */
                    content.postDelayed(() -> askTest(kind), 1200);
                }).show();
            return;
        }
        askTest(kind);
    }
    void askTest(String kind) {
        try { config.mkdirs(); try (java.io.FileWriter w = new java.io.FileWriter(new File(config, "picture-test.txt"))) { w.write(kind); } } catch (java.io.IOException e) { Notes.e("the picture test can't be asked for", e); return; }
        play();
    }
    /* The game's process, 0 if it isn't there. The launcher has one of its own. */
    int gameProcess() {
        java.util.List<android.app.ActivityManager.RunningAppProcessInfo> l = ((android.app.ActivityManager) getSystemService(ACTIVITY_SERVICE)).getRunningAppProcesses();
        if (l != null) for (android.app.ActivityManager.RunningAppProcessInfo p : l) if (p.processName.equals(getPackageName())) return p.pid;
        return 0;
    }

    void progressCard() {
        LinearLayout c = card();
        c.addView(header(InstallService.adding ? "Converting the DLC" : "Setting up the game"));
        TextView line = text("Preparing…", 15, TEXT, false);
        ProgressBar bar = new ProgressBar(this, null, android.R.attr.progressBarStyleHorizontal);
        bar.setProgressTintList(android.content.res.ColorStateList.valueOf(ACCENT2));
        c.addView(line);
        c.addView(space(6));
        c.addView(bar, fullWidth(12));
        c.addView(space(8));
        c.addView(text("This takes a while, and the phone gets warm. You can use other apps or turn the screen off meanwhile. It is fastest while this page is open.", 13, DIM, false));
        c.addView(space(10));
        Button stop = button("Stop", CARD2);
        stop.setOnClickListener(v -> confirm("Stop setting up? You can carry on later from where it was.", "Stop",
                () -> startService(new Intent(this, InstallService.class).putExtra(InstallService.STOP, true))));
        c.addView(stop, fullWidth(48));
        content.addView(c);
        bar.post(new Runnable() {
            @Override public void run() {
                if (!bar.isAttachedToWindow()) return;          /* the page was redrawn */
                if (!InstallService.running) { show(tab); return; }
                int d = InstallService.done, t = InstallService.total;
                bar.setIndeterminate(t == 0);
                bar.setMax(t); bar.setProgress(d);
                line.setText(InstallService.status());
                bar.postDelayed(this, 500);
            }
        });
    }

    void setupCard() {
        LinearLayout c = card();
        boolean unfinished = InstallService.unfinished(this), old = InstallService.outdated(this), again = InstallService.installed(this) && !old;
        c.addView(header(unfinished ? "Carry on setting up" : old || again ? "Set up the game again" : "Set up the game"));
        c.addView(text(again ? "Converts the game once more, from your PC copy of it on this phone. Only needed if something is wrong with it. Your saves are kept."
                : "You need your own PC copy of ENA: Dream BBQ. Copy the whole folder \"ENA Dream BBQ\" to this phone, for example into Download, and choose it here. Nothing is sent anywhere.", 13, DIM, false));
        if (old) { c.addView(space(6)); c.addView(warning("This version of the app converts the game differently, so it has to be set up once more, from the same PC files. Your saves are kept.")); }
        if (InstallService.error != null) { c.addView(space(6)); c.addView(warning("It stopped: " + InstallService.error)); }
        c.addView(space(10));

        GameFolder src = GameFolder.saved(this, install());
        if (src != null && !src.exists()) src = null;
        c.addView(statusLine("Game folder", src != null ? "found" : "not chosen", src != null ? OK : WARN));
        if (src != null) c.addView(text(src.label(), 11, DIM, false));
        c.addView(space(6));
        Button pick = button(src == null ? "Choose the game folder…" : "Choose another folder…", src == null && !again ? ACCENT2 : CARD2);
        pick.setOnClickListener(v -> confirm("Open the game's own folder (for example Download, then ENA: Dream BBQ), then tap \"Use this folder\". Android doesn't allow choosing Download itself.", "Choose",
                () -> startActivityForResult(new Intent(Intent.ACTION_OPEN_DOCUMENT_TREE)
                        .addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION | Intent.FLAG_GRANT_WRITE_URI_PERMISSION | Intent.FLAG_GRANT_PERSISTABLE_URI_PERMISSION), REQ_FOLDER)));
        c.addView(pick, fullWidth(48));
        if (src == null) { content.addView(c); return; }
        boolean room = extrasLines(c);

        c.addView(space(8));
        Ini ini = install();
        c.addView(toggle(ini, "delete", "Delete the game files as it goes", "on", "off", "off",
                "You then don't need room for the game twice. Each original file is deleted from this phone once its converted copy is stored. If something goes wrong partway, you may have to copy the game to the phone again."));
        boolean del = "on".equals(ini.get("delete", "off"));
        double need = (del ? NEED_DELETE : NEED) + (room ? 0.5 : 0), free = new android.os.StatFs(root.getPath()).getAvailableBytes() / 1073741824.0;
        c.addView(statusLine("Free space", String.format(Locale.getDefault(), "%.1f GB", free), unfinished || free >= need ? DIM : WARN));
        if (!unfinished && free < need) c.addView(warning(String.format(Locale.getDefault(), "It needs about %.1f GB free", need) + (del ? "." : String.format(Locale.getDefault(), ", or %.1f GB with the switch above on.", NEED_DELETE + (room ? 0.5 : 0)))));
        c.addView(space(8));
        Button go = button(unfinished ? "Carry on" : again ? "Set up the game again" : "Set up the game", again ? CARD2 : ACCENT);
        String where = src.label();
        go.setTextSize(18);
        go.setOnClickListener(v -> {
            boolean d = "on".equals(install().get("delete", "off"));
            String files = !d ? "" : "The game files in " + where + " will be deleted from this phone as they are converted. This can't be undone. Your copy on the PC is not touched."
                    + ("both".equals(Extras.seen(install())) && !Extras.wanted(install()) ? "\n\nThe DLC is switched off. If its files are in that folder, they are deleted too, and you would have to copy them again to add it later." : "")
                    + ("bundle".equals(Extras.seen(install())) && !Extras.added(this) ? "\n\nDo you own the DLC? Its \"supportercontent\" file is in that folder and is deleted too. To add the DLC later you would have to copy that file again." : "");
            if (again || old) confirm("Set up the game again from the start? You can't play until it is done. Close the game first if it is open. Your saves are kept." + (d ? "\n\n" + files : ""), d ? "Delete as it goes" : "Set up again", () -> start(InstallService.AGAIN, d));
            else if (d) confirm(files, "Delete as it goes", () -> start(null, true));
            else start(null, false);
        });
        c.addView(go, fullWidth(56));
        content.addView(c);
    }

    static final String DLC = "Supporter Edition (DLC)", DLC_FILES = "Copy two things from your PC into one folder on this phone: the folder \"SupporterEdition\", and the file that starts with \"supportercontent\" from ENA-4-DreamBBQ_Data/StreamingAssets/aa/StandaloneWindows64. A copy of the whole game folder works too.";

    /* The DLC while setting up. Most players don't own it: missing is nothing to worry about. Returns whether it will be converted too. */
    boolean extrasLines(LinearLayout c) {
        Ini ini = install();
        String seen = Extras.seen(ini);
        boolean both = seen.equals("both"), part = seen.equals("bonus"), added = Extras.added(this);
        c.addView(space(8));
        c.addView(statusLine(DLC, both ? "found" : part ? "not complete" : added ? "added before" : "not found", both || added ? OK : DIM));
        if (both) {
            c.addView(toggle(ini, "convert_dlc", "Convert the DLC too", "on", "off", "on", "Its videos, pictures and collectables. You can also add it later, without setting up the whole game again."));
            return Extras.wanted(ini);
        }
        if (added) return false;
        c.addView(text(part ? "Its bonus files are there, but the file with its videos is missing (supportercontent….bundle, in the game's data folder). The game works without it."
                : "That's fine: the game doesn't need it. If you own it, choose its files here, or add it later.", 13, DIM, false));
        c.addView(space(6));
        c.addView(dlcFolder("I own the DLC: choose its folder…", CARD2), fullWidth(48));
        return false;
    }

    Button dlcFolder(String label, int color) {
        Button b = button(label, color);
        b.setOnClickListener(v -> confirm(DLC_FILES + "\n\nThen open that folder and tap \"Use this folder\".", "Choose", () -> startActivityForResult(new Intent(Intent.ACTION_OPEN_DOCUMENT_TREE).addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION | Intent.FLAG_GRANT_PERSISTABLE_URI_PERMISSION), REQ_EXTRAS)));
        return b;
    }
    void askConvert() {
        confirm("Convert the DLC now? Close the game first if it is open. It needs about 1.6 GB free while it works and keeps about 0.7 GB. The game and your saves stay as they are.", "Convert", () -> start(InstallService.EXTRAS, false));
    }

    /* For a game that is set up: the DLC on its own. */
    void extrasCard() {
        if (Extras.added(this)) return;
        LinearLayout c = card();
        c.addView(header(DLC));
        c.addView(text("Do you own it on Steam? Add its videos, pictures and collectables here. The game isn't set up again.", 13, DIM, false));
        if (InstallService.extrasError != null) { c.addView(space(6)); c.addView(warning("It wasn't added: " + InstallService.extrasError)); }
        c.addView(space(8));
        boolean both = Extras.seen(install()).equals("both");
        c.addView(statusLine("DLC files", both ? "found" : "not chosen", both ? OK : DIM));
        c.addView(space(8));
        if (both) {
            Button add = button("Convert the DLC", ACCENT2);
            add.setOnClickListener(v -> askConvert());
            c.addView(add, fullWidth(48));
            c.addView(space(8));
        }
        c.addView(dlcFolder(both ? "Choose another folder…" : "Choose the DLC folder…", both ? CARD2 : ACCENT2), fullWidth(48));
        content.addView(c);
    }

    /* The space it needs depends on the switch. */
    @Override protected void onToggle(Ini ini, String key, boolean on) { if (key.equals("delete") || key.equals("convert_dlc") || key.equals("overlay")) content.post(() -> show(tab)); }

    void start(String how, boolean delete) {
        if (Build.VERSION.SDK_INT >= 33 && checkSelfPermission("android.permission.POST_NOTIFICATIONS") != PackageManager.PERMISSION_GRANTED && !"on".equals(install().get("asked_notifications", "off"))) {
            install().set("asked_notifications", "on");
            requestPermissions(new String[]{"android.permission.POST_NOTIFICATIONS"}, 2);      /* progress; works without */
        }
        Intent i = new Intent(this, InstallService.class);
        if (how != null) i.putExtra(how, true);
        i.putExtra(InstallService.DELETE, delete);
        startForegroundService(i);
        content.postDelayed(() -> show(0), 300);
    }

    /* The game reads the file when it starts and when it comes back to the front (Touch.cs). */
    void controlsPage() {
        Ini ini = new Ini(new File(config, "controls.ini"));
        LinearLayout c = card();
        c.addView(header("Touch controls"));
        c.addView(text("Move the buttons and the stick where your thumbs are, and make each one bigger or smaller.", 13, DIM, false));
        c.addView(space(10));
        Button b = button("Edit the layout", ACCENT2);
        b.setOnClickListener(v -> startActivity(new Intent(this, ControlsActivity.class)));
        c.addView(b, fullWidth(48));
        c.addView(space(8));
        c.addView(slider(ini, "size", "Size of all controls", 60, 160, 5, 100, "%", 0.01f, null));
        c.addView(slider(ini, "opacity", "Opacity", 10, 100, 5, 100, "%", 0.01f, null));
        c.addView(slider(ini, "look_speed", "Camera sensitivity", 20, 300, 10, 100, "%", 0.01f, "How fast the view turns when you drag. It comes on top of the game's own setting in its options menu."));
        c.addView(space(8));
        c.addView(toggle(ini, "stick_run", "Joystick can start running", "on", "off", "on", "Push it far past its edge to run. When off, only the RUN button does."));
        c.addView(space(8));
        c.addView(toggle(ini, "stick_fixed", "Joystick stays in its place", "on", "off", "off", "Touch any side of it and you walk that way at once. When off, it jumps to wherever your thumb lands."));
        content.addView(c);
        content.addView(note("If the game is already open, changes apply when you go back to it. A game controller hides the touch controls."));
    }

    /* The game's own options, then ours (performance.ini). The game reads both when it starts and when it comes back to the front (Speed.cs, which has the same names). */
    void graphicsPage() {
        Ini ini = new Ini(new File(config, "performance.ini"));
        GamePrefs game = new GamePrefs(root);
        LinearLayout c = card();
        c.addView(header("The game's own options"));
        if (game.read() == null) c.addView(text("They appear here after the first time you play.", 13, DIM, false));
        else {
            if (!"on".equals(ini.get("fps_60", "off"))) {      /* once: the game's usual 120 makes phones hot */
                if (KitActivity.parse(game.get("video.frameRateLimit.Value", "60"), 60) > 60) game.set("video.frameRateLimit.Value", "60");
                ini.set("fps_60", "on");
            }
            c.addView(text("The same settings as in the game's menu. Change them here or there.", 13, DIM, false));
            c.addView(choice(game, "video.frameRateLimit.Value", "FPS limit", new String[]{"30", "60", "120"}, new String[]{"30 (coolest)", "60", "120 (hot)"}, "60",
                    "More frames mean more heat and an emptier battery. 120 needs a fast phone and a 120 Hz screen."));
            c.addView(slider(game, "player.fieldOfView.Value", "Field of view", 55, 95, 1, 75, "°", 1, null));
            c.addView(slider(game, "video.gamma.Value", "Brightness", -15, 30, 1, 0, "", 0.01f, null));
            c.addView(choice(game, "video.videoClipQuality", "Cutscene videos", new String[]{"0", "1"}, new String[]{"Standard", "Low"}, "0",
                    "The game's own smaller videos: slightly softer characters in cutscenes, less work for slow phones."));
            c.addView(toggle(game, "accessibility.showVignette", "Dark screen corners", "true", "false", "false", null));
        }
        content.addView(c);

        LinearLayout o = card();
        o.addView(header("Our optimizations"));
        o.addView(text("Added by the port. The game has no options for these.", 13, DIM, false));
        o.addView(choice(ini, "scale", "3D resolution", new String[]{"1.00", "0.85", "0.70", "0.50"}, new String[]{"100%", "85%", "70%", "50%"}, "1.00",
                "Lower is cooler and faster, but softer. Menus and texts stay sharp."));
        o.addView(choice(ini, "shadows", "Shadows", new String[]{"1.00", "0.50", "0.00"}, new String[]{"Full", "Only near", "Off"}, "1.00", null));
        o.addView(choice(ini, "smooth", "Edge smoothing", new String[]{"1", "2", "4"}, new String[]{"Off", "2x", "4x"}, "1", "Smoother edges, more work for the graphics chip."));
        o.addView(toggle(ini, "glow", "Glow around bright things", "on", "off", "on", null));
        o.addView(toggle(ini, "outlines", "Outlines around tiny people", "on", "off", "on", "A dark edge in Lost Village and Rainbow Road, as on the PC. Turn it off if those levels are slow."));
        o.addView(toggle(ini, "cores", "Use the small cores too", "on", "off", "off", "May help phones with only two or three fast cores. Turn it off again if the sound crackles. Other phones stay as they are."));
        o.addView(choice(ini, "api", "Graphics system", new String[]{"vulkan", "gles"}, new String[]{"Vulkan", "OpenGL (test)"}, "vulkan",
                "Only for phones with a broken picture. Close the game first; it counts from the next start."));
        content.addView(o);

        LinearLayout p = card();
        p.addView(header("Performance overlay"));
        p.addView(toggle(ini, "overlay", "Show it while playing", "on", "off", "off", "Move and resize it under Controls, \"Edit the layout\"."));
        if ("on".equals(ini.get("overlay", "off"))) {
            String[][] all = {{"fps", "Frame rate", "on"}, {"slowest", "Slowest frame", "on"}, {"low", "1% low", "off"}, {"cpu", "Processor", "off"}, {"gpu", "Graphics chip", "off"},
                    {"res", "Resolution and screen rate", "off"}, {"memory", "Memory", "off"}, {"temp", "Temperature", "on"}, {"power", "Power in watts", "off"}};
            for (String[] s : all) p.addView(toggle(ini, "show_" + s[0], s[1], "on", "off", s[2], null));
        }
        content.addView(p);
        content.addView(note("If the game is already open, changes apply when you go back to it."));
    }

    /* The game ended badly last time: ask for a report once. */
    void crashCard() {
        long at = Report.badEnd(this);
        if (at == 0 || String.valueOf(at).equals(install().get("seen_end", ""))) return;
        LinearLayout c = card();
        c.addView(header("The game closed by itself"));
        c.addView(text("Last time it ended without you closing it (" + java.text.DateFormat.getDateTimeInstance(java.text.DateFormat.SHORT, java.text.DateFormat.SHORT).format(new java.util.Date(at)) + "). A report helps to find out why.", 13, DIM, false));
        c.addView(space(8));
        Button yes = button("Make a report", ACCENT2), no = button("Not now", CARD2);
        yes.setOnClickListener(v -> { install().set("seen_end", String.valueOf(at)); show(3); });
        no.setOnClickListener(v -> { install().set("seen_end", String.valueOf(at)); show(0); });
        c.addView(yes, fullWidth(48));
        c.addView(space(8));
        c.addView(no, fullWidth(48));
        content.addView(c);
    }

    void helpPage() {
        LinearLayout c = card();
        c.addView(header("Report a problem"));
        c.addView(text("What happened, and what did you do just before?", 14, TEXT, false));
        c.addView(space(6));
        android.widget.EditText e = new android.widget.EditText(this);
        e.setText(words);
        e.setHint("For example: the screen went black after I talked to the frog");
        e.setHintTextColor(DIM);
        e.setTextColor(TEXT);
        e.setTextSize(14);
        e.setMinLines(4);
        e.setGravity(android.view.Gravity.TOP);
        e.setInputType(android.text.InputType.TYPE_CLASS_TEXT | android.text.InputType.TYPE_TEXT_FLAG_MULTI_LINE | android.text.InputType.TYPE_TEXT_FLAG_CAP_SENTENCES);
        e.setBackground(round(CARD2, 10));
        e.setPadding(dp(12), dp(10), dp(12), dp(10));
        e.addTextChangedListener(new android.text.TextWatcher() {
            public void beforeTextChanged(CharSequence s, int a, int b, int n) { }
            public void onTextChanged(CharSequence s, int a, int b, int n) { words = s.toString(); }
            public void afterTextChanged(android.text.Editable s) { }
        });
        c.addView(e, new LinearLayout.LayoutParams(-1, -2));
        c.addView(space(8));
        c.addView(toggle(install(), "report_saves", "Include my saved games", "on", "off", "on", "Lets the problem be tried at the same place in the game."));
        c.addView(space(8));
        Button share = button("Share the report…", ACCENT2), save = button("Save it as a file…", CARD2);
        share.setOnClickListener(v -> report(f -> {
            Uri u = ReportProvider.uri(this, f);
            Intent i = new Intent(Intent.ACTION_SEND).setType("application/zip").putExtra(Intent.EXTRA_STREAM, u).addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);
            i.setClipData(android.content.ClipData.newRawUri(f.getName(), u));
            startActivity(Intent.createChooser(i, "Share the report"));
        }));
        save.setOnClickListener(v -> report(f -> startActivityForResult(new Intent(Intent.ACTION_CREATE_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE).setType("application/zip").putExtra(Intent.EXTRA_TITLE, f.getName()), REQ_SAVE)));
        c.addView(share, fullWidth(48));
        c.addView(space(8));
        c.addView(save, fullWidth(48));
        content.addView(c);
        if (InstallService.installed(this) && !InstallService.running && !InstallService.outdated(this) && !InstallService.codeOutdated(this)) {
            LinearLayout q = card();
            q.addView(header("Full check"));
            q.addView(text("About eight minutes, good after every update. It goes to four levels and checks the music, the frame rate limit, coming back from another app, the sound after the game stops for a moment, the first town, and what the outlines around the tiny people cost. Turn the sound on and listen. Near the start it asks you once to go to the home screen and come back; the rest runs by itself. Your saves are not used. To stop, hold a finger on the screen for three seconds. The game closes at the end; then share a report here and write down if the sound crackled or got stuck.", 13, DIM, false));
            q.addView(space(8));
            Button quick = button("Start the full check", CARD2);
            quick.setOnClickListener(v -> pictureTest("quick"));
            q.addView(quick, fullWidth(48));
            content.addView(q);
            LinearLayout t = card();
            t.addView(header("Picture test"));
            t.addView(text("For wrong colours or a slow game. It runs by itself for about seven minutes: the game goes to twelve places in its levels and takes pictures and times at each. Touches do nothing meanwhile, and your saves are not used. To stop, hold a finger on the screen for three seconds. Plug the phone in if the battery is low. The game closes at the end; then share a report here.", 13, DIM, false));
            t.addView(space(8));
            Button tour = button("Start the picture test", CARD2);
            tour.setOnClickListener(v -> pictureTest("tour"));
            t.addView(tour, fullWidth(48));
            t.addView(space(12));
            t.addView(text("Only one place looks wrong? Then test there: continue your game, walk to it and stand still for a minute and a half.", 13, DIM, false));
            t.addView(space(8));
            Button test = button("Test where I stand", CARD2);
            test.setOnClickListener(v -> pictureTest("here"));
            t.addView(test, fullWidth(48));
            content.addView(t);
            LinearLayout k = card();
            k.addView(header("Stutter test"));
            k.addView(text("For a game that stutters or stops for a moment. It runs by itself for about seven minutes: it stands in and goes through the market of Uncanny Streets, then listens at one place in the bright streets. Touches do nothing meanwhile, and your saves are not used. To stop, hold a finger on the screen for three seconds. Best with a cool phone and no cable. The game closes at the end; then share a report here.", 13, DIM, false));
            k.addView(space(8));
            Button stutter = button("Start the stutter test", CARD2);
            stutter.setOnClickListener(v -> pictureTest("stutter"));
            k.addView(stutter, fullWidth(48));
            content.addView(k);
        }
        content.addView(note("In the report: your words, the logs of the last games and set-ups, small pictures of the game if you ran the picture test, how the app ended, phone model, Android version, settings, and the names and sizes of the app's files. Not in it: your name, accounts, other apps, or the game's files. "
                + "Nothing is sent by itself: you choose where it goes."));
    }
    interface Then { void with(File f); }
    void report(Then then) {
        File[] made = {null};
        boolean saves = "on".equals(install().get("report_saves", "on"));
        background("Collecting the logs…", () -> made[0] = Report.make(this, words, saves), () -> { if (made[0] == null) toast("The report couldn't be made"); else then.with(made[0]); });
    }

    void aboutPage() {
        LinearLayout c = card();
        c.addView(header("About"));
        c.addView(text("A fan-made port. It contains none of the game: you need your own copy of ENA: Dream BBQ for PC. Not made or supported by the game's developers or publisher.", 13, DIM, false));
        c.addView(space(8));
        c.addView(text("By Deez-coder, with Claude by Anthropic. App icon by alpha (privatealpha on Discord).", 13, DIM, false));
        c.addView(space(8));
        c.addView(text("This port is free software (GPL-3.0-or-later). It uses HybridCLR, AssetsTools.NET, Mono.Cecil and AssetRipper.TextureDecoder (MIT) and ARM's astcenc (Apache-2.0).", 13, DIM, false));
        c.addView(space(8));
        c.addView(text("Made with FMOD Studio by Firelight Technologies Pty Ltd.", 13, DIM, false));
        content.addView(c);
        content.addView(note("App folder: " + root.getAbsolutePath()));
    }

    @Override protected void onActivityResult(int req, int res, Intent result) {
        super.onActivityResult(req, res, result);
        if (req == REQ_SAVE && res == RESULT_OK && result != null && result.getData() != null) {
            Uri to = result.getData();
            boolean[] ok = {false};
            background("Saving…", () -> {
                File[] all = Report.folder(this).listFiles();
                if (all == null || all.length == 0) return;
                try (java.io.InputStream in = new java.io.FileInputStream(all[0]); java.io.OutputStream out = getContentResolver().openOutputStream(to)) { pipe(in, out); }
                ok[0] = true;
            }, () -> toast(ok[0] ? "Saved" : "It couldn't be saved"));
            return;
        }
        if (req == REQ_EXTRAS && res == RESULT_OK && result != null && result.getData() != null) {
            Uri at = result.getData();
            Extras[] x = {null};
            background("Looking for the Supporter Edition…", () -> x[0] = Extras.pick(this, at, install()), () -> {
                InstallService.extrasError = null;
                if (x[0] == null || !x[0].both()) toast(x[0] == null || x[0].bonus.isEmpty() ? "The folder SupporterEdition isn't in there" : "The supportercontent file isn't in there");
                show(0);
                /* found, and the game is ready for it: nothing left but the question */
                if (x[0] != null && x[0].both() && !InstallService.running && InstallService.installed(this) && !InstallService.outdated(this) && !InstallService.codeOutdated(this) && !Extras.added(this)) askConvert();
            });
            return;
        }
        if (req != REQ_FOLDER || res != RESULT_OK || result == null || result.getData() == null) return;
        Uri u = result.getData();
        GameFolder[] found = {null};
        background("Looking for the game…", () -> { found[0] = GameFolder.pick(this, u, install()); if (found[0] != null) Extras.pickWithGame(this, u, install()); }, () -> {
            if (found[0] == null) toast("The game isn't in that folder");
            show(0);
        });
    }
}
