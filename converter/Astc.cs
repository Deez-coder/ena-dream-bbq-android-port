// Pictures to ASTC, which every Vulkan phone reads, with ARM's encoder (Apache-2.0); the PC's DXT and BC7 are read with AssetRipper.TextureDecoder (MIT). On the PC the encoder's library comes with the Unity editor. From an earlier port by the author, changed for this game. GPL-3.0-or-later.
using System.Runtime.InteropServices; using AssetRipper.TextureDecoder.Bc; using AssetRipper.TextureDecoder.Rgb.Formats;
static class Astc
{
    const string Lib = "astcenc"; public const int Format = 48;      // TextureFormat.ASTC_4x4; 49 5x5, 50 6x6, 51 8x8
    public static int FormatOf(int block) => block switch { 4 => 48, 5 => 49, 6 => 50, 8 => 51, _ => throw new ArgumentException("block " + block) };
    [StructLayout(LayoutKind.Sequential)] struct Image { public uint x, y, z; public int type; public IntPtr data; }
    [DllImport(Lib)] static extern int astcenc_config_init(int profile, uint bx, uint by, uint bz, float quality, uint flags, byte[] config);
    [DllImport(Lib)] static extern int astcenc_context_alloc(byte[] config, uint threads, out IntPtr context, IntPtr parent);      // parent: only our own build (5.x) has it, Unity's ignores it
    [DllImport(Lib)] static extern int astcenc_compress_image(IntPtr context, ref Image image, int[] swizzle, byte[] o, nuint length, uint thread);
    [DllImport(Lib)] static extern int astcenc_compress_reset(IntPtr context);
    [DllImport(Lib)] static extern int astcenc_decompress_image(IntPtr context, byte[] data, nuint length, ref Image image, int[] swizzle, uint thread);
    [DllImport(Lib)] static extern void astcenc_context_free(IntPtr context);
    
    // Our own build (tools/setup/phone-libs.sh) on the phone, next to the program, or when ASTCENC names it; otherwise the Unity editor's. They number the "decompress only" flag differently.
    static readonly string s_Own = OperatingSystem.IsWindows() ? Environment.GetEnvironmentVariable("ASTCENC") : Path.Combine(AppContext.BaseDirectory, "libastcenc.so"); static readonly uint s_DecompressOnly = s_Own != null ? 1u << 4 : 1u << 1;
    public static bool Light;      // smaller, a little softer: for pictures that are all in memory at once (the Supporter Edition's)
    public static float Quality = 60;      // 60 medium, 10 fast, 0 fastest
    static Astc() => NativeLibrary.SetDllImportResolver(typeof(Astc).Assembly, (n, a, p) => n == Lib ? NativeLibrary.Load(s_Own ?? "C:/Program Files/Unity/Hub/Editor/2021.3.45f2/Editor/Data/Tools/astcenc-avx2.dll") : Thin.Find(n));
    public static void Ready() { }      // 
    static void Check(int e) { if (e != 0) throw new Exception("astcenc error " + e); }

    // Unity's mipmap chain: every level's bytes, one after another.
    public static int LevelBytes(int format, int w, int h) => format switch { 10 or 26 => (w + 3) / 4 * ((h + 3) / 4) * 8, 12 or 25 or 24 or 27 => (w + 3) / 4 * ((h + 3) / 4) * 16, 3 => w * h * 3, 4 or 5 or 14 => w * h * 4, _ => throw new ArgumentException("format " + format) };
    // Rows y to y + n of a level as RGBA, 8 bits each; y is a multiple of 4. 10 DXT1, 12 DXT5, 25 BC7, 3 RGB24, 4 RGBA32.
    static void Rgba(ReadOnlySpan<byte> d, int format, int w, int y, int n, Span<byte> o)
    {
        o = o[..(w * n * 4)]; int line = (w + 3) / 4 * (format == 10 ? 8 : 16), at = y / 4 * line, size = (n + 3) / 4 * line;
        switch (format)
        {
            case 10: Bc1.Decompress<ColorRGBA<byte>, byte>(d.Slice(at, size), w, n, o); return;
            case 12: Bc3.Decompress<ColorRGBA<byte>, byte>(d.Slice(at, size), w, n, o); return;
            case 25: Bc7.Decompress<ColorRGBA<byte>, byte>(d.Slice(at, size), w, n, o); return;
            case 3: d = d.Slice(w * y * 3, w * n * 3); for (int i = 0; i < w * n; i++) { o[i * 4] = d[i * 3]; o[i * 4 + 1] = d[i * 3 + 1]; o[i * 4 + 2] = d[i * 3 + 2]; o[i * 4 + 3] = 255; } return;
            case 4: d.Slice(w * y * 4, w * n * 4).CopyTo(o); return;
        }
        throw new ArgumentException("format " + format);
    }
    // One encoder per thread and kind; the last few are kept, as making one takes a moment and about 10 MB.
    [ThreadStatic] static List<((bool srgb, int block) kind, IntPtr c)>? t_Contexts;
    static IntPtr Context(bool srgb, int block)
    {
        t_Contexts ??= new(); int i = t_Contexts.FindIndex(x => x.kind == (srgb, block)); if (i >= 0) { var had = t_Contexts[i]; t_Contexts.RemoveAt(i); t_Contexts.Add(had); Check(astcenc_compress_reset(had.c)); return had.c; }
        if (t_Contexts.Count == 3) { astcenc_context_free(t_Contexts[0].c); t_Contexts.RemoveAt(0); }
        var config = new byte[4096]; Check(astcenc_config_init(srgb ? 0 : 1, (uint)block, (uint)block, 1, Quality, 0, config)); Check(astcenc_context_alloc(config, 1, out var c, IntPtr.Zero)); t_Contexts.Add(((srgb, block), c)); return c;
    }
    // Before a worker thread ends.
    public static void Done() { if (t_Contexts != null) foreach (var (_, c) in t_Contexts) astcenc_context_free(c); t_Contexts = null; t_Px = t_Back = t_Out = null; }
    // A picture is worked on in strips: ASTC blocks don't depend on each other, so the result is the same, and a phone has little memory. 240 rows are whole blocks of 4, 5 and 6.
    const int Strip = 240; static readonly int[] s_Rgba = { 0, 1, 2, 3 };
    [ThreadStatic] static byte[]? t_Px, t_Back, t_Out;
    static byte[] Room(ref byte[]? b, int n) { if (b == null || b.Length < n) b = GC.AllocateUninitializedArray<byte>(n); return b; }
    delegate void Rows(int y, int n, byte[] o);
    // One level into o. Returns the peak signal to noise of the result (99 = identical) if check, else 99.
    static double Level(Rows rows, int w, int h, bool srgb, int block, bool normal, bool check, Stream o)
    {
        int most = Math.Min(h, Strip); var px = Room(ref t_Px, w * most * 4); var res = Room(ref t_Out, (w + block - 1) / block * ((most + block - 1) / block) * 16); var back = check ? Room(ref t_Back, w * most * 4) : null; var c = Context(srgb, block); double e = 0, ea = 0; long count = 0;
        for (int y = 0; y < h; y += Strip)
        {
            int n = Math.Min(Strip, h - y), size = (w + block - 1) / block * ((n + block - 1) / block) * 16; rows(y, n, px); if (normal) for (int i = 0; i < w * n * 4; i += 4) { px[i] = 255; px[i + 2] = 255; }
            if (y > 0) Check(astcenc_compress_reset(c)); Run(px, w, n, (ref Image im) => astcenc_compress_image(c, ref im, s_Rgba, res, (nuint)size, 0)); o.Write(res, 0, size);
            if (check) { Run(back!, w, n, (ref Image im) => astcenc_decompress_image(c, res, (nuint)size, ref im, s_Rgba, 0)); Errors(px, back!, w * n * 4, normal, ref e, ref ea, ref count); }
        }
        if (!check) return 99; double Of(double x, long k) => x == 0 ? 99 : 10 * Math.Log10(255.0 * 255 * k / x); return Math.Min(Of(e, count), normal ? 99 : Of(ea, (long)w * h));
    }
    delegate int Call(ref Image im);
    static void Run(byte[] px, int w, int h, Call f)
    {
        var pin = GCHandle.Alloc(px, GCHandleType.Pinned); var slices = GCHandle.Alloc(new[] { pin.AddrOfPinnedObject() }, GCHandleType.Pinned);
        try { var im = new Image { x = (uint)w, y = (uint)h, z = 1, data = slices.AddrOfPinnedObject() }; Check(f(ref im)); } finally { pin.Free(); slices.Free(); }
    }
    // Colour: red, green and blue weighted by alpha (what is seen). Normal maps: green and alpha, the two that carry the direction.
    static void Errors(byte[] a, byte[] b, int size, bool normal, ref double e, ref double ea, ref long n)
    {
        for (int i = 0; i < size; i += 4)
            if (normal) { double x = a[i + 3] - b[i + 3], y = a[i + 1] - b[i + 1]; e += x * x + y * y; n += 2; }
            else { double al = a[i + 3] / 255.0, da = a[i + 3] - b[i + 3]; ea += da * da; for (int k = 0; k < 3; k++) { double d = (a[i + k] - b[i + k]) * al; e += d * d; } n += 3; }
    }
    public static byte[] Decode(byte[] blocks, int w, int h, bool srgb, int block)
    {
        var config = new byte[4096]; Check(astcenc_config_init(srgb ? 0 : 1, (uint)block, (uint)block, 1, 60, s_DecompressOnly, config)); Check(astcenc_context_alloc(config, 1, out var c, IntPtr.Zero));
        var back = new byte[w * h * 4]; try { Run(back, w, h, (ref Image im) => astcenc_decompress_image(c, blocks, (nuint)blocks.Length, ref im, s_Rgba, 0)); } finally { astcenc_context_free(c); } return back;
    }

    // One Unity picture (all faces, all mipmaps) to the largest block size that is still good enough. Results are kept in a folder, so the next pack is quick.
    // Of crunched pictures only the largest level is unpacked; the smaller ones are made here.
    // A finished picture: in memory, or in the cache file it was written to (12 bytes in front: format, quality).
    public sealed class Result
    {
        public readonly int Format; public readonly double Db; public readonly string? File; readonly byte[]? m_Data; public readonly long Length;
        public Result(int format, byte[] data, double db) { Format = format; m_Data = data; Db = db; Length = data.Length; }
        public Result(string file) { File = file; using var f = System.IO.File.OpenRead(file); var h = new byte[12]; f.ReadExactly(h); Format = BitConverter.ToInt32(h, 0); Db = BitConverter.ToDouble(h, 4); Length = f.Length - 12; }
        public byte[] Data => m_Data ?? System.IO.File.ReadAllBytes(File!)[12..];
        public void CopyTo(Stream o) { if (m_Data != null) { o.Write(m_Data); return; } using var f = System.IO.File.OpenRead(File!); f.Position = 12; f.CopyTo(o, 1 << 20); }
    }
    // About what Best keeps in memory for a picture, in bytes.
    public static long Need(int format, int w, int h) => (long)w * h * (format is 28 ? 2 : format is 29 ? 5 : format is 3 or 4 ? 11 : 3) / 2 + (long)w * Math.Min(h, Strip) * 9;
    public static Result Best(string name, byte[] raw, int format, int w, int h, int mips, int faces, bool srgb, bool normal, string cache)
    {
        var key = Convert.ToHexString(Hash.Sha256(raw))[..32]; var file = Path.Combine(cache, $"{key}-{w}x{h}-{mips}-{faces}-{(srgb ? 1 : 0)}{(normal ? 1 : 0)}-v1{(Light ? "l" : "")}{(Quality == 60 ? "" : "-q" + (int)Quality)}");
        if (File.Exists(file)) return new Result(file);
        bool small = (long)w * h <= 256 * 256; var exact = new MemoryStream(); int at = 0, block = 0; double db = 0; string part = file + ".part" + Environment.CurrentManagedThreadId;
        using (var o = File.Create(part))
        {
            o.Position = 12;
            void One(Rows rows, int a, int b, bool first)
            {
                if (small) { var px = new byte[a * b * 4]; rows(0, b, px); if (normal) for (int i = 0; i < px.Length; i += 4) { px[i] = 255; px[i + 2] = 255; } exact.Write(px); }      // at most 256 rows, but Rows gives any number of them
                if (!first) { Level(rows, a, b, srgb, block, normal, false, o); return; }
                foreach (var (size, need) in normal ? new[] { (5, 38.0), (4, 0.0) } : Light ? new[] { (6, 36.0), (5, 34.0), (4, 0.0) } : new[] { (6, 42.0), (5, 40.0), (4, 0.0) }) { o.SetLength(12); o.Position = 12; db = Level(rows, a, b, srgb, size, normal, true, o); block = size; if (db >= need) break; }
            }
            if (format is 28 or 29)
            {
                if (faces != 1) throw new Exception(name + ": crunched cube"); var blocks = Crunch.Unpack(raw, w, h, format == 29); raw = null!; int f = format == 28 ? 10 : 12;
                One((y, n, to) => Rgba(blocks, f, w, y, n, to), w, h, true); byte[] next = Array.Empty<byte>(); int a = Math.Max(1, w / 2), b = Math.Max(1, h / 2);
                if (mips > 1) { next = new byte[a * b * 4]; var px = Room(ref t_Px, w * Math.Min(h, Strip) * 4); for (int y = 0; y < h; y += Strip) { int n = Math.Min(Strip, h - y); Rgba(blocks, f, w, y, n, px); Half(px, w, n, srgb, next.AsSpan(y / 2 * a * 4)); } blocks = null; }
                for (int m = 1; m < mips; m++)      // the smaller ones from the untouched picture
                {
                    var px = next; int pw = a, ph = b; One((y, n, to) => px.AsSpan(y * pw * 4, n * pw * 4).CopyTo(to), a, b, false); if (m == mips - 1) break;
                    a = Math.Max(1, a / 2); b = Math.Max(1, b / 2); next = new byte[a * b * 4]; Half(px, pw, ph, srgb, next);
                }
            }
            else
            {
                for (int f = 0; f < faces; f++) for (int m = 0, a = w, b = h; m < mips; m++, a = Math.Max(1, a / 2), b = Math.Max(1, b / 2)) { int size = LevelBytes(format, a, b), from = at, lw = a; One((y, n, to) => Rgba(raw.AsSpan(from, size), format, lw, y, n, to), a, b, f == 0 && m == 0); at += size; }
                if (at != raw.Length) throw new Exception($"{name}: {raw.Length} bytes, expected {at}");
            }
            // small pictures that suffer (pixel art, text, thin lines) stay exact
            bool keep = db < 36 && small; if (keep) { o.SetLength(12); o.Position = 12; exact.WriteTo(o); }
            o.Position = 0; o.Write(BitConverter.GetBytes(keep ? 4 : FormatOf(block))); o.Write(BitConverter.GetBytes(keep ? 99.0 : db));
        }
        lock (s_Rgba) if (File.Exists(file)) File.Delete(part); else File.Move(part, file);      // the same picture can be in the game twice, and two threads at it
        return new Result(file);
    }
    static readonly float[] s_Linear = Enumerable.Range(0, 256).Select(i => MathF.Pow(i / 255f, 2.2f)).ToArray();
    static void Half(byte[] p, int w, int h, bool srgb, Span<byte> o)      // average of 2x2, in linear light, colours weighted by how visible they are
    {
        int a = Math.Max(1, w / 2), b = Math.Min(Math.Max(1, h / 2), o.Length / a / 4); Span<float> c = stackalloc float[3], plain = stackalloc float[3];      // outside the loops: the stack is only freed at the end of the function
        for (int y = 0; y < b; y++) for (int x = 0; x < a; x++)
        {
            float al = 0, all = 0; c.Clear(); plain.Clear();
            for (int k = 0; k < 4; k++) { int i = (Math.Min(h - 1, y * 2 + k / 2) * w + Math.Min(w - 1, x * 2 + k % 2)) * 4; float v = p[i + 3] / 255f; al += v; all += v; for (int q = 0; q < 3; q++) { float u = srgb ? s_Linear[p[i + q]] : p[i + q] / 255f; c[q] += u * v; plain[q] += u; } }
            int j = (y * a + x) * 4; for (int q = 0; q < 3; q++) { float u = all > 0 ? c[q] / all : plain[q] / 4; o[j + q] = (byte)Math.Clamp((srgb ? MathF.Pow(u, 1 / 2.2f) : u) * 255 + .5f, 0, 255); } o[j + 3] = (byte)(al / 4 * 255 + .5f);
        }
    }
}
