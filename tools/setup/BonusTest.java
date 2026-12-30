package com.enaport.launcher;
/* PC check of Bonus.java: java ... BonusTest <supporter-files.txt> <folder>  prints which bonus files are missing or changed; writes nothing */
import java.io.*; import java.nio.file.*; import java.util.*;
public class BonusTest { public static void main(String[] a) throws Exception { Path at = Paths.get(a[1]); Map<String, Long> there = new HashMap<>();
    if (Files.isDirectory(at)) try (java.util.stream.Stream<Path> s = Files.walk(at)) { for (Path p : (Iterable<Path>) s.filter(Files::isRegularFile)::iterator) there.put(p.toString(), Files.size(p)); }
    List<String> m = Bonus.missing(Files.readAllLines(Paths.get(a[0])), there, n -> new FileInputStream(n), n -> true);
    System.out.println(there.size() + " files, " + (m.isEmpty() ? "OWNED" : "locked: " + m.size() + " missing or changed " + m.subList(0, Math.min(2, m.size())))); } }
