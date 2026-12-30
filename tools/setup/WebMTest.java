package com.enaport.launcher;
/* PC check of WebM.java: java ... WebMTest <file.webm>...  prints pictures, size, layer; writes nothing */
import java.io.*; import java.nio.*; import java.nio.channels.*;
public class WebMTest { public static void main(String[] a) throws Exception { for (String f : a) try (FileInputStream in = new FileInputStream(f)) {
    WebM w = new WebM(in.getChannel(), 0, new File(f).length()); int bad = 0; long prev = -1;
    for (WebM.Picture p : w.pictures) { ByteBuffer b = ByteBuffer.allocate(p.size); w.read(p.at, p.size, b); if ((b.get(0) & 1) == 0 && ((b.get(3) & 255) != 0x9d || (b.getShort(6) & 0xff) == 0 && false)) bad++; if (p.alphaSize > 0) { b = ByteBuffer.allocate(p.alphaSize); w.read(p.alphaAt, p.alphaSize, b); if ((b.get(0) & 1) == 0 && (b.get(3) & 255) != 0x9d) bad++; } if (p.timeMs <= prev) bad++; prev = p.timeMs; }
    System.out.println(new File(f).getName() + "," + w.width + "," + w.height + "," + w.pictures.size() + "," + w.alpha + "," + bad + "," + prev); } } }
