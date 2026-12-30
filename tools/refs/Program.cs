// refs <game Managed folder> <assembly>...: what each DLL refers to, native calls, and .override chains that HybridCLR may miss.
using Mono.Cecil;
static IEnumerable<TypeDefinition> All(IEnumerable<TypeDefinition> ts) => ts.SelectMany(t => new[] { t }.Concat(All(t.NestedTypes)));
foreach (var n in args.Skip(1))
{
    var r = new DefaultAssemblyResolver(); r.AddSearchDirectory(args[0]);
    var m = ModuleDefinition.ReadModule(Path.Combine(args[0], n + ".dll"), new ReaderParameters { AssemblyResolver = r });
    var ms = All(m.Types).SelectMany(t => t.Methods).ToList();
    var pin = ms.Where(x => x.IsPInvokeImpl && x.PInvokeInfo != null).GroupBy(x => x.PInvokeInfo.Module.Name).Select(g => $"{g.Key}:{g.Count()}");
    int ov = ms.Count(x => x.IsVirtual && x.Overrides.Any(o => { try { return o.DeclaringType.Resolve() is { IsInterface: false }; } catch { return false; } }));
    Console.WriteLine($"{n}: {All(m.Types).Count()} types, {ms.Count} methods; class overrides by note: {ov}; native: {string.Join(" ", pin)}");
    Console.WriteLine("   -> " + string.Join(" ", m.AssemblyReferences.Select(a => a.Name).Where(a => !a.StartsWith("UnityEngine."))));
}
