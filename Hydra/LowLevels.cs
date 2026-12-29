// Kick Low Levels on Android. Hydra's own part waits for PlayerControl.SetLevel, which the Android game leaves out when
// someone joins, so no one was ever kicked. This looks at who is in the lobby instead, which also finds the players who were
// already in when the minimum was raised.

using System.Collections.Generic;
using HydraMenu.anticheat;
using HydraMenu.modules;
using HydraMenu.modules.host;
using UnityEngine;

namespace HydralumAndroid.Hydra;

// Who is due, from what's known about them. Doesn't touch the game.
internal sealed class LowLevelWatch
{
    internal const uint Unknown = uint.MaxValue;      // no level yet: they're still joining

    private const float Settle = 1.5f;                // their friend code comes later than their level, and the whitelist needs it
    private const float SameMinimum = 2f;             // not while the slider is still being moved
    private const float Again = 5f;                   // it takes a moment before someone who was kicked is gone

    private readonly Dictionary<int, float> known = new(), kicked = new();
    private uint minimum;
    private float minimumSince = float.MinValue;

    internal void Forget()
    {
        known.Clear();
        kicked.Clear();
        minimumSince = float.MinValue;
    }

    // `level` is how the game keeps it: one less than what's shown.
    internal static bool TooLow(uint level, uint minimum) => level != Unknown && (long)level + 1 < minimum;

    internal List<int> Due(float now, uint min, List<(int id, uint level)> here)
    {
        if (min != minimum || minimumSince == float.MinValue)
        {
            minimum = min;
            minimumSince = now;
        }

        var due = new List<int>();
        var gone = new HashSet<int>(known.Keys);
        foreach ((int id, uint level) in here)
        {
            if (level == Unknown) continue;
            gone.Remove(id);
            if (!known.TryGetValue(id, out float since)) known[id] = since = now;
            if (!TooLow(level, min) || now - since < Settle || now - minimumSince < SameMinimum) continue;
            if (kicked.TryGetValue(id, out float at) && now - at < Again) continue;
            kicked[id] = now;
            due.Add(id);
        }
        foreach (int id in gone) { known.Remove(id); kicked.Remove(id); }
        return due;
    }
}

internal static class LowLevels
{
    private static readonly LowLevelWatch watch = new();
    private static readonly List<(int, uint)> here = new();
    private static float next;
    private static bool watching;
    private static string lastError;

    internal static void Tick()
    {
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + 0.5f;
        try { Look(); }
        catch (System.Exception ex)
        {
            if (ex.Message == lastError) return;      // once
            lastError = ex.Message;
            AndroidBoot.Log.LogError($"Kick Low Levels: {ex}");
        }
    }

    private static void Look()
    {
        BlockLowLevels block = ModuleManager.blockLowLevels;
        AmongUsClient game = AmongUsClient.Instance;
        if (!block.Enabled || game == null || !game.AmHost || LobbyBehaviour.Instance == null)
        {
            if (watching) watch.Forget();
            watching = false;
            return;
        }
        watching = true;

        here.Clear();
        foreach (PlayerControl p in PlayerControl.AllPlayerControls)
            // AmOwner is also true for our dummies: kicking one would kick us
            if (p != null && !p.AmOwner && p.Data != null && !p.Data.Disconnected && game.GetClient(p.OwnerId) != null) here.Add((p.OwnerId, p.Data.PlayerLevel));

        List<int> due = watch.Due(Time.unscaledTime, block.MinLevel, here);
        if (due.Count == 0) return;
        foreach (PlayerControl p in PlayerControl.AllPlayerControls.ToArray())
        {
            if (p == null || p.Data == null || !due.Remove(p.OwnerId)) continue;
            if (Whitelist.IsWhitelisted(p) || BlockLowLevels.LetIn(p)) continue;
            BlockLowLevels.KickPlayer(p, p.Data.PlayerLevel);
        }
    }
}
