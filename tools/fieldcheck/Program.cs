// fieldcheck <game Managed folder> <our compiled assemblies folder> <assembly>...
// Lists types whose serialized fields (name, type, order) differ: such a package version would misread the game's scenes.
using Mono.Cecil;
static bool Saved(FieldDefinition f) =>
    !f.IsStatic && !f.IsInitOnly && !f.IsNotSerialized &&
    (f.IsPublic || f.CustomAttributes.Any(a => a.AttributeType.Name is "SerializeField" or "SerializeReference"));
static string Sig(TypeDefinition t) => (t.BaseType?.FullName ?? "") + " | " +
    string.Join(", ", t.Fields.Where(Saved).Select(f => f.FieldType.FullName + " " + f.Name));
static IEnumerable<TypeDefinition> All(IEnumerable<TypeDefinition> ts) => ts.SelectMany(t => new[] { t }.Concat(All(t.NestedTypes)));
static Dictionary<string, TypeDefinition> Load(string p) =>
    All(ModuleDefinition.ReadModule(p).Types).Where(t => !t.IsEnum && !t.IsInterface).ToDictionary(t => t.FullName);
int bad = 0;
foreach (var n in args.Skip(2))
{
    string g = Path.Combine(args[0], n + ".dll"), o = Path.Combine(args[1], n + ".dll");
    if (!File.Exists(g) || !File.Exists(o)) { Console.WriteLine($"{n}: MISSING ({(File.Exists(g) ? "ours" : "game")})"); bad++; continue; }
    var a = Load(g); var b = Load(o); int same = 0; var diff = new List<string>(); var gone = new List<string>();
    foreach (var (k, t) in a)
    {
        if (k.Contains('<')) continue;
        if (!b.TryGetValue(k, out var u)) { gone.Add(k); continue; }
        if (Sig(t) == Sig(u)) same++; else diff.Add($"  {k}\n    game: {Sig(t)}\n    ours: {Sig(u)}");
    }
    Console.WriteLine($"{n}: {same} same, {diff.Count} differ, {gone.Count} not in ours");
    diff.ForEach(Console.WriteLine); gone.Take(12).ToList().ForEach(x => Console.WriteLine("  gone: " + x)); bad += diff.Count + gone.Count;
}
return bad == 0 ? 0 : 1;
