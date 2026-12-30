// Unpacks Unity's "crunched" DXT1 and DXT5 pictures (Unity 2017.3 and later: the variant with endpoint references). Written for this port from the format's description, checked against every
// crunched picture of the game (converter test "crunch"). Plain C#, so it also runs on the phone. GPL-3.0-or-later.
using System.Buffers.Binary;
sealed class Crunch
{
    readonly byte[] m_D; int m_At, m_End; uint m_Bits; int m_Have;
    Crunch(byte[] d) => m_D = d;
    int U16(int o) => BinaryPrimitives.ReadUInt16BigEndian(m_D.AsSpan(o)); int U24(int o) => m_D[o] << 16 | m_D[o + 1] << 8 | m_D[o + 2]; int U32(int o) => BinaryPrimitives.ReadInt32BigEndian(m_D.AsSpan(o));

    // bits, highest first; past the end come zeros
    void Start(int at, int size) { m_At = at; m_End = at + size; if (at < 0 || size < 0 || m_End > m_D.Length) throw new InvalidDataException("crunch: part outside the picture"); m_Bits = 0; m_Have = 0; }
    void Fill() { while (m_Have <= 24) { m_Bits |= (uint)(m_At < m_End ? m_D[m_At] : 0) << (24 - m_Have); m_At++; m_Have += 8; } }
    int Bits(int n) { if (n == 0) return 0; Fill(); int v = (int)(m_Bits >> (32 - n)); m_Bits <<= n; m_Have -= n; return v; }

    // Huffman codes in the usual order: short ones first, equal lengths by symbol
    sealed class Table
    {
        const int Quick = 10; readonly int[] m_Sorted; readonly uint[] m_Limit = new uint[18]; readonly int[] m_Base = new int[18]; readonly ushort[] m_Fast = new ushort[1 << Quick]; readonly byte[] m_FastLen = new byte[1 << Quick];
        public Table(byte[] len)
        {
            var count = new int[17]; foreach (var l in len) if (l > 0) count[l]++; m_Sorted = new int[len.Count(l => l > 0)]; var next = new int[17]; int at = 0; for (int l = 1; l < 17; l++) { next[l] = at; at += count[l]; }
            var first = (int[])next.Clone(); for (int s = 0; s < len.Length; s++) if (len[s] > 0) m_Sorted[next[len[s]]++] = s;
            uint code = 0; for (int l = 1; l < 17; l++) { m_Base[l] = first[l] - (int)code; for (int k = 0; k < count[l]; k++, code++) if (l <= Quick) for (int f = (int)code << (Quick - l), e = f + (1 << (Quick - l)); f < e && f < m_Fast.Length; f++) { m_Fast[f] = (ushort)m_Sorted[first[l] + k]; m_FastLen[f] = (byte)l; } m_Limit[l] = code << (16 - l); code <<= 1; }
        }
        public int Read(Crunch c)
        {
            c.Fill(); uint v = c.m_Bits; int q = (int)(v >> (32 - Quick)); int l = m_FastLen[q]; if (l > 0) { c.m_Bits <<= l; c.m_Have -= l; return m_Fast[q]; }
            uint top = v >> 16; for (l = Quick + 1; l < 17; l++) if (top < m_Limit[l]) { c.m_Bits <<= l; c.m_Have -= l; return m_Sorted[m_Base[l] + (int)(top >> (16 - l))]; } throw new InvalidDataException("crunch: no such code");
        }
    }
    static readonly byte[] s_Order = { 17, 18, 19, 20, 0, 8, 7, 9, 6, 10, 5, 11, 4, 12, 3, 13, 2, 14, 1, 15, 16 };
    Table Model()
    {
        int n = Bits(14); if (n == 0) return new Table(Array.Empty<byte>()); var small = new byte[21]; int k = Bits(5); if (k < 1 || k > 21) throw new InvalidDataException("crunch: table"); for (int i = 0; i < k; i++) small[s_Order[i]] = (byte)Bits(3);
        var t = new Table(small); var len = new byte[n];
        for (int at = 0; at < n;)
        {
            int c = t.Read(this); if (c <= 16) { len[at++] = (byte)c; continue; }
            if (c == 17) at += Bits(3) + 3; else if (c == 18) at += Bits(7) + 11; else { int r = c == 19 ? Bits(2) + 3 : Bits(6) + 7; if (at == 0 || at + r > n) throw new InvalidDataException("crunch: repeat"); byte p = len[at - 1]; while (r-- > 0) len[at++] = p; }
            if (at > n) throw new InvalidDataException("crunch: run");
        }
        return new Table(len);
    }

    // The largest level as plain DXT1 (alpha false) or DXT5 blocks.
    public static byte[] Unpack(byte[] data, int w, int h, bool alpha) => new Crunch(data).All(w, h, alpha);
    byte[] All(int w, int h, bool alpha)
    {
        if (U16(0) != 0x4878 || U16(12) != w || U16(14) != h || m_D[17] != 1) throw new InvalidDataException($"crunch: not the expected picture ({U16(12)}x{U16(14)}, {m_D[17]} faces)"); int levels = m_D[16];
        uint[] ce = Array.Empty<uint>(), cs = ce; ushort[] ae = Array.Empty<ushort>(), al = ae;
        (int at, int size, int n) Part(int o) => (U24(o), U24(o + 3), U16(o + 6)); var p = Part(33);
        Start(p.at, p.size); var five = Model(); var six = Model(); ce = new uint[p.n]; uint a = 0, b = 0, c = 0, d = 0, e = 0, f = 0;
        for (int i = 0; i < ce.Length; i++) { a = a + (uint)five.Read(this) & 31; b = b + (uint)six.Read(this) & 63; c = c + (uint)five.Read(this) & 31; d = d + (uint)five.Read(this) & 31; e = e + (uint)six.Read(this) & 63; f = f + (uint)five.Read(this) & 31; ce[i] = c | b << 5 | a << 11 | f << 16 | e << 21 | d << 27; }
        p = Part(41); Start(p.at, p.size); var m = Model(); cs = new uint[p.n]; uint s = 0; for (int i = 0; i < cs.Length; i++) { for (int j = 0; j < 32; j += 4) s ^= (uint)m.Read(this) << j; cs[i] = (s ^ s << 1) & 0xAAAAAAAA | s >> 1 & 0x55555555; }
        if (alpha)
        {
            p = Part(49); Start(p.at, p.size); m = Model(); ae = new ushort[p.n]; int x = 0, y = 0; for (int i = 0; i < ae.Length; i++) { x = x + m.Read(this) & 255; y = y + m.Read(this) & 255; ae[i] = (ushort)(x | y << 8); }
            p = Part(57); Start(p.at, p.size); m = Model(); al = new ushort[p.n * 3]; uint l0 = 0, l1 = 0; ReadOnlySpan<byte> fix = stackalloc byte[] { 0, 2, 3, 4, 5, 6, 7, 1 };
            for (int i = 0; i < p.n; i++) { for (int j = 0; j < 24; j += 6) l0 ^= (uint)m.Read(this) << j; for (int j = 0; j < 24; j += 6) l1 ^= (uint)m.Read(this) << j; uint s0 = 0, s1 = 0; for (int j = 0; j < 24; j += 3) { s0 |= (uint)fix[(int)(l0 >> j & 7)] << j; s1 |= (uint)fix[(int)(l1 >> j & 7)] << j; } al[i * 3] = (ushort)s0; al[i * 3 + 1] = (ushort)(s0 >> 16 | s1 << 8); al[i * 3 + 2] = (ushort)(s1 >> 8); }
        }
        Start(U24(67), U16(65)); var refs = Model(); var endC = Model(); var selC = Model(); Table endA = null, selA = null; if (alpha) { endA = Model(); selA = Model(); }
        int first = U32(70), next = levels > 1 ? U32(74) : m_D.Length; Start(first, next - first);
        int bw = (w + 3) / 4, bh = (h + 3) / 4, size = alpha ? 16 : 8, W = bw + 1 & ~1, H = bh + 1 & ~1; var o = new byte[bw * bh * size]; var above = new (byte r, int c, int a)[W]; int ci = 0, ai = 0, group = 0;
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
        {
            if ((y & 1) == 0 && (x & 1) == 0) group = refs.Read(this); ref var u = ref above[x]; int r;
            if ((y & 1) != 0) r = u.r; else { r = group & 3; group >>= 2; u.r = (byte)(group & 3); group >>= 2; }
            if (r == 0) { ci += endC.Read(this); if (ci >= ce.Length) ci -= ce.Length; u.c = ci; if (alpha) { ai += endA.Read(this); if (ai >= ae.Length) ai -= ae.Length; u.a = ai; } }
            else if (r == 1) { u.c = ci; u.a = ai; } else { ci = u.c; ai = u.a; }
            int sc = selC.Read(this), sa = alpha ? selA.Read(this) * 3 : 0; if (x >= bw || y >= bh) continue; var t = o.AsSpan((y * bw + x) * size);
            if (alpha) { BinaryPrimitives.WriteUInt16LittleEndian(t, ae[ai]); for (int k = 0; k < 3; k++) BinaryPrimitives.WriteUInt16LittleEndian(t[(2 + k * 2)..], al[sa + k]); t = t[8..]; }
            BinaryPrimitives.WriteUInt32LittleEndian(t, ce[ci]); BinaryPrimitives.WriteUInt32LittleEndian(t[4..], cs[sc]);
        }
        return o;
    }
}
