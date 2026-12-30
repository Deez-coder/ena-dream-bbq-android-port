/* WebM - the pictures of a VP8 video, with their see-through layer. Android's own reader throws that layer away: it sits beside each picture ("block additions") as a second VP8 video.
 *
 * Reads through a FileChannel from a place inside a bigger file, so nothing has to be copied. Plain Java, also runs on a PC (tools/setup/webm-test.sh).
 *
 * GPL-3.0-or-later. */
package com.enaport.launcher;

import java.io.EOFException;
import java.io.IOException;
import java.nio.ByteBuffer;
import java.nio.channels.FileChannel;
import java.util.ArrayList;
import java.util.List;

final class WebM {
    static final class Picture { long timeMs, at, alphaAt; int size, alphaSize; }

    final List<Picture> pictures = new ArrayList<>();
    int width, height, video = -1;
    boolean alpha;                /* every picture has its see-through layer */

    private final FileChannel ch;
    private final long base, end;
    private final ByteBuffer window = ByteBuffer.allocate(1 << 16);
    private long windowAt = -1, scale = 1000000;
    private int windowLen;

    WebM(FileChannel ch, long at, long size) throws IOException {
        this.ch = ch; base = at; end = at + size;
        for (long p = at; p < end; ) {
            long[] e = element(p, end);
            if (e[0] == 0x18538067L) { segment(e[1], e[2]); break; }
            p = e[2];
        }
        int with = 0;
        for (Picture p : pictures) if (p.alphaSize > 0) with++;
        if (with != 0 && with != pictures.size()) throw new IOException("only " + with + " of " + pictures.size() + " pictures have the see-through layer");
        alpha = with > 0;
        if (video < 0 || pictures.isEmpty() || width <= 0 || height <= 0) throw new IOException("no VP8 pictures in it");
    }

    void read(long at, int size, ByteBuffer to) throws IOException {
        ByteBuffer d = to.duplicate();
        d.limit(d.position() + size);
        while (d.hasRemaining()) { int n = ch.read(d, at); if (n <= 0) throw new EOFException("the video ends early"); at += n; }
        to.position(d.position());
    }

    private int u8(long at) throws IOException {
        if (at >= end) throw new EOFException("the video ends early");
        if (windowAt < 0 || at < windowAt || at >= windowAt + windowLen) {
            window.clear();
            window.limit((int) Math.min(window.capacity(), end - at));
            int n = ch.read(window, at);
            if (n <= 0) throw new EOFException("the video ends early");
            windowAt = at; windowLen = n;
        }
        return window.get((int) (at - windowAt)) & 255;
    }

    private long number(long at, long to) throws IOException { long v = 0; for (; at < to; at++) v = v << 8 | u8(at); return v; }

    /* {id, where its content starts, where it ends}. A length of all ones means "until the parent ends". */
    private long[] element(long at, long parent) throws IOException {
        int f = u8(at), n = Integer.numberOfLeadingZeros(f) - 23;      /* leading zeros in a byte, plus one */
        if (f == 0 || n > 4) throw new IOException("not a WebM file at " + (at - base));
        long id = number(at, at + n);
        at += n;
        f = u8(at); n = Integer.numberOfLeadingZeros(f) - 23;
        if (f == 0) throw new IOException("bad length at " + (at - base));
        long v = f & (0xFF >> n);
        boolean open = v == 0xFF >> n;
        for (int i = 1; i < n; i++) { int b = u8(at + i); v = v << 8 | b; open &= b == 255; }
        at += n;
        long to = open ? parent : at + v;
        if (to > parent) throw new EOFException("the video ends early");
        return new long[]{id, at, to};
    }

    private void segment(long p, long to) throws IOException {
        while (p < to) {
            long[] e = element(p, to);
            if (e[0] == 0x1549A966L) for (long q = e[1]; q < e[2]; ) { long[] k = element(q, e[2]); if (k[0] == 0x2AD7B1) scale = number(k[1], k[2]); q = k[2]; }
            else if (e[0] == 0x1654AE6BL) for (long q = e[1]; q < e[2]; ) { long[] k = element(q, e[2]); if (k[0] == 0xAE) track(k[1], k[2]); q = k[2]; }
            else if (e[0] == 0x1F43B675L) cluster(e[1], e[2]);
            p = e[2];
        }
    }

    private void track(long p, long to) throws IOException {
        int number = 0, w = 0, h = 0; String codec = "";
        while (p < to) {
            long[] e = element(p, to);
            if (e[0] == 0xD7) number = (int) number(e[1], e[2]);
            else if (e[0] == 0x86) { StringBuilder s = new StringBuilder(); for (long q = e[1]; q < e[2]; q++) s.append((char) u8(q)); codec = s.toString(); }
            else if (e[0] == 0xE0) for (long q = e[1]; q < e[2]; ) { long[] k = element(q, e[2]); if (k[0] == 0xB0) w = (int) number(k[1], k[2]); else if (k[0] == 0xBA) h = (int) number(k[1], k[2]); q = k[2]; }
            p = e[2];
        }
        if (video < 0 && codec.startsWith("V_VP8")) { video = number; width = w; height = h; }
    }

    private void cluster(long p, long to) throws IOException {
        long time = 0;
        while (p < to) {
            long[] e = element(p, to);
            if (e[0] == 0xE7) time = number(e[1], e[2]);
            else if (e[0] == 0xA3) block(e[1], e[2], time);
            else if (e[0] == 0xA0) {
                Picture b = null; long at = 0; int size = 0;
                for (long q = e[1]; q < e[2]; ) {
                    long[] k = element(q, e[2]);
                    if (k[0] == 0xA1) b = block(k[1], k[2], time);
                    else if (k[0] == 0x75A1) for (long r = k[1]; r < k[2]; ) {
                        long[] m = element(r, k[2]);
                        if (m[0] == 0xA6) { long id = 1; for (long s = m[1]; s < m[2]; ) { long[] a = element(s, m[2]); if (a[0] == 0xEE) id = number(a[1], a[2]); else if (a[0] == 0xA5 && id == 1) { at = a[1]; size = (int) (a[2] - a[1]); } s = a[2]; } }
                        r = m[2];
                    }
                    q = k[2];
                }
                if (b != null) { b.alphaAt = at; b.alphaSize = size; }
            }
            p = e[2];
        }
    }

    private Picture block(long p, long to, long cluster) throws IOException {
        int f = u8(p), n = Integer.numberOfLeadingZeros(f) - 23; long track = f & (0xFF >> n);
        for (int i = 1; i < n; i++) track = track << 8 | u8(p + i);
        p += n;
        if (track != video) return null;
        if ((u8(p + 2) & 0x06) != 0) throw new IOException("several pictures in one block");
        Picture b = new Picture();
        b.timeMs = (cluster + (short) number(p, p + 2)) * scale / 1000000;
        b.at = p + 3; b.size = (int) (to - b.at);
        pictures.add(b);
        return b;
    }
}
