/* VideoConverter - turns one of the player's VP8 videos into H.264, on the phone's own video chip.
 *
 * Why: phones decode VP8 on the processor, slowly, and lose the see-through layer (black boxes). Unity plays H.264 with
 * the layer beside the picture: twice the width, colour on the left, the layer on the right as grey from 16 to 235.
 *
 * Colours: Unity turns VP8 into RGB with BT.601. A phone reads an H.264 file by its size, whatever the file says: small
 * ones and see-through ones as BT.601, large plain ones as BT.709. So only those last ones get new values.
 *
 * A phone's encoder that is too small for a see-through clip gets it at half or a quarter of the size. Plain clips stay as they were:
 * they play without that, and the game has a video player that does not scale (it would show a smaller clip small).
 *
 * GPL-3.0-or-later. */
package com.enaport.launcher;

import android.media.Image;
import android.media.MediaCodec;
import android.media.MediaCodecInfo;
import android.media.MediaCodecList;
import android.media.MediaFormat;
import android.media.MediaMuxer;

import java.io.File;
import java.io.IOException;
import java.nio.ByteBuffer;
import java.nio.channels.FileChannel;

final class VideoConverter {
    interface Watch { boolean go(int pictures, int of); }      /* told how many pictures of all were finished since the last call; false = stop */

    static final class Stopped extends IOException { }

    private static final long WAIT = 5000, STUCK = 20000;      /* microseconds; milliseconds */
    private static final byte[] GREY = new byte[256];
    static { for (int i = 0; i < 256; i++) GREY[i] = (byte) (16 + (i * 219 + 127) / 255); }

    /* Whether this phone can write and later play a picture this wide. */
    static boolean can(int w, int h) { return encoder(w, h) != null; }

    /* The name of an H.264 encoder that takes this size, if the phone can play it too; else null.
     * The format stays this simple: Android 5 wants no frame rate in it here. */
    private static String encoder(int w, int h) {
        MediaFormat f = MediaFormat.createVideoFormat("video/avc", w, h);
        MediaCodecList l = new MediaCodecList(MediaCodecList.REGULAR_CODECS);
        String e = l.findEncoderForFormat(f);
        return e != null && l.findDecoderForFormat(f) != null ? e : null;
    }

    /* The encoder that was found, set up; if that one fails, the phone's usual one. */
    private static MediaCodec open(String name, MediaFormat f) throws IOException {
        MediaCodec c = null;
        try {
            c = MediaCodec.createByCodecName(name);
            c.configure(f, null, null, MediaCodec.CONFIGURE_FLAG_ENCODE);
            return c;
        } catch (IOException | RuntimeException e) {
            if (c != null) c.release();
            Notes.w("the encoder " + name + " can't be used, trying the phone's usual one", e);
        }
        c = MediaCodec.createEncoderByType("video/avc");
        try { c.configure(f, null, null, MediaCodec.CONFIGURE_FLAG_ENCODE); } catch (RuntimeException e) { c.release(); throw e; }
        return c;
    }

    static File target(File dir, String name, boolean alpha) { return new File(dir, name + (alpha ? ".split.mp4" : ".mp4")); }

    /* One stream of VP8 pictures. Hands out every picture in order. */
    private static final class Decoder {
        final MediaCodec codec; final WebM film; final boolean alpha; int fed, out;
        final MediaCodec.BufferInfo info = new MediaCodec.BufferInfo();
        Decoder(WebM film, boolean alpha) throws IOException {
            this.film = film; this.alpha = alpha;
            MediaFormat f = MediaFormat.createVideoFormat("video/x-vnd.on2.vp8", film.width, film.height);
            f.setInteger(MediaFormat.KEY_COLOR_FORMAT, MediaCodecInfo.CodecCapabilities.COLOR_FormatYUV420Flexible);
            codec = MediaCodec.createDecoderByType("video/x-vnd.on2.vp8");
            try { codec.configure(f, null, null, 0); codec.start(); } catch (RuntimeException e) { codec.release(); throw e; }
        }
        void feed() throws IOException {
            while (fed <= film.pictures.size()) {
                int i = codec.dequeueInputBuffer(0);
                if (i < 0) return;
                if (fed == film.pictures.size()) { codec.queueInputBuffer(i, 0, 0, 0, MediaCodec.BUFFER_FLAG_END_OF_STREAM); fed++; return; }
                WebM.Picture p = film.pictures.get(fed);
                ByteBuffer b = codec.getInputBuffer(i);
                int n = alpha ? p.alphaSize : p.size;
                b.clear();
                if (n > b.capacity()) throw new IOException("a picture is larger than this phone's decoder accepts");
                film.read(alpha ? p.alphaAt : p.at, n, b);
                codec.queueInputBuffer(i, 0, n, fed * 1000L, 0);      /* the time is only used as the picture's number */
                fed++;
            }
        }
        /* The buffer holding picture number `out`, or -1 if it isn't there yet. */
        int next() throws IOException {
            feed();
            int i = codec.dequeueOutputBuffer(info, WAIT);
            if (i < 0) return -1;
            if (info.size == 0 || (info.flags & MediaCodec.BUFFER_FLAG_END_OF_STREAM) != 0 && info.presentationTimeUs != out * 1000L) {
                codec.releaseOutputBuffer(i, false);
                if (out < film.pictures.size()) throw new IOException("the decoder ended at picture " + out + " of " + film.pictures.size());
                return -1;
            }
            if (info.presentationTimeUs != out * 1000L) throw new IOException("picture " + out + " came as " + info.presentationTimeUs / 1000);
            out++;
            return i;
        }
        void close() { try { codec.stop(); } catch (RuntimeException ignored) { } codec.release(); }
    }

    /* Writes `to` (only once complete). Returns the number of pictures. */
    static int convert(FileChannel ch, long at, long size, File dir, String name, Watch watch) throws IOException { return convert(ch, at, size, dir, name, watch, false); }

    /* spare: not much larger than the original (long making-of videos), instead of as good as possible. */
    static int convert(FileChannel ch, long at, long size, File dir, String name, Watch watch, boolean spare) throws IOException {
        WebM film = new WebM(ch, at, size);
        int w = film.width, h = film.height, count = film.pictures.size();
        int k = 1, ow = w, oh = h;      /* written at 1/k of the size */
        String chosen;
        while ((chosen = encoder(film.alpha ? ow * 2 : ow, oh)) == null) {
            k *= 2; ow = w / k & ~1; oh = h / k & ~1;
            if (!film.alpha || k > 4 || ow < 2 || oh < 2) throw new IOException("this phone has no H.264 for " + (film.alpha ? w * 2 : w) + "x" + h);
        }
        int W = film.alpha ? ow * 2 : ow;
        if (k > 1) Notes.i("video " + name + ": " + w * 2 + "x" + h + " is too large for this phone's encoder, written as " + W + "x" + oh);
        boolean to709 = !film.alpha && (w > 720 || h > 576);
        File to = target(dir, name, film.alpha), part = new File(dir, name + ".part");
        long ms = Math.max(1, film.pictures.get(count - 1).timeMs - film.pictures.get(0).timeMs);
        int rate = count < 2 ? 24 : Math.max(1, Math.round((count - 1) * 1000f / ms));

        MediaFormat f = MediaFormat.createVideoFormat("video/avc", W, oh);
        f.setInteger(MediaFormat.KEY_COLOR_FORMAT, MediaCodecInfo.CodecCapabilities.COLOR_FormatYUV420Flexible);
        long bits = Math.min(20000000L, Math.max(600000L, (long) W * oh * rate / 11));
        if (spare) bits = Math.min(bits, Math.max(1200000L, size * 8 * 1000 / ms * 8 / 5));
        f.setInteger(MediaFormat.KEY_BIT_RATE, (int) bits);
        f.setInteger(MediaFormat.KEY_FRAME_RATE, rate);
        f.setInteger(MediaFormat.KEY_I_FRAME_INTERVAL, 2);
        f.setInteger(MediaFormat.KEY_BITRATE_MODE, MediaCodecInfo.EncoderCapabilities.BITRATE_MODE_VBR);
        f.setInteger(MediaFormat.KEY_PRIORITY, 1);      /* not in real time: as fast as it goes */
        f.setInteger(MediaFormat.KEY_COLOR_RANGE, MediaFormat.COLOR_RANGE_LIMITED);
        f.setInteger(MediaFormat.KEY_COLOR_STANDARD, to709 ? MediaFormat.COLOR_STANDARD_BT709 : MediaFormat.COLOR_STANDARD_BT601_NTSC);
        f.setInteger(MediaFormat.KEY_COLOR_TRANSFER, MediaFormat.COLOR_TRANSFER_SDR_VIDEO);

        MediaCodec enc = open(chosen, f);
        Decoder colour = null, layer = null;
        MediaMuxer mux = null;
        int sent = 0, written = 0, track = -1;
        boolean ended = false, done = false;
        try {
            enc.start();
            colour = new Decoder(film, false);
            if (film.alpha) layer = new Decoder(film, true);
            mux = new MediaMuxer(part.getPath(), MediaMuxer.OutputFormat.MUXER_OUTPUT_MPEG_4);
            MediaCodec.BufferInfo info = new MediaCodec.BufferInfo();
            Planes work = new Planes(w, h, ow, oh, k);
            int c = -1, a = -1, in = -1;
            long moved = System.currentTimeMillis();
            while (!done) {
                boolean busy = false;
                if (sent < count) {
                    if (c < 0) c = colour.next();
                    if (layer != null && a < 0) a = layer.next();
                    if (c >= 0 && (layer == null || a >= 0)) {
                        if (in < 0) in = enc.dequeueInputBuffer(WAIT);
                        if (in >= 0) {
                            Image o = enc.getInputImage(in);
                            if (o == null) throw new IOException("this phone's encoder takes no pictures from the processor");
                            Image p = colour.codec.getOutputImage(c);
                            work.take(p, false); p.close();
                            if (to709) work.to709();
                            work.put(o, 0);
                            colour.codec.releaseOutputBuffer(c, false); c = -1;
                            if (layer != null) {
                                p = layer.codec.getOutputImage(a);
                                work.take(p, true); p.close();
                                work.put(o, ow);
                                layer.codec.releaseOutputBuffer(a, false); a = -1;
                            }
                            int bytes = enc.getInputBuffer(in).capacity();      /* rows may be padded: the whole buffer counts */
                            enc.queueInputBuffer(in, 0, bytes, (film.pictures.get(sent).timeMs - film.pictures.get(0).timeMs) * 1000, 0);
                            in = -1; sent++; busy = true;
                        }
                    }
                } else if (!ended) {
                    int i = enc.dequeueInputBuffer(WAIT);
                    if (i >= 0) { enc.queueInputBuffer(i, 0, 0, 0, MediaCodec.BUFFER_FLAG_END_OF_STREAM); ended = true; }
                }
                int before = written;
                for (int i; (i = enc.dequeueOutputBuffer(info, ended ? WAIT : 0)) != MediaCodec.INFO_TRY_AGAIN_LATER; ) {
                    if (i == MediaCodec.INFO_OUTPUT_FORMAT_CHANGED) { track = mux.addTrack(enc.getOutputFormat()); mux.start(); }
                    if (i < 0) continue;
                    if (info.size > 0 && (info.flags & MediaCodec.BUFFER_FLAG_CODEC_CONFIG) == 0) { mux.writeSampleData(track, enc.getOutputBuffer(i), info); written++; }
                    enc.releaseOutputBuffer(i, false);
                    busy = true;
                    if ((info.flags & MediaCodec.BUFFER_FLAG_END_OF_STREAM) != 0) { done = true; break; }
                }
                if (!watch.go(written - before, count)) throw new Stopped();
                long now = System.currentTimeMillis();
                if (busy) moved = now; else if (now - moved > STUCK) throw new IOException("stuck at picture " + sent + " of " + count);
            }
            if (written != count) throw new IOException(count + " pictures became " + written);
            mux.stop(); mux.release(); mux = null;
        } finally {
            if (colour != null) colour.close();
            if (layer != null) layer.close();
            try { enc.stop(); } catch (RuntimeException ignored) { }
            enc.release();
            if (mux != null) try { mux.release(); } catch (RuntimeException ignored) { }
            if (!done || written != count) part.delete();
        }
        if (!part.renameTo(to)) throw new IOException("could not rename " + part.getName());
        return count;
    }

    /* Each value the average of k x k; `to` may be `from`. */
    static final class Box {
        static void shrink(byte[] from, int fromWidth, byte[] to, int w, int h, int k) {
            for (int r = 0; r < h; r++) for (int c = 0; c < w; c++) {
                int sum = 0;
                for (int j = 0; j < k; j++) for (int i = 0, at = (r * k + j) * fromWidth + c * k; i < k; i++) sum += from[at + i] & 255;
                to[r * w + c] = (byte) ((sum + k * k / 2) / (k * k));
            }
        }
    }

    /* One picture in plain rows, between the decoder's layout and the encoder's (both differ from phone to phone). */
    private static final class Planes {
        final int w, h, cw, ch, ow, oh, k; final byte[] y, u, v; byte[] row = new byte[0];      /* ow x oh: the size written, 1/k */
        Planes(int w, int h, int ow, int oh, int k) { this.w = w; this.h = h; this.ow = ow; this.oh = oh; this.k = k; cw = (w + 1) / 2; ch = (h + 1) / 2; y = new byte[w * h]; u = new byte[cw * ch]; v = new byte[cw * ch]; }

        /* grey: a see-through layer; only its brightness counts, squeezed from 0..255 into 16..235. */
        void take(Image p, boolean grey) {
            Image.Plane[] s = p.getPlanes();
            int x0 = p.getCropRect().left, y0 = p.getCropRect().top;
            from(s[0], x0, y0, y, w, h);
            if (grey) { for (int i = 0; i < y.length; i++) y[i] = GREY[y[i] & 255]; java.util.Arrays.fill(u, (byte) 128); java.util.Arrays.fill(v, (byte) 128); }
            else { from(s[1], x0 / 2, y0 / 2, u, cw, ch); from(s[2], x0 / 2, y0 / 2, v, cw, ch); }
            if (k > 1) { Box.shrink(y, w, y, ow, oh, k); Box.shrink(u, cw, u, ow / 2, oh / 2, k); Box.shrink(v, cw, v, ow / 2, oh / 2, k); }
        }
        void put(Image p, int x) {
            Image.Plane[] s = p.getPlanes();
            int hw = (ow + 1) / 2, hh = (oh + 1) / 2;
            into(s[0], x, y, ow, oh); into(s[1], x / 2, u, hw, hh); into(s[2], x / 2, v, hw, hh);
        }
        private void from(Image.Plane p, int x, int y0, byte[] o, int w, int h) {
            ByteBuffer b = p.getBuffer(); int step = p.getPixelStride(), line = p.getRowStride(), n = (w - 1) * step + 1;
            if (row.length < n) row = new byte[n];
            for (int r = 0; r < h; r++) {
                b.position((y0 + r) * line + x * step);
                if (step == 1) b.get(o, r * w, w);
                else { b.get(row, 0, n); for (int i = 0, k = r * w; i < w; i++) o[k + i] = row[i * step]; }
            }
        }
        /* With two bytes per value the ones between belong to the other colour plane: read the row, change ours, write it back. */
        private void into(Image.Plane p, int x, byte[] s, int w, int h) {
            ByteBuffer b = p.getBuffer(); int step = p.getPixelStride(), line = p.getRowStride(), n = (w - 1) * step + 1;
            if (row.length < n) row = new byte[n];
            for (int r = 0; r < h; r++) {
                int at = r * line + x * step;
                b.position(at);
                if (step == 1) { b.put(s, r * w, w); continue; }
                b.get(row, 0, n);
                for (int i = 0, k = r * w; i < w; i++) row[i * step] = s[k + i];
                b.position(at); b.put(row, 0, n);
            }
        }
        /* The same colours, written with BT.709's numbers instead of BT.601's (both 16..235). */
        void to709() {
            for (int r = 0; r < ch; r++) for (int i = 0; i < cw; i++) {
                int k = r * cw + i; float cb = (u[k] & 255) - 128, cr = (v[k] & 255) - 128;
                float add = -0.118188f * cb - 0.212685f * cr;
                u[k] = clip(128 + 1.018640f * cb + 0.114618f * cr); v[k] = clip(128 + 0.075049f * cb + 1.025327f * cr);
                for (int d = 0; d < 4; d++) { int px = i * 2 + d % 2, py = r * 2 + d / 2; if (px < w && py < h) { int q = py * w + px; y[q] = clip((y[q] & 255) + add); } }
            }
        }
        private static byte clip(float v) { int i = Math.round(v); return (byte) (i < 16 ? 16 : i > 240 ? 240 : i); }
    }
}
