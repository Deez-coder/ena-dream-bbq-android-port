/* Bonus - whether the Supporter Edition's own files are there. Steam gives them only to its owners: 65 pictures, sounds and videos in the folder "SupporterEdition" beside the game's data.
 * This app holds none of them, only their sizes and checksums (setup/supporter-files.txt). Names don't count, contents do. Plain Java, also runs on a PC (tools/setup/BonusTest.java).
 *
 * GPL-3.0-or-later. */
package com.enaport.launcher;

import java.io.IOException;
import java.io.InputStream;
import java.security.MessageDigest;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.HashSet;
import java.util.List;
import java.util.Map;
import java.util.Set;

final class Bonus {
    interface Open { InputStream open(String name) throws IOException; }
    interface Watch { boolean go(long bytes); }      /* told after each piece; false = stop */

    /* wanted: lines "<size> <SHA-256> <name>". Returns the names of those that are missing or changed: empty = all there. */
    static List<String> missing(List<String> wanted, Map<String, Long> there, Open from, Watch watch) throws Exception {
        Map<String, String> want = new HashMap<>();
        Set<Long> sizes = new HashSet<>();
        for (String l : wanted) {
            String[] w = l.trim().split(" ", 3);
            if (w.length < 3) continue;
            if (w[1].length() != 64) throw new IOException("the list of bonus files is damaged");
            want.put(w[1], w[2]); sizes.add(Long.parseLong(w[0]));
        }
        if (want.isEmpty()) throw new IOException("the list of bonus files is empty");
        byte[] b = new byte[1 << 18];
        for (Map.Entry<String, Long> f : there.entrySet()) {
            if (!sizes.contains(f.getValue())) continue;
            MessageDigest d = MessageDigest.getInstance("SHA-256");
            try (InputStream in = from.open(f.getKey())) { for (int n; (n = in.read(b)) > 0; ) { d.update(b, 0, n); if (!watch.go(n)) break; } }
            if (!watch.go(0)) break;
            StringBuilder hex = new StringBuilder();
            for (byte x : d.digest()) hex.append(Character.forDigit(x >> 4 & 15, 16)).append(Character.forDigit(x & 15, 16));
            want.remove(hex.toString());
        }
        List<String> left = new ArrayList<>(want.values());
        java.util.Collections.sort(left);
        return left;
    }
}
