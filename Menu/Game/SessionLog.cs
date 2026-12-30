// Writes down what someone needs to know to find a problem in a log they didn't make: the phone, what was turned on,
// where the player was and when, why they were disconnected, and how well each match ran.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using InnerNet;
using UnityEngine;

namespace HydralumMobile;

internal static class SessionLog
{
    // The log has no times of its own.
    internal static void Write(string text) => Platform.Log.LogInfo($"[{DateTime.Now:HH:mm:ss}] {text}");

    // Where the player is, in words. Kept ready because errors can come from any thread.
    internal static string Place { get; private set; } = "starting";

    private static string kind = "starting", optionsNow = "";
    private static bool connected, failed, phoneWritten;
    private static float next;

    internal static void Tick()
    {
        if (failed) return;
        try
        {
            Count(Time.unscaledDeltaTime);
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 1f;
            Look();
        }
        catch (Exception ex)
        {
            failed = true;
            Platform.LogError($"The session log stopped: {ex}");
        }
    }

    private static void Look()
    {
        AmongUsClient client = AmongUsClient.Instance;
        bool match = ShipStatus.Instance != null, lobby = !match && LobbyBehaviour.Instance != null;
        string now = match ? MeetingHud.Instance != null ? "in a meeting" : "in a match" : lobby ? "in a lobby" : "in the main menu";
        int players = match || lobby ? PlayerControl.AllPlayerControls.Count : 0, ping = Lag.Ping;
        most = Math.Max(most, players);
        if (ping > 0) { pingSum += ping; pings++; worstPing = Math.Max(worstPing, ping); }
        Place = players > 0 ? $"{now}, {players} players{(ping > 0 ? $", ping {ping} ms" : "")}" : now;

        if (!phoneWritten && Platform.GameLoaded)
        {
            phoneWritten = true;
            Write($"{SystemInfo.deviceModel}, {SystemInfo.operatingSystem}, {SystemInfo.systemMemorySize} MB memory, {SystemInfo.processorCount} cores, {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType})");
            WriteOptions();
        }

        string part = match ? "match" : lobby ? "lobby" : "menu";
        if (part != kind)
        {
            Finish();
            kind = part;
            WriteOptions();
            string how = client != null && part != "menu" ? $", {(client.NetworkMode == NetworkModes.OnlineGame ? "online" : client.NetworkMode == NetworkModes.FreePlay ? "freeplay" : "local")}{(client.AmHost ? ", host" : "")}" : "";
            Write($"Now {now}{(match ? $" on map {ShipStatus.Instance.Type}" : "")}{(players > 0 ? $", {players} players" : "")}{how}, {Memory()}");
        }

        bool connectedNow = client != null && client.AmConnected && client.NetworkMode != NetworkModes.FreePlay;
        if (connected && !connectedNow && client != null)
            Write($"Disconnected: {client.LastDisconnectReason}{(string.IsNullOrWhiteSpace(client.LastCustomDisconnect) ? "" : $", \"{client.LastCustomDisconnect.Replace("\n", " ").Trim()}\"")}");
        connected = connectedNow;
        Slow();
    }

    // ---- how it ran ------------------------------------------------------------------------------------------

    private static double seconds, pingSum;
    private static float second, longest, slowSince = -1f, slowAgain, worst = float.MaxValue;
    private static int frames, framesNow, stutters, pings, worstPing, most, lastRate;

    private static void Count(float length)
    {
        if (length > 5f) { second = 0; framesNow = 0; return; }        // the app was in the background
        frames++;
        framesNow++;
        seconds += length;
        second += length;
        if (length > 0.1f) { stutters++; longest = Math.Max(longest, length); }
        if (second < 1f) return;
        lastRate = Mathf.RoundToInt(framesNow / second);
        if (seconds > 5) worst = Math.Min(worst, lastRate);             // the first seconds are loading
        second = 0;
        framesNow = 0;
    }

    // How the last few lobbies and matches ran, for the error report
    private static readonly List<string> ran = new();
    private static float pausedAt = -60f;

    private static string HowItRan(string start)
        => $"{start} {TimeSpan.FromSeconds(seconds):m\\:ss} with up to {most} players: {frames / seconds:0} FPS on average{(worst < float.MaxValue ? $", {worst:0} at worst" : "")} (limit {Lag.Limit:0}), "
            + $"{stutters} stutters{(stutters > 0 ? $" up to {longest * 1000:0} ms" : "")}{(pings > 0 ? $", ping {pingSum / pings:0} ms, {worstPing} at worst" : "")}, {Memory()}\n"
            + $"  Lag: {Lag.Verdict}\n  Most used per frame: {Lag.Uses}\n  Stutters by cause: {Lag.Causes}";

    internal static string Lagged()
        => string.Join("\n", ran.Append(seconds >= 1 ? HowItRan($"This {kind} so far:") : "").Where(r => r != ""));

    // The game is often swiped away after this, and then nothing would be written about the match it was in.
    internal static void Paused()
    {
        if (failed || seconds < 10 || Time.unscaledTime - pausedAt < 60f) return;
        pausedAt = Time.unscaledTime;
        try { Write(HowItRan($"The game went to the background. This {kind} so far:")); }
        catch (Exception ex) { Platform.LogError($"The session log: {ex.Message}"); }
    }

    private static void Finish()
    {
        if (seconds >= 10)
        {
            string how = HowItRan($"That {kind} took");
            Write(how);
            if (ran.Count == 6) ran.RemoveAt(0);
            ran.Add($"[{DateTime.Now:HH:mm:ss}] {how}");
        }
        Lag.Meter.Causes.Clear();
        seconds = pingSum = 0;
        longest = 0;
        worst = float.MaxValue;
        frames = stutters = pings = worstPing = most = 0;
        slowSince = -1f;
    }

    // Slow for 10 seconds: what it was doing, while it's still doing it.
    private static void Slow()
    {
        if (lastRate == 0 || lastRate >= Lag.Limit * 0.6f) { slowSince = -1f; return; }
        if (slowSince < 0f) slowSince = Time.unscaledTime;
        if (Time.unscaledTime - slowSince < 10f || Time.unscaledTime < slowAgain) return;
        slowAgain = Time.unscaledTime + 120f;
        Write($"Slow for 10 s: {lastRate} FPS (limit {Lag.Limit:0}) {Place}, menu {(MenuPlugin.Window.IsOpen ? "open" : "closed")}, {Memory()}. {Lag.Verdict} Most used per frame: {Lag.Uses}");
    }

    // The game's own share, and what the phone has left. Android closes the game when that runs out.
    private static string Memory()
    {
        int used = Number("/proc/self/status", "VmRSS:"), left = Number("/proc/meminfo", "MemAvailable:");
        return $"memory {(used > 0 ? $"{used} MB used" : "unknown")}{(left > 0 ? $", {left} MB free" : "")}";
    }

    private static int Number(string file, string name)
    {
        try
        {
            foreach (string line in File.ReadLines(file))
                if (line.StartsWith(name, StringComparison.Ordinal))
                    return int.Parse(new string(line.Where(char.IsAsciiDigit).ToArray())) / 1024;
        }
        catch { }       // some phones don't let apps read these
        return 0;
    }

    // ---- what is on ------------------------------------------------------------------------------------------

    // Only the names of what's on, never what was typed into them.
    internal static string Options()
    {
        try
        {
            var malum = typeof(global::MalumMenu.CheatToggles).GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.FieldType == typeof(bool) && (bool)f.GetValue(null)).Select(f => f.Name);
            var hydra = (global::HydraMenu.modules.ModuleManager.moduleList ?? Array.Empty<global::HydraMenu.modules.Module>()).Where(m => m.Enabled).Select(m => m.name);
            return $"  Malum: {List(malum)}\n  Hydra: {List(hydra)}";
        }
        catch (Exception ex) { return $"  (can't be read: {ex.Message})"; }
    }

    private static string List(IEnumerable<string> names)
    {
        string all = string.Join(", ", names);
        return all == "" ? "nothing" : all;
    }

    private static void WriteOptions()
    {
        string now = Options();
        if (now == optionsNow) return;
        optionsNow = now;
        Write($"Turned on:\n{now}");
    }
}
