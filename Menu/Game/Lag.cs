// Settings > Lag. Stutters are always written down. While Find Lag is on, the things Hydra and Malum do every frame are
// timed too; the first time, that's set up one at a time so it doesn't make lag of its own.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using HydraMain = HydraMenu.Hydra;
using M = MalumMenu;

namespace HydralumMobile;

internal static class Lag
{
    internal static readonly LagMeter Meter = new();
    private static readonly LagMeter.Part menu = Meter.Add("This menu", false);
    private static readonly Dictionary<MethodBase, LagMeter.Part> parts = new();
    private static readonly Harmony harmony = new("com.newtabgames.hydralum.androidmenu.lag");
    private static Queue<(string name, bool canTurnOff, MethodBase method)> toTime;
    private static bool on;

    internal static bool GettingReady => on && (toTime == null || toTime.Count > 0);

    internal static bool On
    {
        get => on;
        set
        {
            if (on == value) return;
            if (!value) Platform.LogInfo("Find Lag:\n" + Report());
            on = value;
            if (value) Meter.Clear();
        }
    }

    // ---- every frame -----------------------------------------------------------------------------------------

    private static int scene;
    private static bool ship, lobby;
    private static float loadedAt = -10f;

    private static bool failed;

    internal static void Frame(float length, double cleaning, double compiling)
    {
        if (failed) return;
        try { Look(length, cleaning, compiling); }
        catch (Exception ex)
        {
            failed = true;
            on = false;
            Platform.LogError($"The Lag page stopped: {ex}");
        }
    }

    private static void Look(float length, double cleaning, double compiling)
    {
        int nowScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
        bool nowShip = ShipStatus.Instance != null, nowLobby = LobbyBehaviour.Instance != null;
        if (nowScene != scene || nowShip != ship || nowLobby != lobby) loadedAt = Time.unscaledTime;
        (scene, ship, lobby) = (nowScene, nowShip, nowLobby);
        Meter.Frame(length, Time.unscaledTime, Time.unscaledTime - loadedAt < 1.5f, cleaning, compiling);
        if (on) TimeNext();
        if (on) Meter.Begin(menu);
    }

    internal static void MenuDone()
    {
        if (on) Meter.End();
    }

    // ---- what is timed ---------------------------------------------------------------------------------------

    private static void TimeNext()
    {
        toTime ??= new(Everything());
        if (toTime.Count == 0) return;
        var (name, canTurnOff, method) = toTime.Dequeue();
        try
        {
            parts[method] = Meter.Parts.Find(p => p.Name == name) ?? Meter.Add(name, canTurnOff);
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(Lag), nameof(Before)) { priority = Priority.First }, finalizer: new HarmonyMethod(typeof(Lag), nameof(After)));
        }
        catch (Exception ex) { Platform.LogError($"Find Lag can't time {name}: {ex.Message}"); }
        if (toTime.Count == 0) Meter.Clear();
    }

    private static void Before(MethodBase __originalMethod, out bool __state)
    {
        __state = on && parts.TryGetValue(__originalMethod, out LagMeter.Part part) && Started(part);
    }

    private static bool Started(LagMeter.Part part)
    {
        Meter.Begin(part);
        return true;
    }

    private static void After(bool __state)
    {
        if (__state) Meter.End();
    }

    // By the names their options have in the menu, so they can be found and turned off.
    private static IEnumerable<(string, bool, MethodBase)> Everything()
    {
        var found = new List<(string, bool, MethodBase)>();
        void Time(string name, bool canTurnOff, Type type, params string[] methods)
        {
            foreach (string method in methods)
            {
                MethodBase target = type == null ? null : AccessTools.Method(type, method);
                if (target == null || target.IsAbstract) Platform.LogError($"Find Lag: {type?.Name}.{method} isn't there");
                else if (found.All(f => f.Item3 != target)) found.Add((name, canTurnOff, target));
            }
        }

        Time("See Player Info, Roles and name tags", true, typeof(M.MalumESP), nameof(M.MalumESP.PlayerNametags));
        Time("See Ghosts", true, typeof(M.MalumESP), nameof(M.MalumESP.SeeGhostsCheat));
        Time("See Vanished Phantoms", true, typeof(M.MalumESP), nameof(M.MalumESP.SeeVanishedPhantomsCheat));
        Time("Vent ESP", true, typeof(M.MalumESP), nameof(M.MalumESP.VentESPCheat));
        Time("Tracers", true, typeof(M.TracersHandler), nameof(M.TracersHandler.DrawPlayerTracer), nameof(M.TracersHandler.DrawBodyTracer));
        Time("Vision Range", true, typeof(M.VisionRangeEsp), nameof(M.VisionRangeEsp.Update));
        Time("Radar", true, typeof(M.RadarUI), nameof(M.RadarUI.DrawGui));
        Time("Match Replay", true, typeof(M.ReplayUI), nameof(M.ReplayUI.Update), nameof(M.ReplayUI.DrawGui));
        Time("Votekick", true, typeof(M.VotekickHandler), nameof(M.VotekickHandler.Tick));
        Time("Disco", true, typeof(M.MalumDisco), nameof(M.MalumDisco.Tick));
        Time("Level tools", true, typeof(M.MalumLevelStrobe), nameof(M.MalumLevelStrobe.Tick));
        Time("Level tools", true, typeof(M.MalumLevelLoop), nameof(M.MalumLevelLoop.Tick));
        Time("Invisibility", true, typeof(M.MalumInvisibility), nameof(M.MalumInvisibility.Tick));
        Time("Chat Sender", true, typeof(M.ChatSender), nameof(M.ChatSender.Tick));
        foreach (var routine in HydraMain.routines.routineList) Time(routine.name, true, routine.GetType(), "Run");

        Time("Minimap", false, typeof(M.MinimapHandler), nameof(M.MinimapHandler.TrackPositions));
        Time("Sabotages", false, typeof(M.MalumSabotageCheats), nameof(M.MalumSabotageCheats.Process));
        Time("Malum, other", false, typeof(M.HudManager_Update), nameof(M.HudManager_Update.Postfix));
        Time("Malum, other", false, typeof(M.PlayerPhysics_LateUpdate), nameof(M.PlayerPhysics_LateUpdate.Postfix));
        Time("Malum, other", false, typeof(M.ShipStatus_FixedUpdate), nameof(M.ShipStatus_FixedUpdate.Postfix));
        Time("Malum's windows", false, typeof(M.MenuUI), "Update", nameof(M.MenuUI.OnGUI));
        Time("Anticheat", false, typeof(HydraMenu.anticheat.BlacklistEsp), "Update");
        Time("Anticheat", false, typeof(HydraMenu.anticheat.RejectedVanishEsp), "Update");
        Time("Hydra, other", false, HydraMain.routines.GetType(), "Update");
        Time("Hydra's windows", false, HydraMain.mainUI.GetType(), "Update", "OnGUI");
        Time("Hydra's windows", false, HydraMain.notifications.GetType(), "Update", "OnGUI");
        return found;
    }

    // ---- for the page ----------------------------------------------------------------------------------------

    private static float ScreenRate => RefreshRate.Now > 0f ? RefreshRate.Now : 60f;

    internal static float Limit => Application.targetFrameRate > 0 ? Mathf.Min(Application.targetFrameRate, ScreenRate) : ScreenRate;

    // With Unlock FPS on. The game sets 30 itself on every phone.
    private static float Possible => M.CheatToggles.unlockFps ? 0f : Mathf.Min(M.FpsUnlocker.TargetFps, ScreenRate);

    internal static string Verdict => Meter.Verdict(on, Limit, Ping, Time.unscaledTime, Possible);

    internal static int Ping
        => AmongUsClient.Instance != null && AmongUsClient.Instance.AmConnected && AmongUsClient.Instance.NetworkMode == NetworkModes.OnlineGame ? AmongUsClient.Instance.Ping : 0;

    internal static string Report()
        => $"{HydralumAndroidBrand.Name} v{HydralumAndroidBrand.Version}\n{Meter.Speed(Limit, Ping)}\n\n{Verdict}\n\nPer frame:\n{(on ? Meter.Uses() : "Find Lag was off.")}\n\nStutters:\n{Meter.StutterList(Time.unscaledTime)}";
}
