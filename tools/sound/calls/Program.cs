// calls <folder with DLLs> <list of the game's DLLs> [output.txt] [--bridge SoundNative.cs]
// Which of FMOD's native functions the game's own code can reach, and what each one needs so that its arguments arrive correctly. Reads only.
using Mono.Cecil;
string bridge = null; { int b = Array.IndexOf(args, "--bridge"); if (b >= 0) { bridge = args[b + 1]; args = args.Take(b).ToArray(); } }
string dir = args[0]; var res = new DefaultAssemblyResolver(); foreach (var d in res.GetSearchDirectories()) res.RemoveSearchDirectory(d); res.AddSearchDirectory(dir);
var mods = File.ReadAllLines(args[1]).Select(x => x.Trim()).Where(x => x.Length > 0).Select(n => ModuleDefinition.ReadModule(Path.Combine(dir, n + ".dll"), new ReaderParameters { AssemblyResolver = res })).ToList();
IEnumerable<TypeDefinition> All(IEnumerable<TypeDefinition> ts) => ts.SelectMany(t => new[] { t }.Concat(All(t.NestedTypes)));
string Key(MethodReference m) => m.DeclaringType.GetElementType().FullName + "::" + m.Name + "(" + string.Join(",", m.Parameters.Select(p => p.ParameterType.FullName)) + ")" + m.GetElementMethod().GenericParameters.Count;
var defs = new Dictionary<string, MethodDefinition>(); foreach (var m in mods.SelectMany(m => All(m.Types)).SelectMany(t => t.Methods)) defs.TryAdd(Key(m), m);
bool Api(TypeDefinition t) { while (t.DeclaringType != null) t = t.DeclaringType; return t.Namespace is "FMOD" or "FMOD.Studio"; }      // FMOD's C# wrapper; everything else is a starting point
var from = new Dictionary<MethodDefinition, HashSet<string>>(); var todo = new Queue<(MethodDefinition, string)>();
foreach (var mod in mods) foreach (var t in All(mod.Types).Where(t => !Api(t))) foreach (var m in t.Methods) todo.Enqueue((m, mod.Assembly.Name.Name));
while (todo.Count > 0)
{
    var (m, who) = todo.Dequeue(); if (!from.TryGetValue(m, out var set)) from[m] = set = new(); if (!set.Add(who) || !m.HasBody) continue;
    foreach (var i in m.Body.Instructions) if (i.Operand is MethodReference r && defs.TryGetValue(Key(r), out var d) && Api(d.DeclaringType)) todo.Enqueue((d, who));
}
var native = mods.SelectMany(m => All(m.Types)).SelectMany(t => t.Methods).Where(m => m.HasPInvokeInfo && m.PInvokeInfo.Module.Name.StartsWith("fmod")).ToList();
// a type "as it is in memory" needs nothing; the rest is what plain passing gets wrong
string Bad(TypeReference t, int depth = 0)
{
    if (t is ByReferenceType b) { var e = b.ElementType; if (e.FullName == "System.Boolean") return "ref bool (4 bytes written into 1)"; var x = Bad(e, depth + 1); return x == null ? null : "ref " + x; }
    if (t is ArrayType) return "array"; if (t is PointerType) return null; if (t.FullName == "System.String") return "string"; if (t.FullName == "System.Text.StringBuilder") return "StringBuilder"; if (t.FullName is "System.IntPtr" or "System.UIntPtr") return null;
    if (t.FullName == "System.Boolean") return depth > 0 ? "bool field" : "bool"; if (t.FullName == "System.Char") return "char"; if (t.IsPrimitive || t.FullName == "System.Void") return null;
    var d = t.Resolve(); if (d == null) return "unknown " + t.FullName; if (d.IsEnum) return null; if (d.BaseType?.FullName == "System.MulticastDelegate") return "delegate"; if (!d.IsValueType) return "object";
    foreach (var f in d.Fields.Where(f => !f.IsStatic)) { var x = Bad(f.FieldType, depth + 1); if (x != null) return $"struct {d.Name}.{f.Name}: {x}"; } return null;
}
string Kind(TypeReference t) { if (t is ByReferenceType) return "ref"; var d = t.IsPrimitive || t is ArrayType or PointerType ? null : t.Resolve(); if (d is { IsEnum: true }) return d.Fields.First(f => !f.IsStatic).FieldType.Name; if (d is { IsValueType: true } && t.FullName != "System.IntPtr") return "struct " + d.Name; return d?.BaseType?.FullName == "System.MulticastDelegate" ? "delegate" : t.Name; }
var o = new List<string>(); int used = 0; var needs = new SortedDictionary<string, int>(); var needsUsed = new SortedDictionary<string, int>(); var shapes = new HashSet<string>(); var shapesUsed = new HashSet<string>();
foreach (var m in native.OrderBy(m => m.PInvokeInfo.EntryPoint))
{
    bool u = from.TryGetValue(m, out var who); if (u) used++; var n = m.Parameters.Select(p => Bad(p.ParameterType)).Append(m.ReturnType.FullName == "System.Boolean" ? "returns bool" : Bad(m.ReturnType)).Where(x => x != null).ToList();
    foreach (var p in m.Parameters.Where(p => p.ParameterType is not ByReferenceType && Kind(p.ParameterType).StartsWith("struct"))) n.Add("struct by value: " + p.ParameterType.Name);
    foreach (var x in n.Distinct()) { needs[x] = needs.GetValueOrDefault(x) + 1; if (u) needsUsed[x] = needsUsed.GetValueOrDefault(x) + 1; }
    var shape = Kind(m.ReturnType) + "(" + string.Join(",", m.Parameters.Select(p => Kind(p.ParameterType))) + ")"; shapes.Add(shape); if (u) shapesUsed.Add(shape);
    o.Add($"{(u ? "used" : "-")}\t{m.PInvokeInfo.EntryPoint}\t{shape}\t{string.Join("; ", n)}\t{(u ? string.Join(",", who.OrderBy(x => x)) : "")}\t{m.PInvokeInfo.Module.Name} {m.PInvokeInfo.Attributes}");
}
Console.WriteLine($"{native.Count} native functions, {native.Select(m => m.PInvokeInfo.EntryPoint).Distinct().Count()} names, {used} reachable; shapes {shapes.Count}, reachable {shapesUsed.Count}; plain passing is right for {o.Count(l => l.Split('\t')[3] == "")} ({o.Count(l => l.Split('\t')[3] == "" && l.StartsWith("used"))} reachable)");
Console.WriteLine("needs (all / reachable):"); foreach (var k in needs) Console.WriteLine($"  {k.Value,4} {needsUsed.GetValueOrDefault(k.Key),4}  {k.Key}");
foreach (var g in native.Where(from.ContainsKey).SelectMany(m => from[m]).GroupBy(x => x)) Console.WriteLine($"  {g.Count(),4} from {g.Key}"); Console.WriteLine("module: " + string.Join(", ", native.GroupBy(m => m.PInvokeInfo.Module.Name + " " + m.PInvokeInfo.Attributes).Select(g => g.Key + " x" + g.Count())));
if (args.Length > 2) File.WriteAllLines(args[2], o);
// sizes: FMOD's structs as C sees them, against the size HybridCLR 8.15 works out for a loaded DLL's struct (it adds up the fields and forgets the gaps between them). Marshal.SizeOf and PtrToStructure use the latter.
(int size, int align, int sum) Lay(TypeReference t)
{
    var d = t.IsArray || t.IsPointer ? null : t.Resolve(); if (d is { IsEnum: true }) return Lay(d.Fields.First(f => !f.IsStatic).FieldType);
    switch (t.FullName) { case "System.Byte" or "System.SByte" or "System.Boolean": return (1, 1, 1); case "System.Int16" or "System.UInt16" or "System.Char": return (2, 2, 2); case "System.Int32" or "System.UInt32" or "System.Single": return (4, 4, 4); }
    if (d == null || !d.IsValueType || t.IsPrimitive) return (8, 8, 8); int at = 0, align = 1, sum = 0;
    foreach (var f in d.Fields.Where(f => !f.IsStatic)) { var x = Lay(f.FieldType); at = d.IsExplicitLayout ? Math.Max(at, x.size) : (at + x.align - 1) / x.align * x.align + x.size; sum = d.IsExplicitLayout ? Math.Max(sum, x.size) : sum + x.size; align = Math.Max(align, x.align); }
    int Up(int v) => Math.Max(1, (v + align - 1) / align * align); return (Up(at), align, Up(sum));
}
Console.WriteLine("structs whose size HybridCLR gets wrong, and those the code asks the size of:");
var asked = mods.SelectMany(m => All(m.Types)).SelectMany(t => t.Methods).Where(m => m.HasBody).SelectMany(m => m.Body.Instructions).Where(i => i.OpCode.Name == "ldtoken" && i.Operand is TypeReference && i.Next.Next?.Operand is MethodReference { Name: "SizeOf" or "PtrToStructure" }).Select(i => ((TypeReference)i.Operand).FullName).ToHashSet();
foreach (var t in mods.SelectMany(m => All(m.Types)).Where(t => t.IsValueType && !t.IsEnum && t.FullName.StartsWith("FMOD") && !t.HasGenericParameters)) { var l = Lay(t); if (l.size != l.sum || asked.Contains(t.FullName)) Console.WriteLine($"  {t.FullName,-45} real {l.size,4}  HybridCLR {l.sum,4}{(l.size != l.sum ? "  WRONG" : "")}{(asked.Contains(t.FullName) ? "  asked" : "")}"); }

// the bridge's C# declarations: one per reachable function, with plain types only. tools/stage --sound makes the same choice of types and looks for exactly these.
if (bridge != null)
{
    string Name(TypeReference t) { var d = t.Resolve(); if (d is { IsEnum: true }) t = d.Fields.First(f => !f.IsStatic).FieldType; return t.FullName switch { "System.Boolean" => "bool", "System.Byte" => "byte", "System.Int16" => "short", "System.UInt16" => "ushort", "System.Int32" => "int", "System.UInt32" => "uint", "System.Int64" => "long", "System.UInt64" => "ulong", "System.Single" => "float", "System.IntPtr" => "IntPtr", _ => null }; }
    string Arg(TypeReference t)
    {
        if (t is ByReferenceType b) return Name(b.ElementType) is { } n ? "ref " + n : "IntPtr"; if (t is ArrayType a) return (a.ElementType.FullName == "System.IntPtr" ? "[In, Out] " : "") + Name(a.ElementType) + "[]"; if (Name(t) is { } p) return p;
        if (t.Resolve().BaseType?.FullName == "System.MulticastDelegate") return "Delegate"; var l = Lay(t); if (l.size == 8) return "ulong"; throw new Exception("no plain type for " + t.FullName);
    }
    var c = new List<string> { "using System; using System.Runtime.InteropServices;", "", "namespace EnaPort", "{", "    // Made by tools/sound/calls --bridge: do not edit. FMOD's functions that the game can reach, with plain types, so that compiled code does the passing of arguments.",
        "    // The interpreter would hand over arrays, delegates and \"out bool\" wrongly. tools/stage --sound sends the game's own declarations here; the hand-made part is in Sound.cs. GPL-3.0-or-later.", "    public static partial class SoundNative", "    {",
        "#if UNITY_ANDROID && !UNITY_EDITOR", "        const string Core = \"fmod\", Studio = \"fmodstudio\";      // two libraries there", "#else", "        const string Core = \"fmodstudio\", Studio = \"fmodstudio\";      // on Windows the game brings both in one", "#endif" };
    void Add(string l) { if (!c.Contains(l)) c.Add(l); }      // two of the game's declarations can be one here
    foreach (var m in native.Where(from.ContainsKey).OrderBy(m => m.PInvokeInfo.EntryPoint).ThenBy(m => string.Join(",", m.Parameters.Select(p => p.ParameterType.FullName))))
    {
        var n = m.PInvokeInfo.EntryPoint; if (n is "FMOD5_DSP_GetMeteringInfo" or "FMOD_Studio_EventInstance_GetTimelinePosition" or "FMOD_Studio_EventInstance_SetTimelinePosition" or "FMOD_Studio_EventInstance_SetPaused") continue;      // by hand: Sound.cs, Cutscene.cs
        var types = m.Parameters.Select(p => Arg(p.ParameterType)).ToList(); var ret = Name(m.ReturnType); string Join(Func<string, int, string> f) => string.Join(", ", types.Select(f)); var lib = n.StartsWith("FMOD_Studio_") ? "Studio" : "Core";
        if (!types.Contains("Delegate")) Add($"        [DllImport({lib})] public static extern {ret} {n}({Join((t, i) => t + " " + (char)('a' + i))});");
        else { c.Add($"        [DllImport({lib}, EntryPoint = \"{n}\")] static extern {ret} {n}_({Join((t, i) => (t == "Delegate" ? "IntPtr" : t) + " " + (char)('a' + i))});"); c.Add($"        public static {ret} {n}({Join((t, i) => t + " " + (char)('a' + i))}) => {n}_({Join((t, i) => t == "Delegate" ? $"Pointer({(char)('a' + i)})" : (t.StartsWith("ref") ? "ref " : "") + (char)('a' + i))});"); }
    }
    c.Add("    }"); c.Add("}"); File.WriteAllText(bridge, string.Join("\n", c) + "\n"); Console.WriteLine($"bridge written: {bridge}");
}
