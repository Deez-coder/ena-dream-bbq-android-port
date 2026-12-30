// SHA-1 in plain C#: .NET's own needs OpenSSL, which Android doesn't have. Only for the short keys in .NET library names. GPL-3.0-or-later.
using System.Buffers.Binary; using System.Numerics;
static class Sha1
{
    public static byte[] Of(byte[] data)
    {
        var d = new byte[(data.Length + 72) / 64 * 64]; data.CopyTo(d, 0); d[data.Length] = 0x80; BinaryPrimitives.WriteInt64BigEndian(d.AsSpan(d.Length - 8), data.Length * 8L);
        uint[] h = { 0x67452301, 0xefcdab89, 0x98badcfe, 0x10325476, 0xc3d2e1f0 }; var w = new uint[80];
        for (int at = 0; at < d.Length; at += 64)
        {
            for (int i = 0; i < 80; i++) w[i] = i < 16 ? BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(at + i * 4)) : BitOperations.RotateLeft(w[i - 3] ^ w[i - 8] ^ w[i - 14] ^ w[i - 16], 1);
            uint a = h[0], b = h[1], c = h[2], e = h[3], g = h[4];
            for (int i = 0; i < 80; i++)
            {
                uint f = i < 20 ? (b & c | ~b & e) + 0x5a827999 : i < 40 ? (b ^ c ^ e) + 0x6ed9eba1 : i < 60 ? (b & c | b & e | c & e) + 0x8f1bbcdc : (b ^ c ^ e) + 0xca62c1d6;
                uint t = BitOperations.RotateLeft(a, 5) + f + g + w[i]; g = e; e = c; c = BitOperations.RotateLeft(b, 30); b = a; a = t;
            }
            h[0] += a; h[1] += b; h[2] += c; h[3] += e; h[4] += g;
        }
        var o = new byte[20]; for (int i = 0; i < 5; i++) BinaryPrimitives.WriteUInt32BigEndian(o.AsSpan(i * 4), h[i]); return o;
    }
}
