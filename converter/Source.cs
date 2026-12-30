// Where the game's files come from: a folder, or (on a phone, "--ask <list>") the app that started this program, which may read the folder the player chose while
// this program may not. Then nothing has to be copied: we write "read <offset> <length> <name>" and the app answers on standard input with the length (4 bytes, little
// endian; -1 = it can't) and the bytes. <list>: one "<size> <name>" per file, with "/" in the names. From an earlier port by the author. GPL-3.0-or-later.
static class Source
{
    static string s_Dir; static Dictionary<string, long> s_Sizes; static Stream s_In, s_Out; static readonly object s_Lock = new(); public static long Asked, Bytes;
    public static void Folder(string dir) => s_Dir = dir;
    public static void Ask(string list) { s_Sizes = File.ReadAllLines(list).Where(l => l.Length > 0).ToDictionary(l => l[(l.IndexOf(' ') + 1)..], l => long.Parse(l[..l.IndexOf(' ')]), StringComparer.OrdinalIgnoreCase); s_In = Console.OpenStandardInput(); Console.Out.Flush(); }
    public static bool Exists(string name) => s_Sizes != null ? s_Sizes.ContainsKey(name) : File.Exists(Path.Combine(s_Dir, name));
    // a file of the data folder, or of the Resources folder in it
    public static string Find(string name) => Exists(name) ? name : Exists("Resources/" + name) ? "Resources/" + name : throw Missing(name + " is");
    public static string There(string name) => Exists(name) ? name : Exists("Resources/" + name) ? "Resources/" + name : null; public static bool Asks => s_Sizes != null;
    public static List<string> List(string folder) => (s_Sizes != null ? s_Sizes.Keys.Where(n => n.StartsWith(folder + "/", StringComparison.OrdinalIgnoreCase)) : Directory.GetFiles(Path.Combine(s_Dir, folder), "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(s_Dir, f).Replace('\\', '/'))).Order(StringComparer.Ordinal).ToList();
    public static byte[] All(string name) { using var f = Open(name); var o = new byte[f.Length]; f.ReadExactly(o); return o; }
    public static byte[] Part(string name, long at, long size) { using var f = Open(name); if (at + size > f.Length) throw Missing(name + " is"); f.Position = at; var o = new byte[size]; f.ReadExactly(o); return o; }
    public static Stream Open(string name) => s_Sizes == null ? File.OpenRead(Path.Combine(s_Dir, name)) : s_Sizes.TryGetValue(name, out long n) ? new Asking(name, n) : throw Missing(name + " is");
    public static long Size(string name) => s_Sizes != null ? s_Sizes.GetValueOrDefault(name, -1) : Exists(name) ? new FileInfo(Path.Combine(s_Dir, name)).Length : -1;
    // the player's copy isn't complete: the launcher shows what follows "error"
    public static Exception Missing(string what) { Console.WriteLine($"error {what} missing from the game folder or not complete: copy the game to the phone again"); Console.Out.Flush(); Environment.Exit(1); return new FileNotFoundException(what); }

    // something the app does for us; its answer, a number
    public static int Tell(string line) { lock (s_Lock) { Console.Out.Write(line + "\n"); Console.Out.Flush(); var h = new byte[4]; s_In.ReadExactly(h); return BitConverter.ToInt32(h); } }

    static void Read(string name, long at, Span<byte> to)
    {
        int n = to.Length;
        lock (s_Lock)
        {
            Console.Out.Write($"read {at} {n} {name}\n"); Console.Out.Flush(); var h = new byte[4]; s_In.ReadExactly(h); int got = BitConverter.ToInt32(h);
            if (got != n) throw new IOException($"the app could not read {name} at {at}: {got} of {n} bytes"); s_In.ReadExactly(to); Asked++; Bytes += n;
        }
    }

    // Small reads come from blocks kept in memory (objects lie all over a file: big blocks were read again and again, 51 GB for 13), big ones go straight through. Always returns all that was
    // asked for, up to the end of the file: AssetsTools.NET takes a shorter answer for the end and loses the object. One reader at a time, as with a FileStream.
    const int Block = 1 << 15, Keep = 1024; static readonly Dictionary<(string, long), LinkedListNode<((string, long) k, byte[] d)>> s_Have = new(); static readonly LinkedList<((string, long) k, byte[] d)> s_Order = new();      // 32 MB for all files together
    static byte[] Kept(string name, long at, int size)
    {
        lock (s_Order)
        {
            if (s_Have.TryGetValue((name, at), out var k)) { s_Order.Remove(k); s_Order.AddFirst(k); return k.Value.d; }
            byte[] d; if (s_Have.Count >= Keep) { var last = s_Order.Last!; s_Have.Remove(last.Value.k); s_Order.RemoveLast(); }
            d = new byte[size]; Read(name, at, d); s_Have[(name, at)] = s_Order.AddFirst(((name, at), d)); return d;
        }
    }
    class Asking(string name, long length) : Stream
    {
        long m_Pos, m_At = -1; byte[] m_Block;
        public override int Read(byte[] b, int o, int n) => Read(b.AsSpan(o, n));
        public override int Read(Span<byte> b)
        {
            int want = (int)Math.Min(b.Length, length - m_Pos), done = 0; if (want <= 0) return 0;
            while (done < want)
            {
                int n = want - done;
                if (n >= Block * 2) { n = Math.Min(n, 8 << 20); Source.Read(name, m_Pos, b.Slice(done, n)); }
                else
                {
                    long at = m_Pos / Block * Block; if (at != m_At) { m_Block = Kept(name, at, (int)Math.Min(Block, length - at)); m_At = at; }
                    int i = (int)(m_Pos - at); n = Math.Min(n, m_Block.Length - i); m_Block.AsSpan(i, n).CopyTo(b[done..]);
                }
                m_Pos += n; done += n;
            }
            return done;
        }
        public override long Seek(long o, SeekOrigin w) => m_Pos = w == SeekOrigin.Begin ? o : w == SeekOrigin.Current ? m_Pos + o : length + o;
        public override long Position { get => m_Pos; set => m_Pos = value; }
        public override long Length => length; public override bool CanRead => true; public override bool CanSeek => true; public override bool CanWrite => false;
        public override void Flush() { } public override void SetLength(long n) => throw new NotSupportedException(); public override void Write(byte[] b, int o, int n) => throw new NotSupportedException();
    }
}
