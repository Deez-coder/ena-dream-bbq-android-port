// stage <game Managed folder> <list of DLLs> <output folder>
// Makes the player's own DLLs loadable by HybridCLR. Nothing of the game is shipped: this runs on the player's copy.
//  3. The check for the game's own switch for playing without Steam always says yes.
//  5. What Rewired reports about buttons and sticks goes through EnaPort.Touch, which adds the fingers; so does the mouse cursor's lock.
//  5c. Sound banks are read from files (EnaPort.Banks) instead of being held in memory.
//  5d. A cutscene's video starts anew only after its picture was late for 30 pictures of the game, not for 1 s (EnaPort.Cutscene).
//  5e. Saves and settings are looked for where EnaPort.Keep says: the usual folder, or one of its own for the picture test's tour.
//  5f. Button hints show our touch buttons (EnaPort.Prompts) unless a controller is in use.
//  7. --time: a stopwatch (EnaPort.Timer) around every Unity method, coroutine step and render pass; names in timed.txt. For measuring only.
//  8. The search for the nearest point on a path is done by EnaPort.Paths (compiled); the original stays beside it for comparison.
//  9. The sums of heads that turn to the player are done by EnaPort.Paths.Head (compiled); the original stays beside it for comparison.
//  6. The game leaves the screen size alone. --phone: Rewired reads Android's controllers.
//  4. --silent: FMOD's native calls answer "fine" by themselves, for tests without its library. Never for players.
//  9. --sound: FMOD's native calls go through compiled code (EnaPort.SoundNative), which passes text, arrays, callbacks and yes/no values correctly. For players; needs FMOD's library in the app.
//  1. Type names that go through a facade (netstandard, System.*, UnityEngine) point straight at the library that defines them.
//  2. Overrides that scramblers made with an ".override" note on a class method get the first method's name instead (HybridCLR loses such chains).
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;

if (Environment.GetEnvironmentVariable("ENA_CHECK") != null) AppDomain.CurrentDomain.AssemblyLoad += (_, e) => { if (e.LoadedAssembly.GetName().Name!.Contains("Cryptography")) { Console.WriteLine("CRYPTOGRAPHY IS USED (Android has none): " + Environment.StackTrace); Environment.Exit(3); } };
bool silent = args.Contains("--silent"), phone = args.Contains("--phone"), time = args.Contains("--time"), sound = args.Contains("--sound"); args = args.Where(a => !a.StartsWith("--")).ToArray();
if (args.Length != 4) { Console.Error.WriteLine("stage <Managed> <list.txt> <out> <folder with EnaPort.Boot.dll> [--silent | --sound] [--phone]"); return 2; }
if (silent && sound) { Console.Error.WriteLine("--silent and --sound exclude each other"); return 2; }
string src = args[0], dst = args[2];
var names = File.ReadAllLines(args[1]).Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
if (Path.GetFullPath(src) == Path.GetFullPath(dst)) { Console.Error.WriteLine("output must not be the game's folder"); return 2; }
Directory.CreateDirectory(dst);

var res = new ByName(src, args[3]);
var mods = names.Select(n => res.Get(n).MainModule).ToList();
int errors = 0;
void Bad(string s) { errors++; if (errors <= 40) Console.WriteLine("ERROR " + s); }

// ---- 2 first: it needs the original names ----
static IEnumerable<TypeDefinition> All(IEnumerable<TypeDefinition> ts) => ts.SelectMany(t => new[] { t }.Concat(All(t.NestedTypes)));
static bool Fits(TypeReference a, TypeReference b) => a.ContainsGenericParameter || b.ContainsGenericParameter || a.FullName == b.FullName;
static bool SameShape(MethodReference a, MethodReference b) =>
    a.Parameters.Count == b.Parameters.Count && a.GenericParameters.Count == b.GenericParameters.Count &&
    Fits(a.ReturnType, b.ReturnType) && a.Parameters.Zip(b.Parameters).All(p => Fits(p.First.ParameterType, p.Second.ParameterType));
MethodDefinition Note(MethodDefinition m)
{
    foreach (var o in m.Overrides) { var d = o.Resolve(); if (d != null && !d.DeclaringType.IsInterface) return d; }
    return null;
}
MethodDefinition Base(MethodDefinition m)
{
    var n = Note(m); if (n != null) return n;
    if (!m.IsVirtual || m.IsNewSlot) return null;
    for (var t = m.DeclaringType.BaseType?.Resolve(); t != null; t = t.BaseType?.Resolve())
    {
        var c = t.Methods.Where(x => x.IsVirtual && x.Name == m.Name && SameShape(x, m)).ToList();
        if (c.Count > 1) c = c.Where(x => x.Parameters.Zip(m.Parameters).All(p => p.First.ParameterType.FullName == p.Second.ParameterType.FullName)).ToList();
        if (c.Count == 1) return c[0];
        if (c.Count > 1) { Bad($"ambiguous base of {m.FullName}"); return null; }
    }
    return null;
}
MethodDefinition Root(MethodDefinition m) { for (int i = 0; i < 100; i++) { var b = Base(m); if (b == null) return m; m = b; } throw new Exception("override loop at " + m.FullName); }

// what every overriding method leads to, noted down by position; compared with the written files at the end
static string Key(MethodDefinition m) => m.Module.Assembly.Name.Name + "|" + m.DeclaringType.FullName + "|" + m.DeclaringType.Methods.IndexOf(m);
var before = new Dictionary<string, string>();
foreach (var m in mods.SelectMany(x => All(x.Types)).SelectMany(t => t.Methods).Where(m => m.IsVirtual)) { var r = Root(m); if (r != m) before[Key(m)] = Key(r); }
foreach (var mod in mods) foreach (var a in mod.AssemblyReferences.Where(a => names.Contains(a.Name)))
    if (!mods.Contains(res.Resolve(a).MainModule)) Bad($"{mod.Name} sees a second copy of {a.Name}");

var rename = new Dictionary<MethodDefinition, string>(); var noted = new List<MethodDefinition>();
foreach (var m in mods.SelectMany(x => All(x.Types)).SelectMany(t => t.Methods).Where(m => m.IsVirtual))
{
    bool note = Note(m) != null; if (note) noted.Add(m);
    var r = Root(m); if (r != m && r.Name != m.Name) rename[m] = r.Name;
}
var refs = new List<(MemberReference r, string to)>();
foreach (var mod in mods)
    foreach (var mr in mod.GetMemberReferences().OfType<MethodReference>())
    {
        MethodDefinition d = null; try { d = mr.Resolve(); } catch (AssemblyResolutionException) { }
        if (d != null && rename.TryGetValue(d, out var to)) refs.Add((mr, to));
    }
foreach (var m in noted)
{
    foreach (var o in m.Overrides.Where(o => !o.Resolve().DeclaringType.IsInterface).ToList()) m.Overrides.Remove(o);
    m.IsReuseSlot = true;
}
foreach (var (m, to) in rename) m.Name = to;
foreach (var (r, to) in refs) r.Name = to;
int clash = 0;
foreach (var t in rename.Keys.Select(m => m.DeclaringType).Distinct())
    clash += t.Methods.GroupBy(m => m.Name + "`" + m.GenericParameters.Count + "(" + string.Join(",", m.Parameters.Select(p => p.ParameterType.FullName)) + ")" + m.ReturnType.FullName).Count(g => g.Count() > 1);
if (clash > 0) Bad($"{clash} methods now share a name and parameters");
Console.WriteLine($"overrides: {noted.Count} notes removed, {rename.Count} methods renamed, {refs.Count} references followed");

// ---- 3: no Steam on a phone. The game has a start switch for playing without it (-nosteam); this makes its check always answer as with that switch. Extras that Steam grants: 3b. ----
var steam = mods.SelectMany(m => m.Types).FirstOrDefault(t => t.Name == "SteamManager")?.Methods.FirstOrDefault(m => m.Name == "GetShouldIgnoreSteam");
if (steam == null) Bad("the check for the switch -nosteam was not found");
else { var b = steam.Body; b.Instructions.Clear(); b.ExceptionHandlers.Clear(); b.Variables.Clear(); b.Instructions.Add(Instruction.Create(OpCodes.Ldc_I4_1)); b.Instructions.Add(Instruction.Create(OpCodes.Ret)); }

// ---- 3b: whether the player owns the Supporter Edition. The game asks Steam; here EnaPort.Supporter answers, which says yes only after the set-up found the owner's bonus files, all of them and unchanged. ----
{
    var game = mods.First(m => m.Assembly.Name.Name == "JoelG.ENA4"); var a = game.AssemblyReferences.FirstOrDefault(x => x.Name == "EnaPort.Boot"); if (a == null) game.AssemblyReferences.Add(a = new AssemblyNameReference("EnaPort.Boot", new Version(0, 0, 0, 0)));
    MethodReference Ask(string n) => new(n, game.TypeSystem.Boolean, new TypeReference("EnaPort", "Supporter", game, a));
    var owns = game.GetType("JoelG.ENA4.DLCOwnership")?.Methods.FirstOrDefault(m => m.Name == "OwnsContent"); var il = owns?.Body.Instructions; int up = il == null ? -1 : il.ToList().FindIndex(i => i.Operand is MethodReference { Name: "get_Initialized", DeclaringType.Name: "SteamManager" });
    int id = il == null ? -1 : il.ToList().FindIndex(i => i.Operand is MethodReference { Name: "BIsSubscribedApp" });
    if (up < 0 || id < up || il[id - 1].OpCode != OpCodes.Newobj || !(il[id - 2].Operand is int app && app == 3416090)) Bad("the check for the Supporter Edition was not found");
    else { il[up].Operand = Ask("Owned"); il[id - 2].OpCode = OpCodes.Nop; il[id - 2].Operand = null; il[id - 1].OpCode = OpCodes.Nop; il[id - 1].Operand = null; il[id].Operand = Ask("Owned"); }
    var files = game.GetType("JoelG.ENA4.UI.SupporterContentMenu")?.Methods.FirstOrDefault(m => m.Name == "OpenExtrasDirectory");
    if (files == null) Bad("the Supporter menu's way to the bonus files was not found");
    else { var w = files.Body.GetILProcessor(); var first = files.Body.Instructions[0]; w.InsertBefore(first, Instruction.Create(OpCodes.Call, Ask("Show"))); w.InsertBefore(first, Instruction.Create(OpCodes.Brfalse, first)); w.InsertBefore(first, Instruction.Create(OpCodes.Ret)); }
}

// ---- 4 ----
if (silent)
{
    var fmod = mods.First(m => m.Assembly.Name.Name == "FMODUnity"); int calls = 0;
    var count = new FieldDefinition("s_NextHandle", FieldAttributes.Static | FieldAttributes.Assembly, fmod.TypeSystem.Int32); fmod.Types.First(t => t.FullName == "FMOD.VERSION").Fields.Add(count);
    foreach (var m in All(fmod.Types).SelectMany(t => t.Methods).Where(m => m.HasPInvokeInfo && m.PInvokeInfo.Module.Name.StartsWith("fmodstudio")).ToList())
    {
        m.PInvokeInfo = null; m.IsPInvokeImpl = false; /* this order: Cecil sets the flag again */ m.ImplAttributes = MethodImplAttributes.IL; m.Body = new MethodBody(m) { InitLocals = true }; var il = m.Body.GetILProcessor(); calls++;
        foreach (var p in m.Parameters.Where(p => p.IsOut && p.ParameterType.IsByReference))
        {
            var t = ((ByReferenceType)p.ParameterType).ElementType; il.Emit(OpCodes.Ldarg, p);
            if (t.FullName == "System.IntPtr" && !m.Name.Contains("UserData"))      // a handle: every object its own number
            { il.Emit(OpCodes.Ldsfld, count); il.Emit(OpCodes.Ldc_I4_1); il.Emit(OpCodes.Add); il.Emit(OpCodes.Dup); il.Emit(OpCodes.Stsfld, count); il.Emit(OpCodes.Conv_I); il.Emit(OpCodes.Stind_I); }
            else if (t.Name is "PLAYBACK_STATE" or "LOADING_STATE") { il.Emit(OpCodes.Ldc_I4, t.Name == "PLAYBACK_STATE" ? 2 : 3); il.Emit(OpCodes.Stind_I4); }      // stopped; loaded
            else if (t.Name is "Int64" or "UInt64") { il.Emit(OpCodes.Ldc_I8, 0L); il.Emit(OpCodes.Stind_I8); }
            else if (t.Name == "Single") { il.Emit(OpCodes.Ldc_R4, 0f); il.Emit(OpCodes.Stind_R4); }
            else if (t.Name == "Boolean") { il.Emit(OpCodes.Ldc_I4_0); il.Emit(OpCodes.Stind_I1); }
            else if (t.FullName == "System.IntPtr") { il.Emit(OpCodes.Ldc_I4_0); il.Emit(OpCodes.Conv_I); il.Emit(OpCodes.Stind_I); }
            else if (t.Name is "Int32" or "UInt32") { il.Emit(OpCodes.Ldc_I4_0); il.Emit(OpCodes.Stind_I4); }
            else il.Emit(OpCodes.Initobj, t);
        }
        if (m.ReturnType.FullName == "System.Boolean") il.Emit(OpCodes.Ldc_I4_1);      // "is valid"
        else if (m.ReturnType.FullName != "System.Void") { var v = new VariableDefinition(m.ReturnType); m.Body.Variables.Add(v); il.Emit(OpCodes.Ldloc, v); }      // RESULT.OK is 0
        il.Emit(OpCodes.Ret);
    }
    Console.WriteLine($"silent: {calls} FMOD calls answered without its library");
}

// ---- 9 ----
if (sound)
{
    var fmod = mods.First(m => m.Assembly.Name.Name == "FMODUnity"); var native = res.Get("EnaPort.Boot").MainModule.GetType("EnaPort.SoundNative");
    AssemblyNameReference Boot(ModuleDefinition mod) { var a = mod.AssemblyReferences.FirstOrDefault(x => x.Name == "EnaPort.Boot"); if (a == null) mod.AssemblyReferences.Add(a = new AssemblyNameReference("EnaPort.Boot", new Version(0, 0, 0, 0))); return a; }
    var home = new TypeReference("EnaPort", "SoundNative", fmod, Boot(fmod)); var ptr = fmod.TypeSystem.IntPtr;
    TypeReference Plain(TypeReference t) { var d = t.IsArray ? null : t.Resolve(); return d is { IsEnum: true } ? d.Fields.First(f => !f.IsStatic).FieldType : t; }
    var core = res.Get("mscorlib").Name; var lib = fmod.AssemblyReferences.FirstOrDefault(x => x.Name == core.Name); if (lib == null) fmod.AssemblyReferences.Add(lib = new AssemblyNameReference(core.Name, core.Version) { PublicKeyToken = core.PublicKeyToken }); var callback = new TypeReference("System", "Delegate", fmod, lib);
    bool Simple(TypeReference t) => t.FullName == "System.IntPtr" || t.IsPrimitive;
    static bool Api(TypeDefinition t) { while (t.DeclaringType != null) t = t.DeclaringType; return t.Namespace is "FMOD" or "FMOD.Studio"; }
    static string Sig(MethodReference m) => m.DeclaringType.GetElementType().FullName + "::" + m.Name + "(" + string.Join(",", m.Parameters.Select(p => p.ParameterType.FullName)) + ")";
    (int size, int align) Lay(TypeReference t)      // as C sees it
    {
        if (t.IsArray || t.IsPointer) return (8, 8); t = Plain(t); switch (t.FullName) { case "System.Byte" or "System.SByte" or "System.Boolean": return (1, 1); case "System.Int16" or "System.UInt16" or "System.Char": return (2, 2); case "System.Int32" or "System.UInt32" or "System.Single": return (4, 4); }
        var d = t.Resolve(); if (t.IsPrimitive || !d.IsValueType || t.FullName == "System.IntPtr") return (8, 8); int at = 0, align = 1;
        foreach (var f in d.Fields.Where(f => !f.IsStatic)) { if (f.HasMarshalInfo) throw new Exception("no plain layout: " + d.FullName); var x = Lay(f.FieldType); at = d.IsExplicitLayout ? Math.Max(at, f.Offset + x.size) : (at + x.align - 1) / x.align * x.align + x.size; align = Math.Max(align, x.align); }
        return (Math.Max(1, (at + align - 1) / align * align), align);
    }
    // what the game can reach: everything FMOD's C# wrapper is asked for by any other code
    var defs = fmod.Types.Where(Api).SelectMany(t => All(new[] { t })).SelectMany(t => t.Methods).ToDictionary(Sig); var seen = new HashSet<MethodDefinition>(); var todo = new Queue<MethodDefinition>(mods.SelectMany(m => All(m.Types)).Where(t => !(t.Module == fmod && Api(t))).SelectMany(t => t.Methods));
    while (todo.Count > 0) { var m = todo.Dequeue(); if (!m.HasBody) continue; foreach (var i in m.Body.Instructions) if (i.Operand is MethodReference r && defs.TryGetValue(Sig(r), out var d) && seen.Add(d)) todo.Enqueue(d); }
    int calls = 0, sizes = 0;
    foreach (var m in seen.Where(m => m.HasPInvokeInfo).ToList())
    {
        string name = m.PInvokeInfo.EntryPoint; var body = new List<Instruction>(); var want = new List<TypeReference>(); bool ok = m.PInvokeInfo.Module.Name == "fmodstudio";
        foreach (var p in m.Parameters)
        {
            var t = p.ParameterType; void Pass(TypeReference to, params OpCode[] then) { want.Add(to); foreach (var o in then) body.Add(Instruction.Create(o)); }
            if (t is ByReferenceType r && r.ElementType.Name == "DSP_METERING_INFO") foreach (var f in r.ElementType.Resolve().Fields) { body.Add(Instruction.Create(OpCodes.Ldarg, p)); body.Add(Instruction.Create(OpCodes.Ldflda, f)); want.Add(new ByReferenceType(f.FieldType)); }      // the one struct with arrays inside
            else if (t is ByReferenceType b) { body.Add(Instruction.Create(OpCodes.Ldarg, p)); var e = Plain(b.ElementType); if (Simple(e)) Pass(new ByReferenceType(e)); else Pass(ptr, OpCodes.Conv_U); }
            else if (t is ArrayType || Simple(Plain(t))) { body.Add(Instruction.Create(OpCodes.Ldarg, p)); Pass(Plain(t)); }
            else if (t.Resolve().BaseType?.FullName == "System.MulticastDelegate") { body.Add(Instruction.Create(OpCodes.Ldarg, p)); Pass(callback); }
            else if (Lay(t).size == 8) { body.Add(Instruction.Create(OpCodes.Ldarga, p)); Pass(fmod.TypeSystem.UInt64, OpCodes.Ldind_I8); }      // two numbers in one register, on both kinds of processor
            else ok = false;
        }
        var give = Plain(m.ReturnType); var found = native?.Methods.Count(x => x.IsPublic && x.Name == name && x.ReturnType.FullName == give.FullName && x.Parameters.Select(q => q.ParameterType.FullName).SequenceEqual(want.Select(w => w.FullName))) ?? 0;
        if (!ok || found != 1) { Bad($"sound: EnaPort.SoundNative has no {name}({string.Join(",", want.Select(w => w.FullName))}); make it anew with tools/sound/calls --bridge"); continue; }
        var to = new MethodReference(name, give, home); foreach (var w in want) to.Parameters.Add(new ParameterDefinition(w));
        m.PInvokeInfo = null; m.IsPInvokeImpl = false; m.ImplAttributes = MethodImplAttributes.IL; m.Body = new MethodBody(m); foreach (var i in body.Append(Instruction.Create(OpCodes.Call, to)).Append(Instruction.Create(OpCodes.Ret))) m.Body.Instructions.Add(i); calls++;
    }
    // HybridCLR adds up a struct's fields and forgets the gaps between them, so it answers 208 for CREATESOUNDEXINFO, which is 224 bytes: the sizes are written in as numbers
    foreach (var mod in mods.Where(m => m.Assembly.Name.Name.StartsWith("FMODUnity"))) foreach (var m in All(mod.Types).SelectMany(t => t.Methods).Where(m => m.HasBody))
        foreach (var i in m.Body.Instructions.Where(i => i.OpCode == OpCodes.Ldtoken && i.Next?.Next?.Operand is MethodReference { Name: "SizeOf" }).ToList())
        {
            var type = (TypeReference)i.Operand; if (type.Name == "BANK_INFO") continue;      // holds a callback; nothing asks for it
            i.OpCode = OpCodes.Ldc_I4; i.Operand = Lay(type).size; foreach (var n in new[] { i.Next, i.Next.Next }) { n.OpCode = OpCodes.Nop; n.Operand = null; } sizes++;
        }
    var order = fmod.GetType("FMODUnity.RuntimeUtils")?.Methods.FirstOrDefault(m => m.Name == "EnforceLibraryOrder"); if (order == null) Bad("sound: the first call into FMOD was not found");
    else order.Body.GetILProcessor().InsertBefore(order.Body.Instructions[0], Instruction.Create(OpCodes.Call, new MethodReference("Start", fmod.TypeSystem.Void, new TypeReference("EnaPort", "Sound", fmod, Boot(fmod)))));
    Console.WriteLine($"sound: {calls} FMOD calls go through compiled code, {sizes} struct sizes written in"); if (calls < 90 || sizes < 7) Bad("sound hooks missing");
}

// ---- 5: inside Rewired itself, so menus and every script get it ----
{
    var rw = mods.First(m => m.Assembly.Name.Name == "Rewired_Core"); var player = rw.GetType("Rewired.Player"); int reads = 0, cursor = 0;
    TypeReference Touch(ModuleDefinition m) { var a = m.AssemblyReferences.FirstOrDefault(x => x.Name == "EnaPort.Boot"); if (a == null) m.AssemblyReferences.Add(a = new AssemblyNameReference("EnaPort.Boot", new Version(0, 0, 0, 0))); return new TypeReference("EnaPort", "Touch", m, a); }
    var touch = Touch(rw);
    foreach (var m in player.Methods.Where(m => m.HasBody && m.Name is "GetButton" or "GetButtonDown" or "GetButtonUp" or "GetAxis" or "GetAxisRaw" or "GetAxis2D" or "GetAxis2DRaw" or "GetAnyButton" or "GetAnyButtonDown"))
    {
        if (!m.Parameters.All(p => p.ParameterType.FullName is "System.Int32" or "System.String")) { Bad("unexpected " + m.FullName); continue; }
        var to = new MethodReference(m.Name.Replace("Raw", ""), m.ReturnType, touch); to.Parameters.Add(new ParameterDefinition(m.ReturnType)); foreach (var p in m.Parameters) to.Parameters.Add(new ParameterDefinition(p.ParameterType));
        m.Body.SimplifyMacros(); var il = m.Body.GetILProcessor();
        foreach (var i in m.Body.Instructions.Where(i => i.OpCode == OpCodes.Ret).ToList())
        {
            var end = m.Parameters.Select(p => il.Create(OpCodes.Ldarg, p)).Append(il.Create(OpCodes.Call, to)).Append(il.Create(OpCodes.Ret)).ToList();
            i.OpCode = OpCodes.Nop; i.Operand = null; var at = i; foreach (var e in end) { il.InsertAfter(at, e); at = e; }      // the old "return" stays as a place to jump to
        }
        m.Body.OptimizeMacros(); reads++;
    }
    foreach (var mod in mods.Where(m => m.Assembly.Name.Name == "JoelG.ENA4")) foreach (var i in All(mod.Types).SelectMany(t => t.Methods).Where(m => m.HasBody).SelectMany(m => m.Body.Instructions))
        if (i.Operand is MethodReference { DeclaringType.FullName: "UnityEngine.Cursor" } c && c.Name.EndsWith("_lockState")) { var to = new MethodReference(c.Name, c.ReturnType, Touch(mod)); foreach (var p in c.Parameters) to.Parameters.Add(new ParameterDefinition(p.ParameterType)); i.Operand = to; cursor++; }
    Console.WriteLine($"touch: {reads} of Rewired's reads, {cursor} cursor locks"); if (reads < 14 || cursor < 2) Bad("touch hooks missing");
}
// ---- 5b: the game's levels are loaded files, not part of the app, so questions about Unity's level list go to EnaPort.Levels ----
{
    int asked = 0;
    foreach (var mod in mods) foreach (var i in All(mod.Types).SelectMany(t => t.Methods).Where(m => m.HasBody).SelectMany(m => m.Body.Instructions).ToList())
    {
        if (i.Operand is not MethodReference c || c.DeclaringType.FullName is not ("UnityEngine.SceneManagement.SceneManager" or "UnityEngine.SceneManagement.SceneUtility" or "UnityEngine.SceneManagement.Scene")) continue;
        bool scene = c.Name == "get_buildIndex"; if (!scene && c.Name is not ("GetBuildIndexByScenePath" or "GetScenePathByBuildIndex" or "get_sceneCountInBuildSettings") && !(c.Name.StartsWith("LoadScene") && c.Parameters[0].ParameterType.FullName == "System.Int32")) continue;
        if (c.Name.StartsWith("LoadScene") && (c.Name != "LoadScene" || c.Parameters.Count != 1)) { Console.WriteLine($"levels: not redirected: {mod.Name} {c.FullName}"); continue; }
        var a = mod.AssemblyReferences.FirstOrDefault(x => x.Name == "EnaPort.Boot"); if (a == null) mod.AssemblyReferences.Add(a = new AssemblyNameReference("EnaPort.Boot", new Version(0, 0, 0, 0)));
        var to = new MethodReference(c.Name, c.ReturnType, new TypeReference("EnaPort", "Levels", mod, a)); if (scene) to.Parameters.Add(new ParameterDefinition(new ByReferenceType(c.DeclaringType))); foreach (var p in c.Parameters) to.Parameters.Add(new ParameterDefinition(p.ParameterType));
        i.OpCode = OpCodes.Call; i.Operand = to; asked++;
    }
    Console.WriteLine($"levels: {asked} questions redirected"); if (asked < 7) Bad("level hooks missing");
}
// ---- 5c: sound banks are read from files, not loaded whole into memory (EnaPort.Banks) ----
{
    AssemblyNameReference Boot(ModuleDefinition mod) { var a = mod.AssemblyReferences.FirstOrDefault(x => x.Name == "EnaPort.Boot"); if (a == null) mod.AssemblyReferences.Add(a = new AssemblyNameReference("EnaPort.Boot", new Version(0, 0, 0, 0))); return a; }
    MethodReference Banks(ModuleDefinition mod, string name, TypeReference gives) { var r = new MethodReference(name, gives, new TypeReference("EnaPort", "Banks", mod, Boot(mod))); r.Parameters.Add(new ParameterDefinition(mod.TypeSystem.String)); return r; }
    var load = mods.SelectMany(m => m.Types).FirstOrDefault(t => t.FullName == "FMODUnity.RuntimeManager")?.Methods.Where(m => m.Name == "LoadBank" && m.Parameters[0].ParameterType.FullName == "System.String").ToList();
    var own = load?.FirstOrDefault(m => m.Parameters.Count == 3); var open = load?.FirstOrDefault(m => m.Parameters.Count == 2);
    var game = mods.SelectMany(m => m.Types).FirstOrDefault(t => t.FullName == "JoelG.ENA4.Audio.AudioBankManager")?.Methods.FirstOrDefault(m => m.Name == "LoadBanksWithLabel");
    var call = own?.Body.Instructions.FirstOrDefault(i => i.Operand is MethodReference { Name: "loadBankFile" }); var path = call; while (path != null && !(path.OpCode.Name.StartsWith("ldloc") && path.Next.OpCode == OpCodes.Ldc_I4_0)) path = path.Previous;
    if (open == null || game == null || path == null) Bad("the sound banks' loading was not found");
    else
    {
        own.Body.GetILProcessor().InsertAfter(path, Instruction.Create(OpCodes.Call, Banks(own.Module, "Where", own.Module.TypeSystem.String)));
        var mod = game.Module; var str = mod.TypeSystem.String; var b = game.Body; b.Instructions.Clear(); b.ExceptionHandlers.Clear(); b.Variables.Clear(); b.InitLocals = true;
        var list = new VariableDefinition(new ArrayType(str)); var n = new VariableDefinition(mod.TypeSystem.Int32); b.Variables.Add(list); b.Variables.Add(n);      // foreach (name in Names(label)) RuntimeManager.LoadBank(name, false);
        var il = b.GetILProcessor(); var body = Instruction.Create(OpCodes.Ldloc, list); var test = Instruction.Create(OpCodes.Ldloc, n);
        foreach (var i in new[] { Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Call, Banks(mod, "Names", new ArrayType(str))), Instruction.Create(OpCodes.Stloc, list), Instruction.Create(OpCodes.Ldc_I4_0), Instruction.Create(OpCodes.Stloc, n), Instruction.Create(OpCodes.Br, test),
            body, Instruction.Create(OpCodes.Ldloc, n), Instruction.Create(OpCodes.Ldelem_Ref), Instruction.Create(OpCodes.Ldc_I4_0), Instruction.Create(OpCodes.Call, mod.ImportReference(open)),
            Instruction.Create(OpCodes.Ldloc, n), Instruction.Create(OpCodes.Ldc_I4_1), Instruction.Create(OpCodes.Add), Instruction.Create(OpCodes.Stloc, n),
            test, Instruction.Create(OpCodes.Ldloc, list), Instruction.Create(OpCodes.Ldlen), Instruction.Create(OpCodes.Conv_I4), Instruction.Create(OpCodes.Blt, body), Instruction.Create(OpCodes.Ret) }) il.Append(i);
        Console.WriteLine("banks: read from files");
    }
}
// ---- 5d: how long a cutscene's picture may be late before the video starts anew (EnaPort.Cutscene) ----
{
    int late = 0; var b = mods.SelectMany(m => m.Types).FirstOrDefault(t => t.FullName == "JoelG.ENA4.UI.ScreenSpaceVideoPlayableBehaviour")?.Methods.FirstOrDefault(m => m.Name == "PrepareFrame");
    if (b != null) foreach (var i in b.Body.Instructions) if (i.Operand is MethodReference { Name: "MoveTowards", DeclaringType.FullName: "UnityEngine.Mathf" } c)
    {
        var mod = b.Module; var a = mod.AssemblyReferences.FirstOrDefault(x => x.Name == "EnaPort.Boot"); if (a == null) mod.AssemblyReferences.Add(a = new AssemblyNameReference("EnaPort.Boot", new Version(0, 0, 0, 0)));
        var to = new MethodReference("Late", mod.TypeSystem.Single, new TypeReference("EnaPort", "Cutscene", mod, a)); foreach (var p in c.Parameters) to.Parameters.Add(new ParameterDefinition(p.ParameterType)); i.Operand = to; late++;
    }
    Console.WriteLine($"cutscenes: {late} counter"); if (late != 1) Bad("the cutscenes' counter was not found");
}
// ---- 5e: where the game keeps saves and settings (EnaPort.Keep): the picture test's tour gets a folder of its own ----
{
    int asked = 0; foreach (var mod in mods.Where(m => m.Assembly.Name.Name is "LMirman.Utilities" or "JoelG.ENA4" or "Assembly-CSharp-firstpass"))
        foreach (var i in All(mod.Types).SelectMany(t => t.Methods).Where(m => m.HasBody).SelectMany(m => m.Body.Instructions)) if (i.Operand is MethodReference { Name: "get_persistentDataPath", DeclaringType.FullName: "UnityEngine.Application" } c)
        {
            var a = mod.AssemblyReferences.FirstOrDefault(x => x.Name == "EnaPort.Boot"); if (a == null) mod.AssemblyReferences.Add(a = new AssemblyNameReference("EnaPort.Boot", new Version(0, 0, 0, 0)));
            i.Operand = new MethodReference(c.Name, c.ReturnType, new TypeReference("EnaPort", "Keep", mod, a)); asked++;
        }
    Console.WriteLine($"saves: {asked} questions for their place redirected"); if (asked < 3) Bad("the saves' place was not found");
}
// ---- 5f: button hints ask EnaPort.Prompts first; null = the game's own answer ----
{
    var m = mods.SelectMany(x => x.Types).FirstOrDefault(t => t.FullName == "LMirman.RewiredGlyphs.InputGlyphs")?.Methods.FirstOrDefault(x => x.Name == "GetSpecificCurrentGlyph" && x.Parameters[0].ParameterType.Name == "Player");
    if (m == null || m.Parameters[1].Name != "actionID" || m.Parameters[3].Name != "axisRange") Bad("the button hints were not found");
    else
    {
        var mod = m.Module; var a = mod.AssemblyReferences.FirstOrDefault(x => x.Name == "EnaPort.Boot"); if (a == null) mod.AssemblyReferences.Add(a = new AssemblyNameReference("EnaPort.Boot", new Version(0, 0, 0, 0)));
        var ask = new MethodReference("For", mod.TypeSystem.Object, new TypeReference("EnaPort", "Prompts", mod, a)); ask.Parameters.Add(new ParameterDefinition(mod.TypeSystem.Int32));
        m.Body.SimplifyMacros(); var il = m.Body.GetILProcessor(); var first = m.Body.Instructions[0]; var no = Instruction.Create(OpCodes.Pop);
        foreach (var i in new[] { Instruction.Create(OpCodes.Ldarg, m.Parameters[1]), Instruction.Create(OpCodes.Call, ask), Instruction.Create(OpCodes.Dup), Instruction.Create(OpCodes.Brfalse, no), Instruction.Create(OpCodes.Castclass, m.ReturnType), Instruction.Create(OpCodes.Ldarg, m.Parameters[3]), Instruction.Create(OpCodes.Ldc_I4_0), Instruction.Create(OpCodes.Stind_I4), Instruction.Create(OpCodes.Ret), no }) il.InsertBefore(first, i);
        m.Body.OptimizeMacros(); Console.WriteLine("hints: ask for our buttons first");
    }
}
// ---- 6: the port chooses the screen size, not the game ----
{ var video = mods.First(m => m.Assembly.Name.Name == "JoelG.ENA4").GetType("JoelG.ENA4.VideoPreferences"); foreach (var name in new[] { "EstablishResolution", "SetResolutionPreferenceToNative" }) { var b = video.Methods.First(m => m.Name == name).Body; b.Instructions.Clear(); b.ExceptionHandlers.Clear(); b.Variables.Clear(); b.Instructions.Add(Instruction.Create(OpCodes.Ret)); } }
if (phone)
{
    int n = 0; foreach (var i in mods.SelectMany(m => m.Types).First(t => t.FullName == "Rewired.InputManager").Methods.First(x => x.Name == "DetectPlatform").Body.Instructions)
        if (i.Operand is FieldReference { Name: "platform" } && i.Previous.OpCode == OpCodes.Ldc_I4_1) { i.Previous.OpCode = OpCodes.Ldc_I4_7; n++; }      // Rewired.Platforms.Platform: Windows 1, Android 7
    Console.WriteLine($"phone: Rewired's platform set {n} times"); if (n != 1) Bad("Rewired's platform not found");
}

// ---- 8 ----
{
    var path = mods.SelectMany(m => m.Types).FirstOrDefault(t => t.FullName == "PathCreation.VertexPath"); var old = path?.Methods.FirstOrDefault(m => m.Name == "CalculateClosestPointOnPathData" && m.Parameters.Count == 1);
    var made = old?.Body.Instructions.FirstOrDefault(i => i.OpCode == OpCodes.Newobj)?.Operand as MethodReference; var pts = path?.Fields.FirstOrDefault(f => f.Name == "localPoints"); var closed = path?.Fields.FirstOrDefault(f => f.Name == "isClosedLoop");
    if (made == null || made.Parameters.Count != 3 || pts == null || closed == null) Bad("the path search was not found");
    else
    {
        var mod = path.Module; var a = mod.AssemblyReferences.FirstOrDefault(x => x.Name == "EnaPort.Boot"); if (a == null) mod.AssemblyReferences.Add(a = new AssemblyNameReference("EnaPort.Boot", new Version(0, 0, 0, 0)));
        var v3 = old.Parameters[0].ParameterType; var num = mod.TypeSystem.Int32; var find = new MethodReference("Closest", mod.TypeSystem.Single, new TypeReference("EnaPort", "Paths", mod, a)); foreach (var t in new TypeReference[] { v3, new ArrayType(v3), mod.TypeSystem.Boolean, new ByReferenceType(num), new ByReferenceType(num) }) find.Parameters.Add(new ParameterDefinition(t));
        var now = new MethodDefinition(old.Name, old.Attributes, old.ReturnType); var p = new ParameterDefinition("localPoint", ParameterAttributes.None, v3); now.Parameters.Add(p); path.Methods.Add(now); now.Body.InitLocals = true;
        VariableDefinition V(TypeReference t) { var v = new VariableDefinition(t); now.Body.Variables.Add(v); return v; } var from = V(num); var to = V(num); var part = V(mod.TypeSystem.Single); var il = now.Body.GetILProcessor();
        il.Emit(OpCodes.Ldarg, p); il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, pts); il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, closed); il.Emit(OpCodes.Ldloca, from); il.Emit(OpCodes.Ldloca, to); il.Emit(OpCodes.Call, find); il.Emit(OpCodes.Stloc, part);
        il.Emit(OpCodes.Ldloc, from); il.Emit(OpCodes.Ldloc, to); il.Emit(OpCodes.Ldloc, part); il.Emit(OpCodes.Newobj, made); il.Emit(OpCodes.Ret); now.Body.OptimizeMacros(); int n = 0;
        foreach (var i in path.Methods.Where(m => m.HasBody).SelectMany(m => m.Body.Instructions)) if (i.Operand == old) { i.Operand = now; n++; }
        old.Name += "_Original"; Console.WriteLine($"paths: {n} searches go to compiled code"); if (n < 3) Bad("path searches missing");

        // a follower's place and direction in one compiled call: VertexPath.Place(metres, end, turned, out at, out facing), used by PathFollower.Update and FixedUpdate
        FieldDefinition F(string name) => path.Fields.First(f => f.Name == name); var point = path.Methods.First(m => m.Name == "GetPointAtDistance"); var rotation = path.Methods.First(m => m.Name == "GetRotationAtDistance"); var quat = rotation.ReturnType; var transform = F("transform").FieldType; var single = mod.TypeSystem.Single;
        var ours = new MethodReference("Place", mod.TypeSystem.Void, new TypeReference("EnaPort", "Paths", mod, a)); foreach (var t in new TypeReference[] { new ArrayType(v3), new ArrayType(v3), new ArrayType(v3), new ArrayType(single), single, transform, num, single, num, v3, new ByReferenceType(v3), new ByReferenceType(quat) }) ours.Parameters.Add(new ParameterDefinition(t));
        for (int k = 10; k < 12; k++) ours.Parameters[k].Attributes = ParameterAttributes.Out;
        var place = new MethodDefinition("Place", MethodAttributes.Public | MethodAttributes.HideBySig, mod.TypeSystem.Void); foreach (var (name, t) in new (string, TypeReference)[] { ("metres", single), ("end", point.Parameters[1].ParameterType), ("turned", v3), ("at", new ByReferenceType(v3)), ("facing", new ByReferenceType(quat)) }) place.Parameters.Add(new ParameterDefinition(name, t.IsByReference ? ParameterAttributes.Out : ParameterAttributes.None, t)); path.Methods.Add(place);
        il = place.Body.GetILProcessor(); foreach (var f in new[] { "localPoints", "localTangents", "localNormals", "times", "length", "transform", "space" }) { il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, F(f)); } foreach (var q in place.Parameters) il.Emit(OpCodes.Ldarg, q); il.Emit(OpCodes.Call, ours); il.Emit(OpCodes.Ret); place.Body.OptimizeMacros();
        var follower = mods.SelectMany(m => m.Types).FirstOrDefault(t => t.FullName == "PathCreation.Examples.PathFollower"); int swapped = 0;
        foreach (var m in follower?.Methods.Where(m => m.Name is "Update" or "FixedUpdate").ToList() ?? new())
        {
            var code = m.Body.Instructions; int at = -1, stop = -1; VariableDefinition pos = null, rot = null; m.Body.SimplifyMacros();
            for (int k = 0; k < code.Count; k++)
            {
                if (at < 0 && code[k].OpCode == OpCodes.Stfld && code[k].Operand is FieldReference { Name: "distanceTravelled" }) at = k + 1;
                if (at > 0 && pos == null && code[k].OpCode == OpCodes.Stloc) pos = (VariableDefinition)code[k].Operand;
                if (at > 0 && code[k].OpCode == OpCodes.Call && code[k].Operand is MethodReference { Name: "Euler" }) { rot = code[k + 1].Operand as VariableDefinition; stop = k + 1; break; }
            }
            if (stop < 0 || rot == null || code[stop].OpCode != OpCodes.Stloc || code.Skip(at).Take(stop - at).Any(i => i.OpCode.FlowControl is FlowControl.Branch or FlowControl.Cond_Branch) || code.Any(i => i.Operand is Instruction x && code.IndexOf(x) is var y && y > at && y <= stop)) { Bad("PathFollower." + m.Name + " looks different"); continue; }
            FieldReference Own(string name) => follower.Fields.First(f => f.Name == name); var road = code.Skip(at).First(i => i.Operand is MethodReference { Name: "get_path" }).Operand as MethodReference; var w = m.Body.GetILProcessor(); var start = code[at]; var prev = code[at - 1]; for (int k = stop; k >= at; k--) w.Remove(code[k]);
            var fresh = new List<Instruction> { w.Create(OpCodes.Ldarg_0), w.Create(OpCodes.Ldfld, Own("pathCreator")), w.Create(OpCodes.Callvirt, road) }; foreach (var f in new[] { "distanceTravelled", "endOfPathInstruction", "rotationOffset" }) { fresh.Add(w.Create(OpCodes.Ldarg_0)); fresh.Add(w.Create(OpCodes.Ldfld, Own(f))); }
            fresh.Add(w.Create(OpCodes.Ldloca, pos)); fresh.Add(w.Create(OpCodes.Ldloca, rot)); fresh.Add(w.Create(OpCodes.Callvirt, follower.Module.ImportReference(place))); foreach (var i in fresh) { w.InsertAfter(prev, i); prev = i; } m.Body.OptimizeMacros(); swapped++;
        }
        Console.WriteLine($"paths: {swapped} follower methods place their thing with one compiled call"); if (swapped != 2) Bad("path followers missing");
    }
}
// ---- 9 ----
{
    // heads that turn to the player (45 in Lost Village, every frame): the sums go to EnaPort.Paths.Head in one compiled call; the original stays beside it for comparison
    var heads = mods.SelectMany(m => m.Types).FirstOrDefault(t => t.FullName == "JoelG.ENA4.Rendering.NPCHeadFollow"); var old = heads?.Methods.FirstOrDefault(m => m.Name == "LateUpdate" && m.Parameters.Count == 0);
    var used = new[] { "target", "headBone", "lookTargetOffset", "lookOffset", "headMaxTurnAngle", "headTrackingSpeed", "requireTrigger", "inRange" }; var fields = used.Select(n => heads?.Fields.FirstOrDefault(f => f.Name == n)).ToArray();
    var active = heads?.Fields.FirstOrDefault(f => f.Name == "followActive"); var current = heads?.Fields.FirstOrDefault(f => f.Name == "currentLookRotation");
    if (old == null || active == null || current == null || fields.Any(f => f == null)) Bad("NPCHeadFollow looks different");
    else
    {
        var mod = heads.Module; var a = mod.AssemblyReferences.FirstOrDefault(x => x.Name == "EnaPort.Boot"); if (a == null) mod.AssemblyReferences.Add(a = new AssemblyNameReference("EnaPort.Boot", new Version(0, 0, 0, 0)));
        var turn = new MethodReference("Head", mod.TypeSystem.Void, new TypeReference("EnaPort", "Paths", mod, a)); foreach (var f in fields) turn.Parameters.Add(new ParameterDefinition(f.FieldType)); turn.Parameters.Add(new ParameterDefinition(new ByReferenceType(current.FieldType)));
        var now = new MethodDefinition(old.Name, old.Attributes, old.ReturnType); var il = now.Body.GetILProcessor(); var end = il.Create(OpCodes.Ret);
        il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, active); il.Emit(OpCodes.Brfalse, end); foreach (var f in fields) { il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, f); } il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldflda, current); il.Emit(OpCodes.Call, turn); il.Append(end); now.Body.OptimizeMacros();
        old.Name += "_Original"; heads.Methods.Add(now); Console.WriteLine("heads: turned by compiled code");
    }

    // things that keep beside the player on a path looked for the nearest point twice a frame, once to ask whether it is in range and once to go there; the one answer serves both
    var along = mods.SelectMany(m => m.Types).FirstOrDefault(t => t.FullName == "JoelG.ENA4.FollowPlayerOnPath"); MethodDefinition M(string n) => along?.Methods.FirstOrDefault(m => m.Name == n);
    var update = M("Update"); var point = M("get_ClosestPointOnPath"); var player = M("get_PlayerPosition"); var inRange = M("get_InRange"); var range = along?.Fields.FirstOrDefault(f => f.Name == "updateRange");
    var far = inRange?.Body.Instructions.Select(i => i.Operand as MethodReference).FirstOrDefault(m => m?.Name == "Distance"); var trs = update?.Body.Instructions.Select(i => i.Operand as MethodReference).FirstOrDefault(m => m?.Name == "get_transform"); var set = update?.Body.Instructions.Select(i => i.Operand as MethodReference).FirstOrDefault(m => m?.Name == "set_position");
    if (point == null || player == null || range == null || far == null || trs == null || set == null || update.Body.Instructions.Count(i => i.OpCode.FlowControl == FlowControl.Call) != 4) Bad("FollowPlayerOnPath looks different");
    else
    {
        var body = update.Body; body.Instructions.Clear(); body.Variables.Clear(); body.InitLocals = true; var p = new VariableDefinition(point.ReturnType); body.Variables.Add(p); var il = body.GetILProcessor(); var go = il.Create(OpCodes.Ldarg_0); var end = il.Create(OpCodes.Ret);
        il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Call, point); il.Emit(OpCodes.Stloc, p); il.Emit(OpCodes.Ldloc, p); il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Call, player); il.Emit(OpCodes.Call, far); il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, range); il.Emit(OpCodes.Blt, go);
        il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, range); il.Emit(OpCodes.Ldc_R4, 0f); il.Emit(OpCodes.Bne_Un, end); il.Append(go); il.Emit(OpCodes.Call, trs); il.Emit(OpCodes.Ldloc, p); il.Emit(OpCodes.Callvirt, set); il.Append(end); body.OptimizeMacros(); Console.WriteLine("paths: followers of the player look for their place once a frame");
    }
}
// ---- 7 ----
if (time)
{
    var said = new List<string>(); var messages = new HashSet<string> { "Update", "LateUpdate", "FixedUpdate", "OnGUI", "OnWillRenderObject", "OnRenderObject", "OnAnimatorMove", "OnAnimatorIK", "OnTriggerStay", "OnCollisionStay", "OnPreCull", "OnPreRender", "OnPostRender", "OnEnable", "OnDisable", "Start", "Awake" };
    bool Is(TypeDefinition t, string b) { for (int i = 0; t != null && i < 40; i++) { if (t.FullName == b) return true; try { t = t.BaseType?.Resolve(); } catch (AssemblyResolutionException) { return false; } } return false; }
    foreach (var mod in mods)
    {
        AssemblyNameReference boot = null; MethodReference Call(string n) { if (boot == null && (boot = mod.AssemblyReferences.FirstOrDefault(x => x.Name == "EnaPort.Boot")) == null) mod.AssemblyReferences.Add(boot = new AssemblyNameReference("EnaPort.Boot", new Version(0, 0, 0, 0))); var r = new MethodReference(n, mod.TypeSystem.Void, new TypeReference("EnaPort", "Timer", mod, boot)); r.Parameters.Add(new ParameterDefinition(mod.TypeSystem.Int32)); return r; }
        foreach (var t in All(mod.Types).ToList())
        {
            bool script = Is(t, "UnityEngine.MonoBehaviour"), pass = Is(t, "UnityEngine.Rendering.Universal.ScriptableRenderPass") || Is(t, "UnityEngine.Rendering.Universal.ScriptableRendererFeature"), steps = t.IsNested && t.Interfaces.Any(i => i.InterfaceType.FullName == "System.Collections.IEnumerator") && t.Name.StartsWith("<");
            if (!script && !pass && !steps) continue;
            foreach (var m in t.Methods.Where(m => m.HasBody && !m.IsStatic && (script && m.Parameters.Count <= 1 && messages.Contains(m.Name) || pass && m.Name is "Execute" or "Configure" or "OnCameraSetup" or "AddRenderPasses" or "SetupRenderPasses" || steps && m.Name == "MoveNext")))
            {
                int id = said.Count; said.Add((t.DeclaringType != null ? t.DeclaringType.Name + "/" : "") + t.Name + "." + m.Name); m.Body.SimplifyMacros(); var il = m.Body.GetILProcessor(); var first = m.Body.Instructions[0];
                foreach (var i in m.Body.Instructions.Where(i => i.OpCode == OpCodes.Ret).ToList()) { i.OpCode = OpCodes.Nop; i.Operand = null; var a = il.Create(OpCodes.Ldc_I4, id); var b = il.Create(OpCodes.Call, Call("Out")); il.InsertAfter(i, a); il.InsertAfter(a, b); il.InsertAfter(b, il.Create(OpCodes.Ret)); }
                il.InsertBefore(first, il.Create(OpCodes.Ldc_I4, id)); il.InsertBefore(first, il.Create(OpCodes.Call, Call("In"))); m.Body.OptimizeMacros();
            }
        }
    }
    File.WriteAllLines(Path.Combine(dst, "timed.txt"), said); Console.WriteLine($"stopwatch around {said.Count} methods"); if (said.Count >= 4096) Bad("too many for EnaPort.Timer");
}

// ---- 1 ----
int moved = 0;
foreach (var mod in mods)
{
    foreach (var t in mod.GetTypeReferences().ToList())
    {
        if (t.DeclaringType != null || t.Scope is not AssemblyNameReference from) continue;   // nested types follow their parent
        TypeDefinition d = null; try { d = t.Resolve(); } catch (AssemblyResolutionException) { }
        if (d == null) { Bad($"{mod.Name}: {t.FullName} from {from.Name} not found"); continue; }
        var home = d.Module.Assembly.Name; if (home.Name == from.Name) continue;
        var to = mod.AssemblyReferences.FirstOrDefault(a => a.Name == home.Name);
        if (to == null) mod.AssemblyReferences.Add(to = new AssemblyNameReference(home.Name, home.Version) { PublicKeyToken = home.PublicKeyToken, Culture = home.Culture });
        t.Scope = to; moved++;
    }
    var used = mod.GetTypeReferences().Select(t => t.Scope).OfType<AssemblyNameReference>().Select(a => a.Name).ToHashSet();
    foreach (var a in mod.AssemblyReferences.Where(a => !used.Contains(a.Name) && a.Name != "EnaPort.Boot").ToList()) mod.AssemblyReferences.Remove(a);
}
Console.WriteLine($"type names redirected: {moved}");
if (errors > 0) { Console.WriteLine($"{errors} errors, nothing written"); return 1; }
foreach (var m in mods) m.Write(Path.Combine(dst, m.Assembly.Name.Name + ".dll"));

// ---- read back ----
var chk = new ByName(dst, src, args[3]);
int lost = 0, left = 0, facade = 0, wrong = 0, chains = 0;
foreach (var n in names)
{
    var m = chk.Get(n).MainModule;
    facade += m.AssemblyReferences.Count(a => a.Name is "netstandard" or "UnityEngine");
    foreach (var t in m.GetTypeReferences()) if (t.Resolve() == null) { lost++; Console.WriteLine($"LOST {n}: {t.FullName}"); }
    foreach (var r in m.GetMemberReferences()) { if (r.DeclaringType.IsArray) continue; if ((r is MethodReference q ? (object)q.Resolve() : ((FieldReference)r).Resolve()) == null) { lost++; if (lost < 20) Console.WriteLine($"LOST {n}: {r.FullName}"); } }
    foreach (var x in All(m.Types).SelectMany(t => t.Methods).Where(x => x.IsVirtual))
    {
        var r = Root(x); before.TryGetValue(Key(x), out var want); chains++;
        if ((r == x ? null : Key(r)) != want) { wrong++; if (wrong < 20) Console.WriteLine($"WRONG {Key(x)} {x.Name}: leads to {(r == x ? "nothing" : Key(r))}, was {want ?? "nothing"}"); }
    }
    left += All(m.Types).SelectMany(t => t.Methods).Count(x => x.Overrides.Any(o => o.Resolve() is { DeclaringType.IsInterface: false }));
}
Console.WriteLine($"{names.Count} DLLs written; read back: {lost} lost names, {left} class override notes, {facade} facade references, {wrong} of {chains} virtual methods lead somewhere else");
return lost + left + facade + wrong == 0 ? 0 : 1;

// One object per DLL whatever version a reference asks for (the player ignores versions too); changes are then seen across DLLs.
sealed class ByName(params string[] dirs) : IAssemblyResolver
{
    readonly Dictionary<string, AssemblyDefinition> have = new();
    public AssemblyDefinition Get(string n)
    {
        if (have.TryGetValue(n, out var a)) return a;
        var p = dirs.Select(d => Path.Combine(d, n + ".dll")).FirstOrDefault(File.Exists) ?? throw new AssemblyResolutionException(AssemblyNameReference.Parse(n));
        var r = AssemblyDefinition.ReadAssembly(p, new ReaderParameters { AssemblyResolver = this }); if (r.Name.PublicKey is { Length: > 0 } k) r.Name.PublicKeyToken = Sha1.Of(k)[12..].Reverse().ToArray();      // Cecil would ask .NET for SHA-1, which Android lacks
        return have[n] = r;
    }
    public AssemblyDefinition Resolve(AssemblyNameReference n) => Get(n.Name);
    public AssemblyDefinition Resolve(AssemblyNameReference n, ReaderParameters p) => Get(n.Name);
    public void Dispose() { foreach (var a in have.Values) a.Dispose(); }
}
