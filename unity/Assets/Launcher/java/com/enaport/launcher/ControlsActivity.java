/* ControlsActivity - moves and resizes the touch controls: drag one, Smaller / Bigger, Save.
 *
 * Landscape and full screen like the game, so a place here is the same place there. The buttons as made come from the game's own code (assets/touch-layout.txt, written by the build
 * from Touch.Defaults), the player's pictures from <files>/buttons. Save writes "pos_<name> = <x> <y> <size>" to config/controls.ini, in the game's units: 1/1080 of the screen's
 * height, x from the left edge or, below zero, from the right one (inside the camera hole's strip), y from the bottom. Buttons made for the same place, never shown together, move as one.
 * The idea and look are from the author's touch controls kit (SMO Android Port). GPL-3.0-or-later. */
package com.enaport.launcher;

import android.app.Activity;
import android.app.AlertDialog;
import android.graphics.Bitmap;
import android.graphics.BitmapFactory;
import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.Paint;
import android.graphics.RectF;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.os.Build;
import android.os.Bundle;
import android.view.DisplayCutout;
import android.view.Gravity;
import android.view.MotionEvent;
import android.view.View;
import android.view.WindowManager;
import android.widget.Button;
import android.widget.FrameLayout;
import android.widget.LinearLayout;
import android.widget.TextView;

import java.io.BufferedReader;
import java.io.File;
import java.io.IOException;
import java.io.InputStreamReader;
import java.util.ArrayList;
import java.util.List;
import java.util.Locale;

public class ControlsActivity extends Activity {
    static final int BG = 0xFF2B3340, PANEL = 0xE0101318, TOOL = 0xFF242A35, PICK = 0xFFFFD54F;

    /* One place on the screen: usually one button. */
    static final class Control {
        final List<String> names = new ArrayList<>();
        String label;
        float x0, y0, r0, x, y, size = 1;
        Bitmap own, knob;
        void reset() { x = x0; y = y0; size = 1; }
        boolean stick() { return names.get(0).equals("stick"); }
        boolean moved() { return x != x0 || y != y0 || size != 1; }
    }

    final List<Control> controls = new ArrayList<>();
    Ini ini;
    float all, opacity;
    Control sel;
    boolean dirty;
    Board board;
    LinearLayout bar;
    TextView info;

    @Override protected void onCreate(Bundle b) {
        super.onCreate(b);
        if (Build.VERSION.SDK_INT >= 28) getWindow().getAttributes().layoutInDisplayCutoutMode = WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES;
        fullScreen();
        ini = new Ini(new File(getExternalFilesDir(null), "config/controls.ini"));
        all = num(ini.get("size", "1"), 1, 0.5f, 2);
        opacity = Math.max(0.35f, num(ini.get("opacity", "1"), 1, 0.1f, 1));      /* still to be seen here */
        load();

        FrameLayout page = new FrameLayout(this);
        page.setBackgroundColor(BG);
        board = new Board();
        page.addView(board, new FrameLayout.LayoutParams(-1, -1));
        bar = new LinearLayout(this);
        bar.setOrientation(LinearLayout.VERTICAL);
        bar.setGravity(Gravity.CENTER_HORIZONTAL);
        bar.setBackground(round(PANEL, 14));
        bar.setPadding(dp(8), dp(6), dp(8), dp(6));
        info = new TextView(this);
        info.setTextColor(Color.WHITE);
        info.setTextSize(13);
        info.setGravity(Gravity.CENTER);
        bar.addView(info);
        LinearLayout one = new LinearLayout(this), two = new LinearLayout(this);
        one.addView(tool("Smaller", v -> resize(-0.1f)));
        one.addView(tool("Bigger", v -> resize(0.1f)));
        one.addView(tool("Put back", v -> { if (sel != null) { sel.reset(); dirty = true; changed(); } }));
        two.addView(tool("Reset all", v -> { for (Control c : controls) c.reset(); sel = null; dirty = true; changed(); }));
        two.addView(tool("Cancel", v -> onBackPressed()));
        two.addView(tool("Save", v -> save()));
        bar.addView(one);
        bar.addView(two);
        page.addView(bar, new FrameLayout.LayoutParams(-2, -2, Gravity.CENTER_HORIZONTAL | Gravity.TOP));
        place(Gravity.TOP);
        setContentView(page);
        changed();
    }

    @SuppressWarnings("deprecation")
    void fullScreen() {
        getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_LAYOUT_STABLE | View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION | View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN
                | View.SYSTEM_UI_FLAG_HIDE_NAVIGATION | View.SYSTEM_UI_FLAG_FULLSCREEN | View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY);
    }
    @Override public void onWindowFocusChanged(boolean focus) { super.onWindowFocusChanged(focus); if (focus) fullScreen(); }

    @SuppressWarnings("deprecation")
    @Override public void onBackPressed() {
        if (!dirty) { finish(); return; }
        new AlertDialog.Builder(this).setMessage("Save the changed layout?").setPositiveButton("Save", (d, w) -> save()).setNegativeButton("Discard", (d, w) -> finish()).show();
    }

    static float num(String s, float def, float min, float max) {
        try { float v = Float.parseFloat(s); return Float.isNaN(v) ? def : Math.max(min, Math.min(max, v)); } catch (NumberFormatException e) { return def; }
    }

    /* the performance overlay is only there to move when it is on */
    boolean stats() { return "on".equals(new Ini(new File(getExternalFilesDir(null), "config/performance.ini")).get("overlay", "off")); }

    void load() {
        try (BufferedReader r = new BufferedReader(new InputStreamReader(getAssets().open("touch-layout.txt")))) {
            for (String l; (l = r.readLine()) != null; ) {
                String[] w = l.split("\\|");
                if (w.length != 5) continue;
                if (w[0].equals("stats") && !stats()) continue;
                float x = Float.parseFloat(w[2]), y = Float.parseFloat(w[3]);
                Control c = null;
                for (Control k : controls) if (k.x0 == x && k.y0 == y) { c = k; c.label += " / " + w[1]; }
                if (c == null) { c = new Control(); c.label = w[1]; c.x0 = x; c.y0 = y; c.r0 = Float.parseFloat(w[4]); c.reset(); controls.add(c); }
                c.names.add(w[0]);
            }
        } catch (IOException e) { throw new RuntimeException(e); }
        File pictures = new File(getExternalFilesDir(null), "buttons");
        for (Control c : controls) {
            c.own = BitmapFactory.decodeFile(new File(pictures, (c.stick() ? "ring" : c.names.get(0)) + ".png").getPath());
            if (c.stick()) c.knob = BitmapFactory.decodeFile(new File(pictures, "knob.png").getPath());
            String[] w = ini.get("pos_" + c.names.get(0), "").split(" ");
            if (w.length == 3) { c.x = num(w[0], c.x0, -4000, 4000); c.y = num(w[1], c.y0, 0, 1080); c.size = num(w[2], 1, 0.4f, 3); }
        }
    }

    void save() {
        List<String> l = ini.lines();
        l.removeIf(s -> { String k = Ini.keyOf(s); return k != null && k.toLowerCase(Locale.ROOT).startsWith("pos_") && (stats() || !k.equalsIgnoreCase("pos_stats")); });
        for (Control c : controls) if (c.moved()) for (String n : c.names) l.add(String.format(Locale.ROOT, "pos_%s = %.0f %.0f %.2f", n, c.x, c.y, c.size));
        ini.write(l);
        finish();
    }

    void resize(float d) {
        if (sel == null) return;
        sel.size = Math.max(0.5f, Math.min(2.5f, Math.round((sel.size + d) * 10) / 10f));
        dirty = true;
        changed();
    }
    void changed() {
        info.setText(sel == null ? "Drag a control to move it. Tap one to change its size." : sel.label + ": " + Math.round(sel.size * 100) + "%");
        board.invalidate();
    }

    /* The tools step aside for a control that is put under them. */
    void place(int side) {
        FrameLayout.LayoutParams p = (FrameLayout.LayoutParams) bar.getLayoutParams();
        p.gravity = Gravity.CENTER_HORIZONTAL | side;
        p.topMargin = p.bottomMargin = dp(16);
        bar.setLayoutParams(p);
    }
    GradientDrawable round(int color, int r) { GradientDrawable g = new GradientDrawable(); g.setColor(color); g.setCornerRadius(dp(r)); return g; }
    Button tool(String s, View.OnClickListener l) {
        Button b = new Button(this);
        b.setText(s);
        b.setAllCaps(false);
        b.setTextColor(Color.WHITE);
        b.setTextSize(13);
        b.setBackground(round("Save".equals(s) ? KitActivity.ACCENT : TOOL, 10));
        b.setOnClickListener(l);
        LinearLayout.LayoutParams p = new LinearLayout.LayoutParams(dp(92), dp(40));
        p.setMargins(dp(3), dp(4), dp(3), 0);
        b.setLayoutParams(p);
        return b;
    }
    int dp(int v) { return Math.round(v * getResources().getDisplayMetrics().density); }

    class Board extends View {
        final Paint grid = new Paint(), line = new Paint(Paint.ANTI_ALIAS_FLAG), fill = new Paint(Paint.ANTI_ALIAS_FLAG), word = new Paint(Paint.ANTI_ALIAS_FLAG), picture = new Paint(Paint.FILTER_BITMAP_FLAG);
        float dx, dy;
        Control drag;

        Board() {
            super(ControlsActivity.this);
            grid.setColor(0x22FFFFFF);
            line.setStyle(Paint.Style.STROKE);
            word.setTextAlign(Paint.Align.CENTER);
            word.setTypeface(Typeface.DEFAULT_BOLD);
            word.setColor(Color.WHITE);
        }
        float unit() { return getHeight() / 1080f; }
        float left() { DisplayCutout c = cutout(); return c == null ? 0 : c.getSafeInsetLeft(); }
        float right() { DisplayCutout c = cutout(); return getWidth() - (c == null ? 0 : c.getSafeInsetRight()); }
        DisplayCutout cutout() { return Build.VERSION.SDK_INT >= 28 && getRootWindowInsets() != null ? getRootWindowInsets().getDisplayCutout() : null; }
        float r(Control c) { return c.r0 * c.size * all * unit(); }
        /* As Touch.Centre: at least half of it stays on the screen. */
        float x(Control c) { float h = r(c) / 2; return Math.max(h, Math.min(getWidth() - h, c.x < 0 ? right() + c.x * unit() : left() + c.x * unit())); }
        float y(Control c) { float h = r(c) / 2; return Math.max(h, Math.min(getHeight() - h, getHeight() - c.y * unit())); }
        void move(Control c, float x, float y) {
            float h = r(c) / 2;
            x = Math.max(h, Math.min(getWidth() - h, x)); y = Math.max(h, Math.min(getHeight() - h, y));
            c.x = x > getWidth() / 2f ? Math.min(-1, Math.round((x - right()) / unit())) : Math.max(0, Math.round((x - left()) / unit()));      /* below zero = from the right */
            c.y = Math.round((getHeight() - y) / unit());
        }

        @Override protected void onDraw(Canvas g) {
            float w = getWidth(), h = getHeight();
            for (int i = 1; i < 10; i++) { g.drawLine(w * i / 10, 0, w * i / 10, h, grid); g.drawLine(0, h * i / 10, w, h * i / 10, grid); }
            for (Control c : controls) {
                float x = x(c), y = y(c), r = r(c);
                circle(g, c.own, x, y, r, 0x80);
                if (c.stick()) circle(g, c.knob, x, y, r * 65 / 150, 0x50);
                if (c.own == null || c.stick()) {
                    String[] words = c.label.split(" / ");
                    word.setTextSize((c.r0 < 70 ? 24 : 30) * c.size * all * unit());
                    word.setAlpha(Math.round(255 * opacity));
                    for (int i = 0; i < words.length; i++) g.drawText(words[i], x, y + word.getTextSize() * (0.35f + i - (words.length - 1) / 2f), word);
                }
                if (c == sel) { line.setColor(PICK); line.setStrokeWidth(dp(3)); g.drawCircle(x, y, r + dp(3), line); }
            }
        }
        void circle(Canvas g, Bitmap own, float x, float y, float r, int dark) {
            if (own != null) { picture.setAlpha(Math.round(255 * 0.75f * opacity)); g.drawBitmap(own, null, new RectF(x - r, y - r, x + r, y + r), picture); return; }
            fill.setColor(Color.BLACK); fill.setAlpha(Math.round(dark * opacity));
            g.drawCircle(x, y, r, fill);
            line.setColor(Color.WHITE); line.setAlpha(Math.round(128 * opacity)); line.setStrokeWidth(r * 0.065f);
            g.drawCircle(x, y, r * 0.92f, line);
        }

        @Override public boolean onTouchEvent(MotionEvent e) {
            switch (e.getActionMasked()) {
                case MotionEvent.ACTION_DOWN: {
                    drag = null;
                    float best = 1.25f;      /* the nearest one, a little generous */
                    for (Control c : controls) { float d = (float) Math.hypot(e.getX() - x(c), e.getY() - y(c)) / Math.max(r(c), dp(22)); if (d < best) { best = d; drag = c; } }
                    sel = drag;
                    if (drag != null) { dx = x(drag) - e.getX(); dy = y(drag) - e.getY(); }
                    changed();
                    return true;
                }
                case MotionEvent.ACTION_MOVE:
                    if (drag == null) return true;
                    if (Math.hypot(e.getX() + dx - x(drag), e.getY() + dy - y(drag)) < dp(drag.moved() ? 1 : 6)) return true;      /* a tap doesn't move it */
                    move(drag, e.getX() + dx, e.getY() + dy);
                    dirty = true;
                    invalidate();
                    return true;
                case MotionEvent.ACTION_UP: case MotionEvent.ACTION_CANCEL:
                    if (drag != null && x(drag) + r(drag) > bar.getLeft() && x(drag) - r(drag) < bar.getRight() && y(drag) + r(drag) > bar.getTop() && y(drag) - r(drag) < bar.getBottom())
                        place(y(drag) < getHeight() / 2f ? Gravity.BOTTOM : Gravity.TOP);
                    drag = null;
                    return true;
            }
            return super.onTouchEvent(e);
        }
    }
}
