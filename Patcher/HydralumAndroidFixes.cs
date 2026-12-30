// HydralumAndroidFixes: a BepInEx preloader patcher (goes in BepInEx/patchers) that makes BepInEx Fusion
// work under x86-64 emulators that run ARM apps through a translator (MuMu's "houdini", libndk_translation).
//
// Problem: Il2CppInterop finds the game by looking for "libil2cpp.so" in Process.Modules. .NET builds
// that list from /proc/self/maps but only keeps file mappings that are executable. Under a translator the
// ARM code is never executed natively, so libil2cpp.so is mapped read-only and is left out of the list,
// InjectorHelpers' static constructor throws, and the chainloader never loads any plugin.
//
// Fix: a Harmony postfix on Process.Modules adds libil2cpp.so (and libunity.so) from /proc/self/maps
// when the list is missing them. On a real ARM phone the list already has them and nothing changes.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using BepInEx.Preloader.Core.Patching;
using HarmonyLib;

namespace HydralumAndroidFixes;

[PatcherPluginInfo("hydralum.android.fixes", "HydralumAndroidFixes", "1.1.5")]
public class HydralumAndroidFixesPatcher : BasePatcher
{
    internal static ManualLogSource Logger;

    public override void Initialize()
    {
        Logger = Log;
        StartLog.Begin(Log);
        PlainNumbers.Use();
        WritableHome.Ensure(Log);
        MonoModPlatform.Install(Log);
        try
        {
            var harmony = new Harmony("hydralum.android.fixes");
            MethodInfo getter = AccessTools.PropertyGetter(typeof(Process), nameof(Process.Modules));
            harmony.Patch(getter, postfix: new HarmonyMethod(typeof(ModuleListFix), nameof(ModuleListFix.Postfix)));
            Log.LogInfo("Process.Modules fix installed (adds libil2cpp.so when an ARM translator hides it)");

            // Log what the plain list contains right now, for diagnosis.
            var modules = Process.GetCurrentProcess().Modules.OfType<ProcessModule>().Select(m => m.ModuleName).ToList();
            Log.LogInfo($"Process.Modules has {modules.Count} entries; libil2cpp.so present: {modules.Contains("libil2cpp.so")}");
        }
        catch (Exception ex)
        {
            Log.LogError($"Could not install Process.Modules fix: {ex}");
        }
    }
}

// Some phone languages write 5.6 with a different sign in the middle (Arabic, German), which the menu's fonts may not
// have. Numbers always look the same in the menus instead. Dates keep the phone's style; the game isn't affected.
internal static class PlainNumbers
{
    internal static void Use()
    {
        var culture = (CultureInfo)CultureInfo.CurrentCulture.Clone();
        culture.NumberFormat = (NumberFormatInfo)CultureInfo.InvariantCulture.NumberFormat.Clone();
        CultureInfo.CurrentCulture = CultureInfo.DefaultThreadCurrentCulture = culture;
    }
}

// Under an ARM translator (MuMu's houdini) every ARM library is mapped without the executable bit, because
// the host never runs those bytes directly (mprotect is accepted but the host mapping stays r--). Both
// .NET's Process.Modules and MonoMod's own /proc/self/maps parser only list executable mappings, so
// MonoMod (Harmony) can't find libclrjit.so and Il2CppInterop can't find libil2cpp.so.
// Fix for MonoMod: before anything uses Harmony, install MonoMod's platform triple ourselves, with a system
// layer whose module list doesn't require the executable bit (TranslatorSystem). A real ARM phone keeps the normal one.
internal static class TranslatedModules
{
    internal static bool IsTranslated()
    {
        var jit = Maps.Regions().Where(m => System.IO.Path.GetFileName(m.path) == "libclrjit.so").ToList();
        return jit.Count > 0 && !jit.Any(m => m.perms.Contains('x'));
    }
}

// The same steps as MonoMod's own PlatformTriple.CreateCurrent, with our two changes. If this fails, MonoMod does it itself.
internal static class MonoModPlatform
{
    internal static void Install(ManualLogSource log)
    {
        try
        {
            bool translated = TranslatedModules.IsTranslated();
            var inner = MonoMod.Core.Platforms.PlatformTriple.CreateCurrentSystem();
            MonoMod.Core.Platforms.ISystem system = translated ? new TranslatorSystem(inner) : inner;
            var arch = MonoMod.Core.Platforms.PlatformTriple.CreateCurrentArchitecture(system);
            HelperFile.Make(inner, arch, log);
            var runtime = MonoMod.Core.Platforms.PlatformTriple.CreateCurrentRuntime(system, arch);
            var triple = new MonoMod.Core.Platforms.PlatformTriple(arch, system, runtime);
            MonoMod.Core.Platforms.PlatformTriple.SetPlatformTriple(triple);
            log?.LogInfo($"Installed MonoMod platform ({arch.GetType().Name}, {inner.GetType().Name}, {runtime.GetType().Name})"
                + (translated ? " with a module list that ignores the executable bit: ARM translator detected" : ""));
        }
        catch (Exception ex)
        {
            log?.LogError($"Could not install MonoMod platform: {ex}");
        }
    }
}

// MonoMod writes a small library to a file and loads it, once per start. It closes that file twice (PosixNativeLibraryDrop:
// the FileStream already did). When another thread opens something in between, the second close takes that one's number,
// and Android stops the game: "fdsan: attempted to close file descriptor". So it's made here, before MonoMod needs it.
internal static class HelperFile
{
    internal static bool Make(MonoMod.Core.Platforms.ISystem system, MonoMod.Core.Platforms.IArchitecture arch, ManualLogSource log)
    {
        string file = null;
        try
        {
            const BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            Type type = system.GetType();
            FieldInfo kept = type.GetField("lazyNativeExceptionHelper", any) ?? throw new MissingFieldException(type.Name, "lazyNativeExceptionHelper");
            MethodInfo load = type.GetNestedType("ClearCacheExHelper", any)?.GetMethod("CreateHelper", any) ?? throw new MissingMethodException(type.Name, "CreateHelper");

            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ".cache");
            Directory.CreateDirectory(folder);
            file = Path.Combine(folder, $"mm-exhelper.so.{Guid.NewGuid():N}");
            using (Stream from = type.Assembly.GetManifestResourceStream("exhelper_android_arm64.so") ?? throw new FileNotFoundException("exhelper_android_arm64.so"))
            using (var to = new FileStream(file, FileMode.CreateNew, FileAccess.Write))
                from.CopyTo(to);

            kept.SetValue(system, load.Invoke(null, new object[] { arch, file, true }));    // true: deletes the file once it's loaded
            log?.LogInfo("MonoMod helper loaded");
            return true;
        }
        catch (Exception ex)
        {
            try { if (file != null) File.Delete(file); } catch { }
            log?.LogWarning($"Could not make MonoMod's helper, so it makes its own: {(ex as TargetInvocationException)?.InnerException ?? ex}");
            return false;
        }
    }
}

internal sealed class TranslatorSystem : MonoMod.Core.Platforms.ISystem,
    MonoMod.Core.Utils.IInitialize<MonoMod.Core.Platforms.ISystem>,
    MonoMod.Core.Utils.IInitialize<MonoMod.Core.Platforms.IArchitecture>,
    MonoMod.Core.Utils.IInitialize<MonoMod.Core.Platforms.IRuntime>,
    MonoMod.Core.Utils.IInitialize<MonoMod.Core.Platforms.PlatformTriple>,
    MonoMod.Core.Utils.IInitialize
{
    private readonly MonoMod.Core.Platforms.ISystem inner;
    public TranslatorSystem(MonoMod.Core.Platforms.ISystem inner) => this.inner = inner;

    // PlatformTriple hands these to the system it was given; pass them on to the real one.
    void MonoMod.Core.Utils.IInitialize<MonoMod.Core.Platforms.ISystem>.Initialize(MonoMod.Core.Platforms.ISystem value)
        => (inner as MonoMod.Core.Utils.IInitialize<MonoMod.Core.Platforms.ISystem>)?.Initialize(value);
    void MonoMod.Core.Utils.IInitialize<MonoMod.Core.Platforms.IArchitecture>.Initialize(MonoMod.Core.Platforms.IArchitecture value)
        => (inner as MonoMod.Core.Utils.IInitialize<MonoMod.Core.Platforms.IArchitecture>)?.Initialize(value);
    void MonoMod.Core.Utils.IInitialize<MonoMod.Core.Platforms.IRuntime>.Initialize(MonoMod.Core.Platforms.IRuntime value)
        => (inner as MonoMod.Core.Utils.IInitialize<MonoMod.Core.Platforms.IRuntime>)?.Initialize(value);
    void MonoMod.Core.Utils.IInitialize<MonoMod.Core.Platforms.PlatformTriple>.Initialize(MonoMod.Core.Platforms.PlatformTriple value)
        => (inner as MonoMod.Core.Utils.IInitialize<MonoMod.Core.Platforms.PlatformTriple>)?.Initialize(value);
    void MonoMod.Core.Utils.IInitialize.Initialize()
        => (inner as MonoMod.Core.Utils.IInitialize)?.Initialize();

    public MonoMod.Utils.OSKind Target => inner.Target;
    public MonoMod.Core.Platforms.SystemFeature Features => inner.Features;
    public MonoMod.Core.Platforms.Abi? DefaultAbi => inner.DefaultAbi;
    public MonoMod.Core.Platforms.IMemoryAllocator MemoryAllocator => inner.MemoryAllocator;
    public MonoMod.Core.Platforms.INativeExceptionHelper NativeExceptionHelper => inner.NativeExceptionHelper;

    public IEnumerable<MonoMod.Core.Platforms.LoadedModule> EnumerateLoadedModules()
    {
        foreach (var m in Maps.Modules())
            yield return new MonoMod.Core.Platforms.LoadedModule((ulong)m.start, m.path, (ulong)(m.end - m.start));
    }

    public IEnumerable<string> EnumerateLoadedModuleFiles()
    {
        foreach (var m in Maps.Modules()) yield return m.path;
    }

    public nint GetSizeOfReadableMemory(nint start, nint guess) => inner.GetSizeOfReadableMemory(start, guess);
    public void PatchData(MonoMod.Core.Platforms.PatchTargetKind targetKind, nint patchTarget, ReadOnlySpan<byte> data, Span<byte> backup)
        => inner.PatchData(targetKind, patchTarget, data, backup);
    public void FlushInstructionCache(nint address, nuint size) => inner.FlushInstructionCache(address, size);
    public nint GetNativeJitHookConfig(int runtimeMajMin) => inner.GetNativeJitHookConfig(runtimeMajMin);
}

internal static class Maps
{
    internal static IEnumerable<(long start, long end, string perms, string path)> Regions()
    {
        foreach (string line in File.ReadAllLines("/proc/self/maps"))
        {
            string[] parts = line.Split((char[])null, 6, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 6 || !parts[5].StartsWith("/")) continue;
            string[] addr = parts[0].Split('-');
            yield return (Convert.ToInt64(addr[0], 16), Convert.ToInt64(addr[1], 16), parts[1], parts[5].Trim());
        }
    }

    // Contiguous mappings of the same file merged into one module, like the .NET/MonoMod parsers, but
    // without requiring an executable mapping.
    internal static List<(long start, long end, string path)> Modules()
    {
        var result = new List<(long start, long end, string path)>();
        foreach (var r in Regions())
        {
            if (r.path.EndsWith(" (deleted)")) continue;
            int last = result.Count - 1;
            if (last >= 0 && result[last].path == r.path && result[last].end == r.start)
                result[last] = (result[last].start, r.end, r.path);
            else
                result.Add((r.start, r.end, r.path));
        }
        return result;
    }
}

// MonoMod (the engine under Harmony) creates "<LocalApplicationData>/.cache" the first time anything is
// patched. On Android .NET resolves LocalApplicationData from HOME, which is "/data" for app processes, and
// apps can't write there, so every Harmony patch fails. Point HOME at a folder inside the app's own storage.
internal static class WritableHome
{
    internal static void Ensure(ManualLogSource log)
    {
        try
        {
            string probe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ".cache");
            if (CanCreate(probe)) return;

            string tmp = Path.GetTempPath().TrimEnd('/');
            string home = Path.Combine(string.IsNullOrEmpty(tmp) ? "/data/local/tmp" : tmp, "hydralum-home");
            Directory.CreateDirectory(home);
            Environment.SetEnvironmentVariable("HOME", home);
            ClearFolderCache();
            log?.LogInfo($"HOME was not writable ({probe}); set HOME={home} so Harmony/MonoMod can start");
        }
        catch (Exception ex)
        {
            log?.LogError($"Could not set a writable HOME: {ex.Message}");
        }
    }

    // .NET caches special folders after the first lookup (Environment.s_specialFolders), so the probe above
    // already stored "/data". Clear the cache so the next lookup reads the new HOME.
    internal static void ClearFolderCache()
    {
        FieldInfo f = typeof(Environment).GetField("s_specialFolders", BindingFlags.Static | BindingFlags.NonPublic);
        if (f?.GetValue(null) is System.Collections.IDictionary cache)
            lock (cache) cache.Clear();
    }

    private static bool CanCreate(string dir)
    {
        try { Directory.CreateDirectory(dir); return true; }
        catch { return false; }
    }
}

internal static class ModuleListFix
{
    private static readonly string[] Wanted = { "libil2cpp.so", "libunity.so" };
    private static readonly ConstructorInfo ModuleCtor =
        typeof(ProcessModule).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, new[] { typeof(string), typeof(string) }, null);
    private static bool logged;

    [ThreadStatic] private static bool busy;

    internal static void Postfix(Process __instance, ref ProcessModuleCollection __result)
    {
        if (busy || __result == null) return;
        busy = true;
        try
        {
            if (__instance.Id != Environment.ProcessId) return;

            var present = new HashSet<string>(__result.OfType<ProcessModule>().Select(m => m.ModuleName));
            var missing = Wanted.Where(w => !present.Contains(w)).ToList();
            if (missing.Count == 0) return;

            var extra = new List<ProcessModule>();
            foreach (var (path, start, end) in ReadMappedFiles())
            {
                string name = Path.GetFileName(path);
                if (!missing.Contains(name)) continue;
                ProcessModule m = Create(path, name, start, end);
                if (m != null) extra.Add(m);
            }
            if (extra.Count == 0) return;

            __result = new ProcessModuleCollection(__result.OfType<ProcessModule>().Concat(extra).ToArray());
            if (!logged)
            {
                logged = true;
                foreach (var m in extra)
                    HydralumAndroidFixesPatcher.Logger?.LogInfo($"Added hidden module {m.FileName} base 0x{m.BaseAddress.ToInt64():X} size 0x{m.ModuleMemorySize:X}");
            }
        }
        catch (Exception ex)
        {
            HydralumAndroidFixesPatcher.Logger?.LogError($"Process.Modules fix failed: {ex.Message}");
        }
        finally
        {
            busy = false;
        }
    }

    private static ProcessModule Create(string path, string name, long start, long end)
    {
        if (ModuleCtor == null) return null;
        var m = (ProcessModule)ModuleCtor.Invoke(new object[] { path, name });
        Set(m, nameof(ProcessModule.BaseAddress), new IntPtr(start));
        Set(m, nameof(ProcessModule.ModuleMemorySize), (int)Math.Min(int.MaxValue, end - start));
        return m;
    }

    private static void Set(ProcessModule m, string prop, object value)
    {
        PropertyInfo p = typeof(ProcessModule).GetProperty(prop);
        MethodInfo setter = p?.GetSetMethod(true);
        if (setter != null) { setter.Invoke(m, new[] { value }); return; }
        FieldInfo f = typeof(ProcessModule).GetField($"<{prop}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
        f?.SetValue(m, value);
    }

    // Every file mapped into this process: path -> [lowest start, highest end), keeping the order of first
    // appearance (the last one in the list wins in Il2CppInterop, like the original enumeration).
    private static IEnumerable<(string path, long start, long end)> ReadMappedFiles()
    {
        var ranges = new Dictionary<string, (long start, long end)>();
        var order = new List<string>();
        foreach (string line in File.ReadLines("/proc/self/maps"))
        {
            // address perms offset dev inode path
            string[] parts = line.Split((char[])null, 6, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 6 || !parts[5].StartsWith("/")) continue;
            string path = parts[5].Trim();
            if (path.EndsWith(" (deleted)")) continue;
            string[] addr = parts[0].Split('-');
            long s = Convert.ToInt64(addr[0], 16), e = Convert.ToInt64(addr[1], 16);
            if (ranges.TryGetValue(path, out var r)) ranges[path] = (Math.Min(r.start, s), Math.Max(r.end, e));
            else { ranges[path] = (s, e); order.Add(path); }
        }
        foreach (string p in order) yield return (p, ranges[p].start, ranges[p].end);
    }
}
