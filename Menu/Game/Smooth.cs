// Keeps the game smooth: old windows nobody can see don't get drawn, the menu's code is made ready before it's needed,
// and frames that took long are written to the log with what they were spent on.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime;
using System.Runtime.CompilerServices;
using UnityEngine;
using HydraMain = HydraMenu.Hydra;
using MalumRoot = MalumMenu.MalumMenu;

namespace HydralumMobile;

internal static class Smooth
{
    private static bool failed;

    // Unity draws each of these several times a frame, also the ones that then find out they're closed. Malum does the
    // same for its small windows (PopupWindows).
    internal static void Tick(bool updateNeeded)
    {
        if (failed) return;
        try
        {
            bool malum = global::MalumMenu.MenuUI.isGUIActive, hydra = HydraMain.mainUI != null && HydraMain.mainUI.visible;
            Set(HydraMain.notifications, HydraMain.notifications.notifications.Count > 0);
            Layout(HydraMain.mainUI, hydra || malum || updateNeeded);       // both, so switching between them is ready at once
            Layout(MalumRoot.menuUI, malum || hydra || updateNeeded);
        }
        catch (Exception ex)
        {
            failed = true;
            Platform.LogError($"Old windows keep drawing: {ex}");
        }
    }

    private static readonly Dictionary<IntPtr, bool> on = new(), layout = new();

    private static void Set(MonoBehaviour window, bool want)
    {
        if (window is null || (on.TryGetValue(window.Pointer, out bool now) && now == want)) return;
        if (window == null) return;
        window.enabled = want;
        on[window.Pointer] = want;
    }

    // Only the big old windows need Unity's extra layout round.
    private static void Layout(MonoBehaviour window, bool want)
    {
        if (window is null || (layout.TryGetValue(window.Pointer, out bool now) && now == want)) return;
        if (window == null) return;
        window.useGUILayout = want;
        layout[window.Pointer] = want;
    }

    // ---- code that's ready before it's needed ----------------------------------------------------------------

    private static List<MethodBase> toPrepare;
    private static int prepared;
    private static readonly Stopwatch watch = new();

    // The first use of anything has to be compiled first, which made opening the menu for the first time slow. This does
    // it a little at a time on the main menu.
    internal static bool Preparing => toPrepare == null || prepared < toPrepare.Count;

    internal static void Prepare()
    {
        toPrepare ??= Methods();
        watch.Restart();
        while (prepared < toPrepare.Count && watch.Elapsed.TotalMilliseconds < 2.0)
        {
            try { RuntimeHelpers.PrepareMethod(toPrepare[prepared].MethodHandle); }
            catch { }       // it's then compiled when it's used, as before
            prepared++;
        }
        if (prepared == toPrepare.Count) Platform.Log.LogInfo($"The menu is ready to open ({prepared} parts)");
    }

    private static List<MethodBase> Methods()
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        Type[] types;
        try { types = typeof(Smooth).Assembly.GetTypes(); }
        catch (ReflectionTypeLoadException ex) { types = ex.Types; }
        var found = new List<MethodBase>();
        foreach (Type type in types)
        {
            if (type == null || type.ContainsGenericParameters || type.Namespace != typeof(Smooth).Namespace || type == typeof(MenuDriver)) continue;
            try { found.AddRange(type.GetMethods(all).Cast<MethodBase>().Concat(type.GetConstructors(all & ~BindingFlags.Static)).Where(m => !m.IsAbstract && !m.ContainsGenericParameters)); }
            catch { }
        }
        return found;
    }

    // How long the tabs may be made this frame, in milliseconds. A little more every frame that was in time, and at once
    // the least again after one that wasn't. The rest of the frame is the game's.
    internal const float LeastTime = 4f;
    private const float Share = 0.4f;

    internal static float TabTime(float before, float frame, float limit)
    {
        if (limit <= 0f) return LeastTime;
        float usual = 1000f / limit;
        return frame * 1000f > usual * 1.2f ? LeastTime : Math.Clamp(before + 0.5f, LeastTime, Math.Max(LeastTime, usual * Share));
    }

    // ---- long frames -----------------------------------------------------------------------------------------

    private const float Long = 0.1f;
    private static TimeSpan cleaning, compiling, lastMenu;
    private static int cleanings, written;
    private static float nextWrite;
    private static readonly Stopwatch own = new();

    internal static void FrameStart()
    {
        own.Restart();
        TimeSpan cleanedFor = GC.GetTotalPauseDuration(), compiledFor = JitInfo.GetCompilationTime(true);
        int count = GC.CollectionCount(0);
        float frame = Time.unscaledDeltaTime;
        if ((frame > Long || lastMenu.TotalMilliseconds > 50) && frame < 5f && written < 150 && Time.unscaledTime >= nextWrite && Time.frameCount > 5)
        {
            written++;
            nextWrite = Time.unscaledTime + 1f;
            SessionLog.Write($"Long frame: {frame * 1000:0} ms (cleaning up memory {(cleanedFor - cleaning).TotalMilliseconds:0} ms in {count - cleanings}, "
                + $"first use of code {(compiledFor - compiling).TotalMilliseconds:0} ms, this menu {lastMenu.TotalMilliseconds:0} ms, menu {(MenuPlugin.Window.IsOpen ? "open" : "closed")}, "
                + $"most used: {Lag.Meter.Heaviest()}, {SessionLog.Place})");
        }
        Lag.Frame(frame, (cleanedFor - cleaning).TotalMilliseconds, (compiledFor - compiling).TotalMilliseconds);
        cleaning = cleanedFor;
        compiling = compiledFor;
        cleanings = count;
    }

    internal static void FrameEnd()
    {
        Lag.MenuDone();
        lastMenu = own.Elapsed;
    }
}
