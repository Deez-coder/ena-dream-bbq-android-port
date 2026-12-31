// Turns the player's own PC levels into bundles the app can load. Game (2021.3.35f1) and app (2021.3.45f2) share their data layout, so objects keep their
// bytes and path IDs; only references between files, places of streamed data and shaders change. Method from an earlier port by the author. GPL-3.0-or-later.
//   ena-convert keywords <data> <classdata.tpk> <levels> <out.txt>          shader + keyword sets of the levels' materials
//   ena-convert script   <data> <classdata.tpk> <class,class> <out.txt>     every value of the script objects of these classes in the shared files
//   ena-convert settings <data> <classdata.tpk> <out.txt>                    tags, layers, physics, time and quality settings
//   ena-convert aa       <data> <classdata.tpk> <out dir> [--pc]             the Addressables folder (dialogue, sound banks) for Android; Supporter Edition extras stay out
//   ena-convert pack     <data> <classdata.tpk> <levels> <kit> <out dir> [--view] [--windows]
//   ena-convert videos   <data> <classdata.tpk> <levels> [<folder>]         the videos the levels use, one line each: "video <file> <offset> <size> <width> <height> <name>"; <folder>: also written there; --have <out dir>: not those whose bundle is already there
//   ena-convert thin     <play folder> <classdata.tpk> <out file>            simpler versions of the heaviest models, for far away (Thin.cs)
//   ena-convert walls    <play folder> <classdata.tpk> <out file>            the big surfaces of the models in finished packs (Walls.cs)
//   ena-convert shaders  <data> <classdata.tpk> <levels> <private dir>      properties, passes and D3D programs of the levels' shaders. The output is the game's: never publish it
// --astc <cache folder>: pictures to ASTC, and no second copy in memory. --quality <0 to 100>: the encoder's effort (60; the phone uses less). --jobs <n>: pictures at once; --memory <MB>: what they may use together.
// On the phone (InstallService): --ask <list> = the app reads the player's files for us (Source.cs); only <data>/Managed is a real folder. --resume = keep bundles that are already there.
// --gone = "gone <name>" for every original that is not needed any more (pack, aa). Mode videos: "alone <file>" = holds nothing but videos; --videos: those converted there don't need their original.
// --tidy = delete each picture from the cache and each video once it is stored. Lines "progress <done> <of>" and "finished" are for the app.
// --videos <folder>: <clip name>.mp4 or .split.mp4 (H.264, tools/videos.sh) in there takes the place of that VP8 video, so the phone's video chip decodes it
// <levels>: level6,level10. <kit>: shaders, shaders.txt, template-data, template-<scene> (tools/kit.sh)
//   ena-convert supporter <data> <classdata.tpk> <out bundle> --astc <cache> --videos <folder> [--webm <folder>] [--memory <MB>] [--pc]      the Supporter Edition's extras (Bundle.cs); the app only calls it for players who have its bonus files
// --view leaves script components out. For checks in a Windows player: --windows keeps the PC shaders, --pc uses ours (with a kit built for Windows).
using System.Text; using AssetsTools.NET; using AssetsTools.NET.Extra;
const string App = "2021.3.45f2";
if (Environment.GetEnvironmentVariable("ENA_CHECK") != null) AppDomain.CurrentDomain.AssemblyLoad += (_, e) => { if (e.LoadedAssembly.GetName().Name!.Contains("Cryptography")) { Console.WriteLine("CRYPTOGRAPHY IS USED (Android has none): " + Environment.StackTrace); Environment.Exit(3); } };
string? Opt(string n) { int i = Array.IndexOf(args, n); return i < 0 ? null : args[i + 1]; }
if (args[0] == "thin") { Thin.Run(args[1], args[2], args[3]); return; }
if (args[0] == "walls") { Walls.Run(args[1], args[2], args[3]); return; }
string mode = args[0], data = args[1]; if (Opt("--ask") is { } asked) Source.Ask(asked); else Source.Folder(data); bool resume = args.Contains("--resume"), tidy = args.Contains("--tidy");
if (Opt("--quality") is { } ql) Astc.Quality = int.Parse(ql); int cores = Opt("--jobs") is { } jn ? int.Parse(jn) : Math.Max(2, Environment.ProcessorCount / 2);
Astc.Ready(); bool windows = args.Contains("--windows"), view = args.Contains("--view");
if (mode == "supporter") { Supporter.Run(data, args[2], args[3], Opt("--astc")!, Opt("--videos")!, Opt("--webm"), cores, (Opt("--memory") is { } sm ? long.Parse(sm) : 2000) << 20, args.Contains("--pc")); return; }
var am = new AssetsManager { UseTemplateFieldCache = true, UseMonoTemplateFieldCache = true }; am.LoadClassPackage(args[2]); am.MonoTempGenerator = new MonoCecilTempGenerator(Path.Combine(data, "Managed"));

var open = new Dictionary<string, Src>();
Src Open(string n)
{
    n = n.ToLower(); if (open.TryGetValue(n, out var s)) return s;
    var fn = Source.Find(n); var from = Source.Open(fn); var h = new byte[32]; from.ReadAtLeast(h, 32, false); from.Position = 0;      // version (22 = Unity 2020 and later) and length are in the first bytes
    if (System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(h.AsSpan(8)) >= 22 && from.Length < System.Buffers.Binary.BinaryPrimitives.ReadInt64BigEndian(h.AsSpan(24))) throw Source.Missing(n + " is");
    var i = am.LoadAssetsFile(from, Path.Combine(data, fn), false); if (am.ClassDatabase == null) am.LoadClassDatabaseFromPackage(i.file.Metadata.UnityVersion);
    return open[n] = new Src(n, i, i.file.AssetInfos.ToDictionary(a => a.PathId), i.file.Metadata.Externals.Select(e => Path.GetFileName(e.PathName).ToLower()).ToArray());
}
string Ext(Src s, int fid) => fid == 0 ? s.Name : s.Needs[fid - 1];
bool Engine(string n) => n is "unity default resources" or "unity_builtin_extra";
Open("globalgamemanagers.assets");      // first: AssetsTools.NET looks script types up in it; without it a script's own fields go missing without an error
var gg = Open("globalgamemanagers");
AssetTypeValueField Read(Src s, AssetFileInfo a) => am.GetBaseField(s.I, a);

string ShaderName(Src s, AssetTypeValueField p)
{
    long id = p["m_PathID"].AsLong; if (id == 0) return ""; var t = Open(Ext(s, p["m_FileID"].AsInt));
    return t.ById.TryGetValue(id, out var a) && a.TypeId == 48 ? Read(t, a)["m_ParsedForm"]["m_Name"].AsString : "?" + t.Name + ":" + id;
}

if (mode == "settings") { ProjectSettings(args[3]); return; }
if (mode == "aa") { Addressables(args[3]); return; }
if (mode == "script")
{
    var want = args[3].Split(',').ToHashSet(); using var w = new StreamWriter(args[4]);
    foreach (var f in Directory.GetFiles(data).Select(Path.GetFileName).Where(f => f!.EndsWith(".assets") || f == "globalgamemanagers"))
    {
        var s = Open(f!);
        foreach (var a in s.ById.Values.Where(a => a.TypeId == 114))
        {
            var head = Read(s, a); var sp = head["m_Script"]; if (sp["m_PathID"].AsLong == 0) continue; var t = Open(Ext(s, sp["m_FileID"].AsInt));
            if (!t.ById.TryGetValue(sp["m_PathID"].AsLong, out var sa)) continue; var cls = Read(t, sa)["m_ClassName"].AsString; if (!want.Contains(cls)) continue;
            w.WriteLine($"=== {f}:{a.PathId} {cls} '{head["m_Name"].AsString}'"); Dump(head, "  ");
        }
    }
    void Dump(AssetTypeValueField v, string pad)
    {
        foreach (var c in v.Children)
            if (c.TypeName.StartsWith("PPtr<")) w.WriteLine($"{pad}{c.FieldName}: {c.TypeName} {c["m_FileID"].AsInt}:{c["m_PathID"].AsLong}");
            else if (c.Value != null && c.Children.Count == 0) w.WriteLine($"{pad}{c.FieldName} = {c.AsString}");
            else { w.WriteLine($"{pad}{c.FieldName}:"); Dump(c, pad + "  "); }
    }
    return;
}

// 1. everything the levels reach
var levels = args[3].Split(','); var unreadable = new List<string>();
var refs = new Dictionary<(string f, long id), List<(string f, long id)>>();
List<(string f, long id)> Refs((string f, long id) k)
{
    if (refs.TryGetValue(k, out var l)) return l; refs[k] = l = new(); var s = Open(k.f); var a = s.ById[k.id]; if (a.TypeId is 28 or 43 or 83 or 115 or 150 || a.TypeId == 48 && !windows) return l;      // the game's own shaders can borrow passes from others (UsePass)
    AssetTypeValueField b; try { b = Read(s, a); } catch (Exception e) { unreadable.Add($"{k.f}:{k.id} type {a.TypeId}: {e.Message}"); return l; }
    void Walk(AssetTypeValueField f)
    {
        if (f.TypeName.StartsWith("PPtr<")) { long id = f["m_PathID"].AsLong; if (id != 0) l.Add((Ext(s, f["m_FileID"].AsInt), id)); return; }
        foreach (var c in f.Children) if (c.Children.Count > 0) Walk(c);
    }
    Walk(b); return l;
}
Dictionary<(string f, long id), int> Reach(IEnumerable<(string f, long id)> roots)
{
    var seen = new Dictionary<(string f, long id), int>(); var q = new Queue<(string f, long id)>(roots);
    while (q.Count > 0)
    {
        var k = q.Dequeue(); if (seen.ContainsKey(k) || Engine(k.f) || !Open(k.f).ById.TryGetValue(k.id, out var a)) continue;
        if (view && a.TypeId is 114 or 115 && view) continue; seen[k] = a.TypeId; foreach (var r in Refs(k)) q.Enqueue(r);
    }
    return seen;
}
var reach = levels.ToDictionary(l => l, l => Reach(Open(l).I.file.AssetInfos.Select(a => (l, a.PathId))));
var all = new Dictionary<(string f, long id), int>(); foreach (var r in reach.Values) foreach (var (k, t) in r) all[k] = t;
// what the game loads by name (Resources.Load), and its own rendering set-up, which no level names
AssetTypeValueField Manager(int type) => Read(gg, gg.I.file.AssetInfos.First(a => a.TypeId == type));
var resources = new List<(string path, string f, long id)>();
if (!view && mode is "pack" or "keywords" && !args.Contains("--no-resources"))
{
    foreach (var c in Manager(147)["m_Container"]["Array"].Children) { var p = c["second"]; if (p["m_PathID"].AsLong != 0) resources.Add(("res/" + c["first"].AsString.ToLower(), Ext(gg, p["m_FileID"].AsInt), p["m_PathID"].AsLong)); }
    foreach (var q in Manager(47)["m_QualitySettings"]["Array"].Children) { var p = q["customRenderPipeline"]; if (p["m_PathID"].AsLong != 0) resources.Add(("pipeline/" + q["name"].AsString.ToLower(), Ext(gg, p["m_FileID"].AsInt), p["m_PathID"].AsLong)); }
    resources.RemoveAll(x => Engine(x.f)); foreach (var (k, t) in Reach(resources.Select(x => (x.f, x.id)))) all[k] = t;
}
Console.WriteLine($"{all.Count} objects reached; {unreadable.Count} unreadable {string.Join(" | ", unreadable.Take(5))}");

if (mode == "keywords")
{
    var sets = new SortedDictionary<string, int>(StringComparer.Ordinal);
    foreach (var k in all.Where(x => x.Value == 21).Select(x => x.Key)) { var s = Open(k.f); var m = Read(s, s.ById[k.id]); var n = ShaderName(s, m["m_Shader"]) + "\t" + string.Join(" ", m["m_ValidKeywords"]["Array"].Children.Select(c => c.AsString).Order(StringComparer.Ordinal)); sets[n] = sets.GetValueOrDefault(n) + 1; }
    File.WriteAllLines(args[4], sets.Keys); foreach (var (n, c) in sets) Console.WriteLine($"{c,4} {n}"); return;
}
if (mode == "shaders")
{
    Directory.CreateDirectory(args[4]); var by = all.Where(x => x.Value == 21).Select(x => x.Key).GroupBy(k => { var s = Open(k.f); var p = Read(s, s.ById[k.id])["m_Shader"]; return (f: Ext(s, p["m_FileID"].AsInt), id: p["m_PathID"].AsLong); });
    foreach (var g in by)
    {
        if (g.Key.id == 0 || !Open(g.Key.f).ById.TryGetValue(g.Key.id, out var a) || a.TypeId != 48) continue; var b = Read(Open(g.Key.f), a); var pf = b["m_ParsedForm"]; var nm = pf["m_Name"].AsString; var dir = Directory.CreateDirectory(Path.Combine(args[4], string.Concat(nm.Select(c => char.IsLetterOrDigit(c) ? c : '_')))).FullName;
        using var w = new StreamWriter(Path.Combine(dir, "info.txt")); w.WriteLine(nm);
        foreach (var q in pf["m_PropInfo"]["m_Props"]["Array"].Children) w.WriteLine($"property {q["m_Name"].AsString} \"{q["m_Description"].AsString}\" type {q["m_Type"].AsInt} flags {q["m_Flags"].AsUInt} def {string.Join(",", q.Children.Where(c => c.FieldName.StartsWith("m_DefValue")).Select(c => c.AsString))} tex {q["m_DefTexture"]["m_DefaultName"].AsString}");
        int si = 0; foreach (var ss in pf["m_SubShaders"]["Array"].Children) { w.WriteLine($"SUBSHADER {si} lod {ss["m_LOD"].AsInt} tags {Tags(ss["m_Tags"])}"); int pi = 0;
            foreach (var ps in ss["m_Passes"]["Array"].Children) { var st = ps["m_State"]; string V(AssetTypeValueField f) => f["name"].AsString is var n && n != "" && n != "<noninit>" ? "[" + n + "]" : f["val"].AsString; var bl = st["rtBlend0"];
                w.WriteLine($" PASS {si}.{pi} type {ps["m_Type"].AsInt} name '{st["m_Name"].AsString}' use '{ps["m_UseName"].AsString}' tags {Tags(st["m_Tags"])} blend {V(bl["srcBlend"])} {V(bl["destBlend"])} alpha {V(bl["srcBlendAlpha"])} {V(bl["destBlendAlpha"])} op {V(bl["blendOp"])} mask {V(bl["colMask"])} ztest {V(st["zTest"])} zwrite {V(st["zWrite"])} cull {V(st["culling"])} offset {V(st["offsetFactor"])},{V(st["offsetUnits"])} toMask {V(st["alphaToMask"])} stencil ref {V(st["stencilRef"])} comp {V(st["stencilOp"]["comp"])} pass {V(st["stencilOp"]["pass"])}");
                foreach (var pr in new[] { "progVertex", "progFragment" }) foreach (var sp in ps[pr]["m_SubPrograms"]["Array"].Children) w.WriteLine($"  {pr} blob {sp["m_BlobIndex"].AsUInt} gpu {sp["m_GpuProgramType"].AsInt} keywords {string.Join(" ", sp["m_KeywordIndices"]["Array"].Children.Select(k => pf["m_KeywordNames"]["Array"].Children[(int)k.AsUInt].AsString))}"); pi++; } si++; }
        foreach (var mk in g) { var ms = Open(mk.f); var m = Read(ms, ms.ById[mk.id]); var sp = m["m_SavedProperties"]; w.WriteLine($"material {mk.f}:{mk.id} '{m["m_Name"].AsString}' queue {m["m_CustomRenderQueue"].AsInt} keywords {string.Join(" ", m["m_ValidKeywords"]["Array"].Children.Select(c => c.AsString))}"); foreach (var e in sp["m_Floats"]["Array"].Children) w.Write($" {e["first"].AsString}={e["second"].AsString}"); foreach (var e in sp["m_Colors"]["Array"].Children) w.Write($" {e["first"].AsString}=({string.Join(",", e["second"].Children.Select(c => c.AsString))})"); w.WriteLine(); foreach (var e in sp["m_TexEnvs"]["Array"].Children) if (e["second"]["m_Texture"]["m_PathID"].AsLong != 0) w.WriteLine($"  tex {e["first"].AsString} {e["second"]["m_Texture"]["m_PathID"].AsLong} scale {e["second"]["m_Scale"]["x"].AsString},{e["second"]["m_Scale"]["y"].AsString}"); }
        // the programs: LZ4 parts, each with a table of (offset, length, segment)
        var blob = b["compressedBlob"]["Array"].AsByteArray; uint At(string n) => b[n]["Array"].Children[0]["Array"].Children[0].AsUInt; var parts = b["offsets"]["Array"].Children[0]["Array"].Children.Select((c, i) => (o: c.AsUInt, c: b["compressedLengths"]["Array"].Children[0]["Array"].Children[i].AsUInt, d: b["decompressedLengths"]["Array"].Children[0]["Array"].Children[i].AsUInt)).ToList(); int seg = 0;
        foreach (var (o, c, d) in parts) File.WriteAllBytes(Path.Combine(dir, $"seg{seg++}.bin"), Bundle.Lz4(blob.AsSpan((int)o, (int)c), (int)d));
        Console.WriteLine($"{nm}: {parts.Count} parts, {g.Count()} materials");
    }
    return;
}
// Which files beside the levels (.resS, .resource) each file's objects read, and whether they are there and long enough: a copy to the phone can miss files or stop in the middle of one. To be called before anything is converted or deleted.
// Videos that are converted already (--videos) don't need theirs. weight: bytes of such data per file.
string? Converted(string clip) => Opt("--videos") is { } v ? new[] { ".split.mp4", ".mp4" }.Select(x => Path.Combine(v, clip + x)).FirstOrDefault(File.Exists) : null;
Dictionary<string, HashSet<string>> Streams(Func<string, bool> have, out HashSet<string> onlyVideos, out Dictionary<string, long> weight)
{
    weight = new();
    var needs = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase); var ends = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase); HashSet<string> others = new(StringComparer.OrdinalIgnoreCase), videoFiles = new(StringComparer.OrdinalIgnoreCase);
    foreach (var (k, t) in all.Where(x => x.Value is 28 or 43 or 83 or 89 or 187 or 188 or 117 or 329))
    {
        var b = Read(Open(k.f), Open(k.f).ById[k.id]);
        foreach (var (o, p, a, n) in new[] { ("m_StreamData", "path", "offset", "size"), ("m_Resource", "m_Source", "m_Offset", "m_Size"), ("m_ExternalResources", "m_Source", "m_Offset", "m_Size") })
        {
            var d = b[o]; if (d.IsDummy || d[p].AsString == "" || d[n].AsLong == 0) continue; var f = Path.GetFileName(d[p].AsString); if (t != 329) others.Add(f); weight[k.f] = weight.GetValueOrDefault(k.f) + d[n].AsLong;
            if (t == 329 && Converted(b["m_Name"].AsString) != null) { videoFiles.Add(f); continue; } if (t == 329) videoFiles.Add(f); if (!needs.TryGetValue(f, out var by)) needs[f] = by = new(); by.Add(k.f);
            if (!have(k.f)) ends[f] = Math.Max(ends.GetValueOrDefault(f), d[a].AsLong + d[n].AsLong);
        }
    }
    long Size(string f) => Math.Max(Source.Size(f), Source.Size("Resources/" + f)); var bad = ends.Where(e => Size(e.Key) < e.Value).Select(e => e.Key).Order().ToList(); if (bad.Count > 0) throw Source.Missing(string.Join(", ", bad.Take(5)) + (bad.Count > 5 ? $" and {bad.Count - 5} more" : "") + (bad.Count > 1 ? " are" : " is"));
    onlyVideos = videoFiles.Where(f => !others.Contains(f) && Source.There(f) != null).ToHashSet(); return needs;
}
if (mode == "videos")
{
    var names = Scenes(); bool Have(string f) => Opt("--have") is { } h && File.Exists(Path.Combine(h, levels.Contains(f) ? Path.GetFileNameWithoutExtension(names[int.Parse(f["level".Length..])]).ToLower() : "data-" + f.Replace('.', '-')));
    foreach (var k in all.Where(x => x.Value == 329 && !Have(x.Key.f)).Select(x => x.Key).OrderBy(k => k.f, StringComparer.Ordinal).ThenBy(k => k.id))
    {
        var b = Read(Open(k.f), Open(k.f).ById[k.id]); var r = b["m_ExternalResources"]; string n = b["m_Name"].AsString, f = Path.GetFileName(r["m_Source"].AsString); bool done = Converted(n) != null; f = done ? Source.There(f) ?? f : Source.Find(f); long at = r["m_Offset"].AsLong, size = r["m_Size"].AsLong;
        if (!done && at + size > Source.Size(f)) throw Source.Missing(f + " is"); Console.WriteLine($"video {f} {at} {size} {b["Width"].AsUInt} {b["Height"].AsUInt} {n}"); if (args.Length > 4 && !args[4].StartsWith("--")) File.WriteAllBytes(Path.Combine(args[4], n + ".webm"), Source.Part(f, at, size));
    }
    Streams(Have, out var alone, out _); foreach (var f in alone) Console.WriteLine("alone " + Source.Find(f));      // nothing but videos in it: not needed once they are converted
    Console.WriteLine("finished"); return;
}
if (mode != "pack") throw new ArgumentException("unknown mode " + mode);

// 2. the app's shaders: name -> path ID in their bundle
string kit = args[4], outDir = Directory.CreateDirectory(args[5]).FullName, shaderUrl = ""; var shaderId = new Dictionary<string, long>(); var replace = new Dictionary<string, string>();
if (!windows)
{
    var sb = am.LoadBundleFile(Path.Combine(kit, "shaders")); var sf = am.LoadAssetsFileFromBundle(sb, 0, false); var cab = sb.file.BlockAndDirInfo.DirectoryInfos[0].Name; shaderUrl = $"archive:/{cab}/{cab}";
    foreach (var a in sf.file.GetAssetsOfType(AssetClassID.Shader)) shaderId[am.GetBaseField(sf, a)["m_ParsedForm"]["m_Name"].AsString] = a.PathId;
    replace = File.ReadAllLines(Path.Combine(kit, "shaders.txt")).Select(l => l.Split('\t')).ToDictionary(l => l[0], l => l[1]);
}

// 3. where each file ends up. A file without objects crashes the Android player, so such files are left out.
bool Kept(int type) => type != 150 && (windows || type != 48);
var used = all.Where(x => Kept(x.Value)).GroupBy(x => x.Key.f).ToDictionary(g => g.Key, g => g.Select(x => x.Key.id).ToHashSet());
var scenes = Scenes(); string SceneOf(string l) => Path.GetFileNameWithoutExtension(scenes[int.Parse(l["level".Length..])]);
var archive = new Dictionary<string, string>(); var templates = new Dictionary<string, BundleFileInstance>();
foreach (var f in used.Keys)
    if (levels.Contains(f)) { var tb = templates[f] = am.LoadBundleFile(Path.Combine(kit, "template-" + SceneOf(f).ToLower())); archive[f] = tb.file.BlockAndDirInfo.DirectoryInfos.First(d => !d.Name.EndsWith(".sharedAssets")).Name; }
    else archive[f] = "CAB-" + Convert.ToHexString(Hash.Md5(Encoding.UTF8.GetBytes("ena port " + f))).ToLower();
string NewName(string f) => levels.Contains(f) ? archive[f] : f.Replace('.', '-');
string Url(string f) => $"archive:/{archive[f]}/{NewName(f)}";

string BundleOf(string f) => Path.Combine(outDir, levels.Contains(f) ? SceneOf(f).ToLower() : "data-" + NewName(f));
var ready = resume ? used.Keys.Where(f => File.Exists(BundleOf(f))).ToHashSet() : new HashSet<string>(); long steps = 0, step = 0; object said = new();      // pictures count by their size, files 20 each
void Step(long n) { lock (said) { step += n; Console.Out.Write($"progress {step} {steps}\n"); Console.Out.Flush(); } }
if (resume) { foreach (var f in Directory.GetFiles(outDir, "*-part")) File.Delete(f); if (ready.Count > 0) Console.WriteLine($"carrying on: {ready.Count} of {used.Count} files are done"); }
byte[] Bytes(Src s, AssetFileInfo a) { var r = s.I.file.Reader; r.Position = a.GetAbsoluteByteOffset(s.I.file); return r.ReadBytes((int)a.ByteSize); }
// The class data describes some types incompletely; rewriting such an object would damage it. So it must come out the same before anything is changed.
void Whole(Src s, AssetFileInfo a, AssetTypeValueField b) { if (!b.WriteToByteArray().AsSpan().SequenceEqual(Bytes(s, a))) throw new Exception($"{s.Name}:{a.PathId} type {a.TypeId}: the class data doesn't describe it exactly"); }
byte[] Raw(AssetTypeValueField b)      // a picture's bytes, from the object or from the file beside it
{
    var d = b["m_StreamData"]; if (d["path"].AsString == "" || d["size"].AsLong == 0) return b["image data"].AsByteArray;
    return Source.Part(Source.Find(Path.GetFileName(d["path"].AsString)), d["offset"].AsLong, d["size"].AsLong);
}
void Memory(string when) { using var me = System.Diagnostics.Process.GetCurrentProcess(); Console.WriteLine($"memory {when}: {GC.GetTotalMemory(true) >> 20} MB kept, process {me.WorkingSet64 >> 20}, most so far {me.PeakWorkingSet64 >> 20}, objects open {open.Values.Sum(x => x.ById.Count)}"); }
Memory("after looking around"); refs.Clear(); refs.TrimExcess();      // who refers to whom isn't needed any more
// 4. pictures for phones
string? cache = Opt("--astc") is { } cd ? Directory.CreateDirectory(cd).FullName : null; var made = new Dictionary<(string, long), Astc.Result>(); var readable = new HashSet<(string, long)>();
if (cache != null)
{
    foreach (var (k, _) in all.Where(x => x.Value == 198)) { var s = Open(k.f); var t = Read(s, s.ById[k.id])["ShapeModule"]["m_Texture"]; if (!t.IsDummy && t["m_PathID"].AsLong != 0) readable.Add((Ext(s, t["m_FileID"].AsInt), t["m_PathID"].AsLong)); }      // particles read their shape from these
    var jobs = new List<((string, long) k, string n, int f, int w, int h, int m, int faces, bool srgb, bool normal)>(); var skipped = new SortedDictionary<string, int>();
    foreach (var k in all.Where(x => x.Value is 28 or 89 && used.ContainsKey(x.Key.f) && !ready.Contains(x.Key.f)).Select(x => (x.Key.f, x.Key.id)))
    {
        var s = Open(k.f); var b = Read(s, s.ById[k.id]); int f = b["m_TextureFormat"].AsInt; if (f is not (3 or 4 or 10 or 12 or 25 or 28 or 29) || f is 28 or 29 && b["m_ImageCount"].AsInt != 1 || readable.Contains(k)) { skipped["format " + f + (readable.Contains(k) ? ", read by particles" : "")] = skipped.GetValueOrDefault("format " + f + (readable.Contains(k) ? ", read by particles" : "")) + 1; continue; }
        if ((b["m_StreamData"]["path"].AsString == "" || b["m_StreamData"]["size"].AsLong == 0) && b["image data"].AsByteArray.Length == 0) { Console.WriteLine($"  empty picture left alone: {b["m_Name"].AsString} {b["m_Width"].AsInt}x{b["m_Height"].AsInt}, mips {b["m_MipCount"].AsInt}, faces {b["m_ImageCount"].AsInt}"); continue; }
        { var sd = b["m_StreamData"]; if (sd["path"].AsString != "" && sd["size"].AsLong > 0) { var sf = Source.Find(Path.GetFileName(sd["path"].AsString)); if (sd["offset"].AsLong + sd["size"].AsLong > Source.Size(sf)) throw Source.Missing(sf + " is"); } }
        jobs.Add((k, b["m_Name"].AsString, f, b["m_Width"].AsInt, b["m_Height"].AsInt, b["m_MipCount"].AsInt, b["m_ImageCount"].AsInt, b["m_ColorSpace"].AsInt == 1, b["m_LightmapFormat"].AsInt == 3));
    }
    var clock = System.Diagnostics.Stopwatch.StartNew(); int done = 0; long Weight(int w, int h) => 1 + (long)w * h / 40000; steps = jobs.Sum(j => Weight(j.w, j.h)) + 20 * (used.Count - ready.Count);
    // big pictures take turns: what those in work need together stays within --memory <MB> (one alone may need more)
    long budget = (Opt("--memory") is { } mm ? long.Parse(mm) : 6000) << 20, busy = 0; object gate = new(); Memory("before the pictures");
    var todo = new System.Collections.Concurrent.ConcurrentQueue<((string, long) k, string n, int f, int w, int h, int m, int faces, bool srgb, bool normal)>(jobs.OrderByDescending(j => (long)j.w * j.h)); Exception? failed = null;
    var workers = Enumerable.Range(0, cores).Select(_ => new Thread(() => { try { while (failed == null && todo.TryDequeue(out var j)) Picture(j); } catch (Exception e) { failed = e; } finally { Astc.Done(); } })).ToList(); foreach (var t in workers) t.Start(); foreach (var t in workers) t.Join(); if (failed != null) throw new Exception(failed.Message, failed);
    void Picture(((string, long) k, string n, int f, int w, int h, int m, int faces, bool srgb, bool normal) j)
    {
        long need = Astc.Need(j.f, j.w, j.h); lock (gate) { while (busy > 0 && busy + need > budget) Monitor.Wait(gate); busy += need; }
        try {
        byte[] raw; lock (am) { var s = Open(j.k.Item1); raw = Raw(Read(s, s.ById[j.k.Item2])); }      // read here, one at a time: all of them at once would fill the memory
        var x = Astc.Best(j.n, raw, j.f, j.w, j.h, j.m, j.faces, j.srgb, j.normal, cache); Step(Weight(j.w, j.h)); lock (made) { made[j.k] = x!; if (++done % 100 == 0) Console.WriteLine($"  {done} of {jobs.Count} pictures, {clock.Elapsed.TotalSeconds:0} s"); }
        } finally { lock (gate) { busy -= need; Monitor.PulseAll(gate); } }
    }
    long Pc(int f, int w, int h, int m, int faces) { long o = 0; for (; m > 0; m--, w = Math.Max(1, w / 2), h = Math.Max(1, h / 2)) o += Astc.LevelBytes(f switch { 28 => 10, 29 => 12, 3 => 4, _ => f }, w, h); return o * faces; }
    Console.WriteLine($"pictures: {jobs.Count} in {clock.Elapsed.TotalSeconds:0} s, in memory {jobs.Sum(j => Pc(j.f, j.w, j.h, j.m, j.faces)) >> 20} -> {made.Values.Sum(x => x.Length) >> 20} MB; " + string.Join(", ", made.Values.GroupBy(x => x.Format).OrderBy(g => g.Key).Select(g => $"{g.Count()} x {g.Key}")) + "; left as they are: " + string.Join(", ", skipped.Select(x => $"{x.Value} x {x.Key}")));
    foreach (var j in jobs.OrderBy(j => made[j.k].Db).Take(25)) Console.WriteLine($"  quality {made[j.k].Db:0.0} dB, {j.f} -> {made[j.k].Format}: {j.n} {j.w}x{j.h}{(j.normal ? " normal" : "")}");
    if (args.Contains("--pc")) Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = cores }, j =>      // Unity's Windows player can't show ASTC: give it the same pixels unpacked, to compare
    {
        var x = made[j.k]; if (x.Format == 4) return; int bl = x.Format switch { 48 => 4, 49 => 5, 50 => 6, _ => 8 }; var o = new MemoryStream(); int at = 0;
        for (int f = 0; f < j.faces; f++) for (int m = 0, w = j.w, h = j.h; m < j.m; m++, w = Math.Max(1, w / 2), h = Math.Max(1, h / 2)) { int n = (w + bl - 1) / bl * ((h + bl - 1) / bl) * 16; o.Write(Astc.Decode(x.Data.AsSpan(at, n).ToArray(), w, h, j.srgb, bl)); at += n; }
        if (at != x.Data.Length) throw new Exception(j.n + ": sizes of the levels"); lock (made) made[j.k] = new Astc.Result(4, o.ToArray(), x.Db);
    });
}
var standIns = new SortedDictionary<string, int>(); var formats = new SortedDictionary<int, int>();
string? videos = Opt("--videos"); if (videos != null && !Directory.Exists(videos)) throw new Exception("no such folder: " + videos);
Memory("after the pictures"); System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce; GC.Collect();
// --gone: "gone <name>" once every bundle that reads this original is stored; the app then deletes it, if the player chose that. The files with the objects are needed to carry on after a stop: the app deletes them last, after "finished".
bool gone = args.Contains("--gone"); var needs = Streams(ready.Contains, out _, out var weight); void Stored(string f) { foreach (var (src, by) in needs) if (by.Remove(f) && by.Count == 0 && gone && Source.There(src) is { } full) { Console.Out.Write("gone " + full + "\n"); Console.Out.Flush(); } }
foreach (var f in ready) Stored(f);
if (steps == 0) steps = 20 * (used.Count - ready.Count); var uses = made.Values.Where(x => x.File != null).GroupBy(x => x.File!).ToDictionary(g => g.Key, g => g.Count()); var usedVideos = new HashSet<string>();
foreach (var (name, ids) in used.OrderBy(x => weight.GetValueOrDefault(x.Key)).ToList())      // small ones first: what is deleted after them makes room for the big ones
{
    if (ready.Contains(name)) continue;
    var s = Open(name); var file = s.I.file; var md = file.Metadata; int nExt = md.Externals.Count; var more = new List<string>();      // files a material needs that its own file does not refer to yet
    string bundle = BundleOf(name), resName = NewName(name) + ".resS", mainFile = bundle + ".main-part", head = bundle + ".head-part";
    foreach (var a in file.AssetInfos.ToList()) if (!ids.Contains(a.PathId)) a.SetRemoved();
    if (view) DropScripts(s);
    long resLen = 0; var streamed = new List<(long at, long size, Action<Stream> write)>(); long Put(long size, Action<Stream> write) { long at = (resLen + 15) & ~15L; streamed.Add((at, size, write)); resLen = at + size; return at; }      // the .resS: put together when the bundle is written, so there is no second copy
    var moved = new Dictionary<(string, long, long), long>(); var sources = new Dictionary<string, Stream>(); var stored = new List<string>();
    void Move(AssetTypeValueField path, AssetTypeValueField off, AssetTypeValueField size)      // copies only the streamed data that is used
    {
        if (path.IsDummy || path.AsString == "" || size.AsLong == 0) return; var key = (Path.GetFileName(path.AsString), off.AsLong, size.AsLong);
        if (!moved.TryGetValue(key, out long at))
        {
            if (!sources.TryGetValue(key.Item1, out var src)) sources[key.Item1] = src = Source.Open(Source.Find(key.Item1)); if (key.Item2 + key.Item3 > src.Length) throw Source.Missing(key.Item1 + " is");
            moved[key] = at = Put(key.Item3, o => { src.Position = key.Item2; var buf = new byte[Math.Min(key.Item3, 1 << 20)]; for (long left = key.Item3; left > 0;) { int n = (int)Math.Min(left, buf.Length); src.ReadExactly(buf, 0, n); o.Write(buf, 0, n); left -= n; } });
        }
        path.AsString = $"archive:/{archive[name]}/{resName}"; if (off.Value.ValueType == AssetValueType.UInt64) off.AsULong = (ulong)at; else off.AsLong = at;
    }
    foreach (var a in file.AssetInfos.Where(a => a.ReplacerType != ContentReplacerType.Remove).ToList())
        if (a.TypeId is 28 or 43 or 83 or 89 or 187 or 188 or 117 or 329)
        {
            var b = Read(s, a); Whole(s, a, b); if (a.TypeId == 28) formats[b["m_TextureFormat"].AsInt] = formats.GetValueOrDefault(b["m_TextureFormat"].AsInt) + 1;
            if (made.TryGetValue((s.Name, a.PathId), out var pic))
            {
                long at = Put(pic.Length, pic.CopyTo); if (pic.File != null) stored.Add(pic.File); var sd = b["m_StreamData"]; sd["path"].AsString = $"archive:/{archive[name]}/{resName}"; sd["offset"].AsULong = (ulong)at; sd["size"].AsUInt = (uint)pic.Length;
                b["m_TextureFormat"].AsInt = pic.Format; b["m_CompleteImageSize"].AsUInt = (uint)(pic.Length / b["m_ImageCount"].AsInt); b["m_IsReadable"].AsBool = false; b["image data"].AsByteArray = Array.Empty<byte>(); a.SetNewData(b); continue;
            }
            if (a.TypeId == 329 && Converted(b["m_Name"].AsString) is string mp4)
            {
                // as Unity 2021.3 stores an .mp4 itself: format 1 instead of 4 (WebM), and the name it had. "split": twice as wide, colour left and alpha right; the clip keeps its own size
                usedVideos.Add(mp4); long vLen = new FileInfo(mp4).Length; foreach (var q in new[] { "m_AudioChannelCount", "m_AudioSampleRate", "m_AudioLanguage" }) b[q]["Array"].Children.Clear();      // three videos carry Opus sound: Unity refuses it on the PC too, and the game plays its videos silent
                long at = Put(vLen, o => { using var i = File.OpenRead(mp4); i.CopyTo(o, 1 << 20); }); var x = b["m_ExternalResources"]; Console.WriteLine($"  video {b["m_Name"].AsString}: {x["m_Size"].AsLong} -> {vLen} bytes, H.264{(mp4.EndsWith(".split.mp4") ? " with alpha" : "")}");
                x["m_Source"].AsString = $"archive:/{archive[name]}/{resName}"; x["m_Offset"].AsULong = (ulong)at; x["m_Size"].AsULong = (ulong)vLen; b["m_Format"].AsInt = 1; bool split = mp4.EndsWith(".split.mp4"); b["m_HasSplitAlpha"].AsBool = split; Mp4.Fit(mp4, b); b["m_OriginalPath"].AsString = Path.ChangeExtension(b["m_OriginalPath"].AsString, ".mp4"); a.SetNewData(b); continue;
            }
            var d = b["m_StreamData"]; if (!d.IsDummy) Move(d["path"], d["offset"], d["size"]); d = b["m_Resource"].IsDummy ? b["m_ExternalResources"] : b["m_Resource"]; if (!d.IsDummy) Move(d["m_Source"], d["m_Offset"], d["m_Size"]); a.SetNewData(b);
        }
        else if (a.TypeId == 21 && !windows)
        {
            var b = Read(s, a); Whole(s, a, b); var p = b["m_Shader"]; var was = ShaderName(s, p); if (was == "" || Ext(s, p["m_FileID"].AsInt) == "unity default resources" && !shaderId.ContainsKey(was)) continue;      // that file is part of every Unity player
            var to = replace.GetValueOrDefault(was) ?? throw new Exception($"material {b["m_Name"].AsString}: no entry for shader {was}"); if (!shaderId.ContainsKey(to)) throw new Exception($"shader {to} is not in the kit");
            if (to != was) standIns[$"{was} -> {to}"] = standIns.GetValueOrDefault($"{was} -> {to}") + 1;
            // the pit in the Hub: the game gives its mask and its opening the same place in the order, so chance decides and the pit can stay black. The mask has to be first.
            if (was == "Stencil/Stencil_View") b["m_CustomRenderQueue"].AsInt = 2000;
            // pictures the shader itself carries (Shader Graph's fixed ones): ours are plain properties, so each material gets them
            var sh = Open(Ext(s, p["m_FileID"].AsInt)); var own = Read(sh, sh.ById[p["m_PathID"].AsLong])["m_NonModifiableTextures"]["Array"]; var env = b["m_SavedProperties"]["m_TexEnvs"]["Array"];
            foreach (var o in own.Children.Where(o => o["second"]["m_PathID"].AsLong != 0))
            {
                var from = Ext(sh, o["second"]["m_FileID"].AsInt); int i = from == s.Name ? 0 : Array.IndexOf(s.Needs, from) + 1;
                if (from != s.Name && i == 0) { if (!more.Contains(from)) more.Add(from); i = nExt + 2 + more.IndexOf(from); }
                var e = env.Children.FirstOrDefault(e => e["first"].AsString == o["first"].AsString); if (e == null) { e = ValueBuilder.DefaultValueFieldFromArrayTemplate(env); e["first"].AsString = o["first"].AsString; e["second"]["m_Scale"]["x"].AsFloat = e["second"]["m_Scale"]["y"].AsFloat = 1; env.Children.Add(e); }
                e["second"]["m_Texture"]["m_FileID"].AsInt = i; e["second"]["m_Texture"]["m_PathID"].AsLong = o["second"]["m_PathID"].AsLong; Console.WriteLine($"  {b["m_Name"].AsString}: {o["first"].AsString} from the shader, {from}:{o["second"]["m_PathID"].AsLong}");
            }
            p["m_FileID"].AsInt = nExt + 1; p["m_PathID"].AsLong = shaderId[to]; a.SetNewData(b);
        }
        else if (a.TypeId == 115) { var b = Read(s, a); var n = b["m_AssemblyName"]; if (n.AsString.EndsWith(".dll")) { Whole(s, a, b); n.AsString = n.AsString[..^4]; a.SetNewData(b); } }
    foreach (var e in md.Externals) { var n = Path.GetFileName(e.PathName).ToLower(); e.PathName = e.OriginalPathName = Engine(n) ? "Library/" + n : used.ContainsKey(n) ? Url(n) : "archive:/absent/" + n.Replace('.', '-'); }
    if (!windows) { md.Externals.Add(External(shaderUrl)); foreach (var f in more) md.Externals.Add(External(used.ContainsKey(f) ? Url(f) : throw new Exception(f + " is not packed"))); }
    md.TargetPlatform = windows || args.Contains("--pc") ? 19u : 13u; md.UnityVersion = App;      // without type trees Unity only accepts its own version; it still compares each type's hash
    using (var w = new AssetsFileWriter(File.Create(mainFile))) file.Write(w);

    // the file with Unity's list of what to load: .sharedAssets for a level, an AssetBundle object for shared data
    string headName;
    if (templates.TryGetValue(name, out var tb))
    {
        headName = archive[name] + ".sharedAssets"; var sa = am.LoadAssetsFileFromBundle(tb, tb.file.BlockAndDirInfo.DirectoryInfos.FindIndex(d => d.Name.EndsWith(".sharedAssets")), false); var sx = sa.file.Metadata.Externals; sx.Clear();
        var pre = sa.file.GetAssetsOfType(AssetClassID.PreloadData)[0]; var pb = am.GetBaseField(sa, pre); var arr = pb["m_Assets"]["Array"]; arr.Children.Clear(); var fids = new Dictionary<string, int>();
        void Add(string url, long id) { if (!fids.TryGetValue(url, out int i)) { sx.Add(External(url)); fids[url] = i = sx.Count; } var c = ValueBuilder.DefaultValueFieldFromArrayTemplate(arr); c["m_FileID"].AsInt = i; c["m_PathID"].AsLong = id; arr.Children.Add(c); }
        foreach (var (k, t) in reach[name].Where(x => x.Key.f != name && Kept(x.Value)).OrderBy(x => x.Value == 115 ? 0 : 1)) Add(Url(k.f), k.id);
        foreach (var id in shaderId.Values) Add(shaderUrl, id);
        pre.SetNewData(pb); sa.file.Metadata.TargetPlatform = md.TargetPlatform; using var w = new AssetsFileWriter(File.Create(head)); sa.file.Write(w);
    }
    else
    {
        headName = archive[name]; var one = new AssetsManager(); one.LoadClassPackage(args[2]); var dt = one.LoadBundleFile(Path.Combine(kit, "template-data")); var sa = one.LoadAssetsFileFromBundle(dt, 0, false);
        var ab = sa.file.GetAssetsOfType(AssetClassID.AssetBundle)[0]; var b = one.GetBaseField(sa, ab); b["m_Name"].AsString = b["m_AssetBundleName"].AsString = Path.GetFileName(bundle);
        b["m_Dependencies"]["Array"].Children.Clear(); b["m_Container"]["Array"].Children.Clear(); b["m_PreloadTable"]["Array"].Children.Clear(); var sx = sa.file.Metadata.Externals; sx.Clear();
        // names to load by: Resources entries, and with the PC shaders also those (Shader.Find). Each entry brings all script types first: Unity needs them before the objects.
        var fids = new Dictionary<string, int>(); void Point(AssetTypeValueField p, string f, long id) { var u = Url(f); if (!fids.TryGetValue(u, out int i)) { sx.Add(External(u)); fids[u] = i = sx.Count; } p["m_FileID"].AsInt = i; p["m_PathID"].AsLong = id; }
        var con = b["m_Container"]["Array"]; var pt = b["m_PreloadTable"]["Array"];
        void Entry(string path, string f, long id) { var c = ValueBuilder.DefaultValueFieldFromArrayTemplate(con); c["first"].AsString = path; Point(c["second"]["asset"], f, id); con.Children.Add(c); }
        foreach (var x in resources.Where(x => x.f == name && ids.Contains(x.id))) Entry(x.path, x.f, x.id);
        if (windows) foreach (var id in ids.Where(i => s.ById[i].TypeId == 48)) Entry("shader/" + Read(s, s.ById[id])["m_ParsedForm"]["m_Name"].AsString.ToLower() + "#" + id, name, id);
        if (con.Children.Count > 0 && !view)
        {
            foreach (var k in all.Where(x => x.Value == 115 && used.ContainsKey(x.Key.f)).Select(x => x.Key)) { var c = ValueBuilder.DefaultValueFieldFromArrayTemplate(pt); Point(c, k.f, k.id); pt.Children.Add(c); }
            foreach (var c in con.Children) { c["second"]["preloadIndex"].AsInt = 0; c["second"]["preloadSize"].AsInt = pt.Children.Count; }
        }
        ab.SetNewData(b); sa.file.Metadata.TargetPlatform = md.TargetPlatform; using (var w = new AssetsFileWriter(File.Create(head))) sa.file.Write(w); one.UnloadAll();
    }
    (string, long, Action<Stream>, bool) Part(string n, string f) => (n, new FileInfo(f).Length, o => { using var i = File.OpenRead(f); i.CopyTo(o, 1 << 20); }, true);
    var parts = new List<(string, long, Action<Stream>, bool)> { Part(headName, head), Part(NewName(name), mainFile) }; if (resLen > 0) parts.Add((resName, resLen, o => { long start = o.Position; foreach (var (at, _, write) in streamed) { while (o.Position < start + at) o.WriteByte(0); write(o); } }, false));
    UnityFs.Write(bundle + ".out-part", App, parts, gone); foreach (var f in sources.Values) f.Dispose(); File.Delete(head); File.Delete(mainFile); File.Move(bundle + ".out-part", bundle, true);      // the real name only once it is whole
    foreach (var a in file.AssetInfos) if (a.ReplacerType == ContentReplacerType.AddOrModify) a.Replacer = null;      // written: no need to keep it in memory
    if (tidy) foreach (var f in stored) if (--uses[f] == 0) File.Delete(f); if (tidy) { foreach (var f in usedVideos) File.Delete(f); usedVideos.Clear(); } Stored(name); Step(20);
    Console.WriteLine($"{Path.GetFileName(bundle)}: {ids.Count} objects, {new FileInfo(bundle).Length / 1024} KB");
}
File.WriteAllLines(Path.Combine(outDir, "data.txt"), used.Keys.Where(f => !levels.Contains(f)).Select(f => "data-" + NewName(f)));
File.WriteAllLines(Path.Combine(outDir, "levels.txt"), scenes);      // all of the game's levels in its own order: saves and doors refer to them
File.WriteAllLines(Path.Combine(outDir, "scenes.txt"), used.Keys.Where(f => levels.Contains(f)).Select(f => SceneOf(f).ToLower()));
if (resources.Count > 0) Console.WriteLine($"{resources.Count} things the game loads by name");
Console.WriteLine("texture formats: " + string.Join(", ", formats.Select(f => $"{f.Key} x {f.Value}"))); foreach (var (k, n) in standIns) Console.WriteLine($"  stand-in shader: {k} ({n} materials)");
{ var me = System.Diagnostics.Process.GetCurrentProcess(); Console.WriteLine($"most memory {me.PeakWorkingSet64 >> 20} MB; {Source.Asked} reads through the app, {Source.Bytes >> 20} MB"); }
Console.WriteLine("finished");

// Removes script components, their entries in each GameObject and their types: Unity compares a file's script types with the loaded ones.
void DropScripts(Src s)
{
    var file = s.I.file; var md = file.Metadata;
    foreach (var a in file.AssetInfos.Where(a => a.ReplacerType != ContentReplacerType.Remove && a.TypeId == 1))
    {
        var b = Read(s, a); Whole(s, a, b);
        if (b["m_Component"]["Array"].Children.RemoveAll(x => { var r = x["component"]; return r["m_FileID"].AsInt == 0 && (!s.ById.TryGetValue(r["m_PathID"].AsLong, out var t) || t.TypeId == 114); }) > 0) a.SetNewData(b);
    }
    var keep = md.TypeTreeTypes.Select((t, i) => (t, i)).Where(x => x.t.TypeId != 114).ToList(); var index = keep.Select((x, n) => (x.i, n)).ToDictionary(x => x.i, x => x.n);
    foreach (var a in file.AssetInfos.ToList()) if (index.TryGetValue(a.TypeIdOrIndex, out int n)) a.TypeIdOrIndex = n;
    md.TypeTreeTypes.Clear(); foreach (var x in keep) md.TypeTreeTypes.Add(x.t); md.ScriptTypes.Clear();
}
// StreamingAssets/aa: these bundles describe their own types, so only the platform number changes; the list then names them with "/" and without checksums.
void Addressables(string outDir)
{
    const string root = "StreamingAssets/aa"; Directory.CreateDirectory(outDir); int n = 0, banks = 0; long bankBytes = 0; bool gone = args.Contains("--gone");
    // with --gone the originals disappear one by one: this list says which bundles an earlier run has stored. Whatever the game's catalog names must be here or there.
    string doneFile = outDir.TrimEnd('/', '\\') + "-done.txt"; var done = Source.Asks && File.Exists(doneFile) ? File.ReadAllLines(doneFile).ToHashSet() : new HashSet<string>();
    var cat = System.Text.Json.Nodes.JsonNode.Parse(Encoding.UTF8.GetString(Source.All(root + "/catalog.json")))!; var ids = cat["m_InternalIds"]!.AsArray();
    foreach (var id in ids) { var t = id!.GetValue<string>().Replace('\\', '/'); if (!t.StartsWith('{') || !t.EndsWith(".bundle") || t.Contains("supportercontent")) continue; t = t[(t.IndexOf('/') + 1)..]; if (!done.Contains(t) && !Source.Exists(root + "/" + t)) throw Source.Missing(root + "/" + t + " is"); }
    void Done(string rel) { n++; if (!Source.Asks) return; done.Add(rel); File.AppendAllText(doneFile, rel + "\n"); if (gone) { Console.Out.Write($"gone {root}/{rel}\n"); Console.Out.Flush(); } }
    foreach (var f in Source.List(root).Where(n => n.EndsWith(".bundle")))
    {
        var rel = f[(root.Length + 1)..]; if (rel.Contains("supportercontent")) { Console.WriteLine($"left out (Supporter Edition): {rel}"); continue; }
        var group = System.Text.RegularExpressions.Regex.Match(rel, "(?:^|/)(c[0-9]+|master)banks_assets");      // sound banks become files of their own: FMOD then reads only what it needs (EnaPort.Banks)
        if (group.Success)
        {
            var am = new AssetsManager(); am.LoadClassPackage(args[2]); var bf = am.LoadBundleFile(new MemoryStream(Source.All(f)), f, true); var af = am.LoadAssetsFileFromBundle(bf, 0, false); am.LoadClassDatabaseFromPackage(af.file.Metadata.UnityVersion); int found = 0;
            foreach (var t in af.file.AssetInfos.Where(a => a.TypeId == 49))
            {
                var v = am.GetBaseField(af, t); var bytes = v["m_Script"].AsByteArray; var to2 = Path.Combine(outDir, "banks", "fmod_" + group.Groups[1].Value, v["m_Name"].AsString + ".bank"); if (Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF" || BitConverter.ToInt32(bytes, 4) + 8 != bytes.Length) throw new Exception("not a whole sound bank: " + rel);
                Directory.CreateDirectory(Path.GetDirectoryName(to2)!); using (var o = File.Create(to2 + ".part")) { o.Write(bytes); o.Flush(gone); } File.Move(to2 + ".part", to2, true); found++; banks++; bankBytes += bytes.Length;
            }
            am.UnloadAll(); if (found != 1) throw new Exception($"{found} sound banks in {rel}"); Done(rel); continue;
        }
        var one = new AssetsManager(); var b = one.LoadBundleFile(new MemoryStream(Source.All(f)), f, true); var dirs = b.file.BlockAndDirInfo.DirectoryInfos; var to = Path.Combine(outDir, rel); Directory.CreateDirectory(Path.GetDirectoryName(to)!); var parts = new List<(string, string, bool)>();
        for (int i = 0; i < dirs.Count; i++)
        {
            var tmp = to + "." + i; bool asset = (dirs[i].Flags & 4) != 0; if (!asset) throw new Exception("unexpected part " + dirs[i].Name);
            var af = one.LoadAssetsFileFromBundle(b, i, false); af.file.Metadata.TargetPlatform = args.Contains("--pc") ? 19u : 13u; using (var w = new AssetsFileWriter(File.Create(tmp))) af.file.Write(w); parts.Add((dirs[i].Name, tmp, true));
        }
        UnityFs.Write(to + ".part", b.file.Header.EngineVersion, parts, gone); one.UnloadAll(); foreach (var p in parts) File.Delete(p.Item2); File.Move(to + ".part", to, true); Done(rel);
    }
    for (int i = 0; i < ids.Count; i++) { var t = ids[i]!.GetValue<string>(); if (t.StartsWith('{')) ids[i] = t.Replace('\\', '/'); }
    var extra = Convert.FromBase64String(cat["m_ExtraDataString"]!.GetValue<string>()); var text = Encoding.Latin1.GetString(extra);      // UTF-16 JSON between binary parts: the length must not change
    int crcs = 0; text = System.Text.RegularExpressions.Regex.Replace(text, "(?<=m\0_\0C\0r\0c\0\"\0:\0)(?:[0-9]\0)+", m => { crcs++; return "0\0" + string.Concat(Enumerable.Repeat(" \0", m.Length / 2 - 1)); });
    cat["m_ExtraDataString"] = Convert.ToBase64String(Encoding.Latin1.GetBytes(text)); File.WriteAllText(Path.Combine(outDir, "catalog.json"), cat.ToJsonString()); File.WriteAllBytes(Path.Combine(outDir, "settings.json"), Source.All(root + "/settings.json"));
    Console.WriteLine($"{n} bundles, {crcs} checksums cleared, {banks} sound banks as files ({bankBytes >> 20} MB)"); if (banks == 0 && done.Count == 0) throw new Exception("no sound banks found"); if (crcs < n) throw new Exception("checksums not all found"); Console.WriteLine("finished");
}
// BuildSettings starts with the scene list: a count, then aligned strings.
List<string> Scenes()
{
    var a = gg.I.file.AssetInfos.First(a => a.TypeId == 141); var r = gg.I.file.Reader; r.Position = a.GetAbsoluteByteOffset(gg.I.file); var l = new List<string>(); int c = r.ReadInt32();
    for (int k = 0; k < c; k++) { int n = r.ReadInt32(); l.Add(Encoding.UTF8.GetString(r.ReadBytes(n))); r.Position += (4 - n % 4) % 4; } return l;
}
// The game's project settings, one value per line, for the app's own (unity/Assets/Editor/GameSettings.cs)
void ProjectSettings(string file)
{
    using var w = new StreamWriter(file);
    foreach (var (id, asset) in new[] { (78, "TagManager"), (13, "InputManager"), (55, "DynamicsManager"), (5, "TimeManager"), (47, "QualitySettings"), (19, "Physics2DSettings") }) Walk(Read(gg, gg.I.file.AssetInfos.First(a => a.TypeId == id)), asset, "");
    void Walk(AssetTypeValueField f, string asset, string path)
    {
        foreach (var c in f.Children)
        {
            if (c.TypeName.StartsWith("PPtr<")) continue; string p = path == "" ? c.FieldName : path + "." + c.FieldName;
            if (c.Children.Count == 1 && c.Children[0].FieldName == "Array") Items(c.Children[0], asset, p); else if (c.FieldName == "Array") Items(c, asset, path); else if (c.Value != null) Line(asset, p, c); else Walk(c, asset, p);
        }
    }
    void Items(AssetTypeValueField arr, string asset, string p) { w.WriteLine($"{asset}\t{p}.Array.size\t{arr.Children.Count}"); for (int i = 0; i < arr.Children.Count; i++) { var e = arr.Children[i]; string q = $"{p}.Array.data[{i}]"; if (e.TypeName.StartsWith("PPtr<")) continue; if (e.Value != null) Line(asset, q, e); else Walk(e, asset, q); } }
    void Line(string asset, string p, AssetTypeValueField v) => w.WriteLine($"{asset}\t{p}\t{(v.Value.ValueType is AssetValueType.Float or AssetValueType.Double ? v.AsDouble.ToString("R", System.Globalization.CultureInfo.InvariantCulture) : v.AsString)}");
}
string Tags(AssetTypeValueField t) => string.Join(" ", t["tags"]["Array"].Children.Select(c => c["first"].AsString + "=" + c["second"].AsString));
static AssetsFileExternal External(string url) => new() { VirtualAssetPathName = "", Guid = default, Type = AssetsFileExternalType.Normal, PathName = url, OriginalPathName = url };
class Src(string name, AssetsFileInstance i, Dictionary<long, AssetFileInfo> byId, string[] needs) { public string[] Needs = needs;      // the files it refers to, as the game names them (packing changes the list itself)
    public string Name = name; public AssetsFileInstance I = i; public Dictionary<long, AssetFileInfo> ById = byId; }
