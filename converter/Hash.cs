// MD5 and SHA-256 in plain C#: .NET's own need OpenSSL, which Android doesn't have. For names of files, not for security. From an earlier port by the author. GPL-3.0-or-later.
using System.Buffers.Binary; using System.Numerics;
static class Hash
{
    static readonly uint[] s_K = Enumerable.Range(0, 64).Select(i => (uint)(long)Math.Floor(Math.Abs(Math.Sin(i + 1)) * 4294967296.0)).ToArray(); static readonly int[] s_R = { 7, 12, 17, 22, 5, 9, 14, 20, 4, 11, 16, 23, 6, 10, 15, 21 };
    static readonly uint[] s_Prime = Primes(); static uint[] Primes() { var o = new List<uint>(); for (int n = 2; o.Count < 64; n++) { bool p = true; for (int d = 2; d * d <= n; d++) if (n % d == 0) p = false; if (p) o.Add(Fraction(n)); } return o.ToArray(); }
    // the first 32 bits after the point of a cube root, in whole numbers
    static uint Fraction(int n) { BigInteger v = (BigInteger)n << 96, lo = 0, hi = (BigInteger)1 << 40; while (hi - lo > 1) { var m = (lo + hi) / 2; if (m * m * m <= v) lo = m; else hi = m; } return (uint)(lo & 0xffffffff); }
    static IEnumerable<(byte[] d, int at)> Blocks(byte[][] parts, bool big)
    {
        var b = new byte[64]; int n = 0; long total = 0;
        foreach (var p in parts) { total += p.Length; int i = 0; if (n > 0) { int t = Math.Min(64 - n, p.Length); Array.Copy(p, 0, b, n, t); n += t; i = t; if (n == 64) { yield return (b, 0); n = 0; } } for (; i + 64 <= p.Length; i += 64) yield return (p, i); if (i < p.Length) { Array.Copy(p, i, b, 0, p.Length - i); n = p.Length - i; } }
        b[n++] = 0x80; if (n > 56) { Array.Clear(b, n, 64 - n); yield return (b, 0); n = 0; } Array.Clear(b, n, 64 - n); if (big) BinaryPrimitives.WriteInt64BigEndian(b.AsSpan(56), total * 8); else BinaryPrimitives.WriteInt64LittleEndian(b.AsSpan(56), total * 8); yield return (b, 0);
    }
    public static byte[] Md5(byte[] data)
    {
        uint a0 = 0x67452301, b0 = 0xefcdab89, c0 = 0x98badcfe, d0 = 0x10325476;
        foreach (var (d, at) in Blocks(new[] { data }, false)) { uint a = a0, b = b0, c = c0, e = d0; for (int i = 0; i < 64; i++) { uint f; int g; if (i < 16) { f = b & c | ~b & e; g = i; } else if (i < 32) { f = e & b | ~e & c; g = (5 * i + 1) & 15; } else if (i < 48) { f = b ^ c ^ e; g = (3 * i + 5) & 15; } else { f = c ^ (b | ~e); g = 7 * i & 15; }
                f += a + s_K[i] + BitConverter.ToUInt32(d, at + g * 4); a = e; e = c; c = b; b += BitOperations.RotateLeft(f, s_R[i / 16 * 4 + (i & 3)]); } a0 += a; b0 += b; c0 += c; d0 += e; }
        var o = new byte[16]; int k = 0; foreach (var v in new[] { a0, b0, c0, d0 }) { BinaryPrimitives.WriteUInt32LittleEndian(o.AsSpan(k), v); k += 4; } return o;
    }
    public static byte[] Sha256(params byte[][] parts)
    {
        var h = new uint[] { 0x6a09e667, 0xbb67ae85, 0x3c6ef372, 0xa54ff53a, 0x510e527f, 0x9b05688c, 0x1f83d9ab, 0x5be0cd19 }; var w = new uint[64]; var K = s_Prime;
        foreach (var (d, at) in Blocks(parts, true))
        {
            for (int i = 0; i < 16; i++) w[i] = BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(at + i * 4)); for (int i = 16; i < 64; i++) { uint x = w[i - 15], y = w[i - 2]; w[i] = w[i - 16] + (BitOperations.RotateRight(x, 7) ^ BitOperations.RotateRight(x, 18) ^ x >> 3) + w[i - 7] + (BitOperations.RotateRight(y, 17) ^ BitOperations.RotateRight(y, 19) ^ y >> 10); }
            uint a = h[0], b = h[1], c = h[2], e0 = h[3], e = h[4], f = h[5], g = h[6], q = h[7];
            for (int i = 0; i < 64; i++) { uint t1 = q + (BitOperations.RotateRight(e, 6) ^ BitOperations.RotateRight(e, 11) ^ BitOperations.RotateRight(e, 25)) + (e & f ^ ~e & g) + K[i] + w[i], t2 = (BitOperations.RotateRight(a, 2) ^ BitOperations.RotateRight(a, 13) ^ BitOperations.RotateRight(a, 22)) + (a & b ^ a & c ^ b & c); q = g; g = f; f = e; e = e0 + t1; e0 = c; c = b; b = a; a = t1 + t2; }
            h[0] += a; h[1] += b; h[2] += c; h[3] += e0; h[4] += e; h[5] += f; h[6] += g; h[7] += q;
        }
        var o = new byte[32]; for (int i = 0; i < 8; i++) BinaryPrimitives.WriteUInt32BigEndian(o.AsSpan(i * 4), h[i]); return o;
    }
}
