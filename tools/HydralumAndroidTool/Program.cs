using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Mono.Cecil;

// Build-time helper for the Hydralum Android projects. Never touches the PC source files: rewritten
// copies go to the project's obj folder and are compiled in place of the originals.
//
//   rewrite <rules.txt> <outDir> <listFile> <rootDir>
//       For every .cs file under rootDir (bin/obj skipped) containing a rule's FIND text, writes a copy with the substitutions
//       applied to <outDir>/<path relative to rootDir>. Writes the original paths to <listFile>.orig and
//       the rewritten paths to <listFile>.new (same order) so MSBuild can swap them in the Compile list.
//       rules.txt: one rule per line, "FIND<TAB>REPLACE", literal text; '#' lines are comments.
//   strip <assembly.dll> [referenceDir...]
//       Removes every [BepInEx.BepInProcess] attribute (the PC build only loads in "Among Us.exe"). Fails when a game list
//       is made from an address: `new Il2CppReferenceArray<T>(20)` means "the list at address 20", not one of 20 long (20L).
//   coverage <malum.dll> <hydra.dll> <menu.dll> <report.txt> <left-out.txt>
//       Lists every setting the old menus' own pages change that the combined touch menu (Menu/) never does, except
//       the ones left-out.txt names.

if (args.Length >= 1 && args[0] == "rewrite") return Rewrite(args);
if (args.Length >= 2 && args[0] == "strip") return Strip(args[1], args.Skip(2).ToArray());
if (args.Length == 6 && args[0] == "coverage") return Coverage(args[1], args[2], args[3], args[4], args[5]);
Console.Error.WriteLine("usage: HydralumAndroidTool rewrite <rules> <outDir> <listFile> <rootDir> | strip <dll> [refDir...] | coverage <malum.dll> <hydra.dll> <menu.dll> <report.txt> <left-out.txt>");
return 1;

static int Rewrite(string[] args)
{
    if (args.Length != 5) { Console.Error.WriteLine("rewrite: expected <rules> <outDir> <listFile> <rootDir>"); return 1; }
    var rules = File.ReadAllLines(args[1])
        .Where(l => l.Length > 0 && !l.StartsWith("#") && l.Contains('\t'))
        .Select(l => { int i = l.IndexOf('\t'); return (find: l.Substring(0, i), replace: l.Substring(i + 1)); })
        .ToList();
    string outDir = Path.GetFullPath(args[2]);
    string listFile = args[3];
    string root = Path.GetFullPath(args[4]);

    var lines = new List<string>();
    var newLines = new List<string>();
    var used = new HashSet<string>();
    var sources = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
        .Where(p => !p.Substring(root.Length).Split('\\', '/').Any(s => s == "bin" || s == "obj"));
    foreach (string src in sources)
    {
        string full = Path.GetFullPath(src);
        string text = File.ReadAllText(full);
        string result = text;
        foreach (var (find, replace) in rules)
        {
            if (!result.Contains(find)) continue;
            result = result.Replace(find, replace);
            used.Add(find);
        }
        if (result == text) continue;

        string rel = full.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? full.Substring(root.Length).TrimStart('\\', '/') : Path.GetFileName(full);
        string dest = Path.Combine(outDir, rel);
        Directory.CreateDirectory(Path.GetDirectoryName(dest));
        // Point compiler errors back at the original file.
        File.WriteAllText(dest, $"#line 1 \"{full}\"\n" + result, new UTF8Encoding(false));
        lines.Add(full);
        newLines.Add(dest);
        Console.WriteLine($"HydralumAndroidTool: rewrote {rel}");
    }
    foreach (var (find, _) in rules.Where(r => !used.Contains(r.find)))
        Console.WriteLine($"HydralumAndroidTool: rule not used (PC code may have changed): {find}");

    File.WriteAllLines(listFile + ".orig", lines);
    File.WriteAllLines(listFile + ".new", newLines);
    return 0;
}

static int Strip(string dll, string[] refDirs)
{
    string path = Path.GetFullPath(dll);
    byte[] bytes = File.ReadAllBytes(path);
    int removed = 0;
    var resolverDirs = refDirs.Select(d => d.TrimEnd('.', '\\', '/')).Prepend(Path.GetDirectoryName(path)).ToList();
    using (var ms = new MemoryStream(bytes))
    using (var resolver = new DefaultAssemblyResolver())
    using (var asm = AssemblyDefinition.ReadAssembly(ms, new ReaderParameters { ReadSymbols = false, AssemblyResolver = resolver }))
    {
        foreach (string d in resolverDirs) resolver.AddSearchDirectory(d);
        var wrong = asm.MainModule.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody && m.Body.Instructions.Any(i =>
            i.OpCode.Code == Mono.Cecil.Cil.Code.Newobj && i.Previous?.OpCode.Code is Mono.Cecil.Cil.Code.Conv_I or Mono.Cecil.Cil.Code.Conv_U
            && i.Operand is MethodReference c && c.DeclaringType.Namespace == "Il2CppInterop.Runtime.InteropTypes.Arrays" && c.Parameters.Count == 1)).ToList();
        foreach (var m in wrong) Console.Error.WriteLine($"HydralumAndroidTool : error : {m.FullName} makes a game list from a number that is taken for an address, which crashes. Write the length as a long.");
        if (wrong.Count > 0) return 1;
        foreach (var type in asm.MainModule.GetTypes())
        {
            foreach (var a in type.CustomAttributes.Where(a => a.AttributeType.FullName == "BepInEx.BepInProcess").ToList())
            {
                type.CustomAttributes.Remove(a);
                removed++;
            }
        }
        if (removed == 0) { Console.WriteLine($"HydralumAndroidTool: no BepInProcess filter in {Path.GetFileName(path)}"); return 0; }
        using var outMs = new MemoryStream();
        asm.Write(outMs);
        File.WriteAllBytes(path, outMs.ToArray());
    }
    Console.WriteLine($"HydralumAndroidTool: removed {removed} BepInProcess filter(s) from {Path.GetFileName(path)}");
    return 0;
}

// A "setting" is a static field of Malum's CheatToggles, or a property of one of Hydra's modules
// (ModuleManager.<module>.<property>, the same for RoutineManager), written by a page of the old menus.
static int Coverage(string malumDll, string hydraDll, string menuDll, string report, string leftOutFile)
{
    static Dictionary<string, string> Settings(string dll, Func<TypeDefinition, bool> isPage)
    {
        var found = new Dictionary<string, string>();
        using var asm = AssemblyDefinition.ReadAssembly(dll);
        foreach (var type in asm.MainModule.GetTypes())
        {
            // Lambdas live in nested types: go by the outermost class.
            var page = type;
            while (page.DeclaringType != null) page = page.DeclaringType;
            if (!isPage(page)) continue;
            foreach (var method in type.Methods.Where(m => m.HasBody))
            {
                string module = null;
                foreach (var i in method.Body.Instructions)
                {
                    if (i.Operand is FieldReference f)
                    {
                        if (f.DeclaringType.FullName == "MalumMenu.CheatToggles" && i.OpCode.Name == "stsfld") found.TryAdd("Malum  " + f.Name, page.Name);
                        if (f.DeclaringType.Name is "ModuleManager" or "RoutineManager") module = f.Name;
                    }
                    else if (i.Operand is MethodReference m && module != null && m.Name.StartsWith("set_") && (m.DeclaringType.Namespace.StartsWith("HydraMenu.modules") || m.DeclaringType.Namespace.StartsWith("HydraMenu.routines")))
                        found.TryAdd($"Hydra  {module}.{m.Name.Substring(4)}", page.Name);
                }
            }
        }
        return found;
    }

    var old = Settings(malumDll, t => t.Namespace == "MalumMenu" && (t.Name.EndsWith("Tab") || t.Name.EndsWith("UI")));
    foreach (var (name, page) in Settings(hydraDll, t => t.Namespace == "HydraMenu.ui.sections")) old.TryAdd(name, page);
    foreach (string name in File.ReadAllLines(leftOutFile).Where(l => l.Contains('\t')).Select(l => l.Split('\t')[0])) old.Remove(name);
    var now = Settings(menuDll, _ => true);
    var missing = old.Where(o => !now.ContainsKey(o.Key)).OrderBy(o => o.Key.Substring(0, 5)).ThenBy(o => o.Value).ThenBy(o => o.Key).ToList();

    var lines = new List<string> { $"{old.Count - missing.Count} of {old.Count} settings are in the new menu. Missing ({missing.Count}):", "" };
    lines.AddRange(missing.Select(o => $"{o.Key,-42} {o.Value}"));
    File.WriteAllLines(report, lines);
    Console.WriteLine($"HydralumAndroidTool: the new menu has {old.Count - missing.Count} of the old menus' {old.Count} settings; the rest are listed in {Path.GetFileName(report)}");
    return 0;
}
