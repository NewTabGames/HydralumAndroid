// Role Assign on Android. Malum's own part hooks LogicRoleSelectionNormal.AssignRolesFromList, which the Android game calls
// with nothing (or junk) for `this`, because that function never uses it. The hook then lost the whole call: plain crewmates
// got no role and everyone stayed on a black screen. That hook is blocked (Shared/AndroidRuntime.cs), and the picked roles
// are put in here instead: what the game gives out is held back until it's done, changed, and then sent.

using System;
using System.Collections.Generic;
using System.Linq;
using AmongUs.GameOptions;
using HarmonyLib;
using MalumMenu;

namespace HydralumAndroid.Malum;

// Which role everyone ends up with. Doesn't touch the game.
internal static class RoleSwap
{
    // `given`: what the game chose, changed in place. The same roles are dealt again: picked players take theirs out first, and
    // everyone else keeps their own if it's still there. So there are as many impostors as the game wanted, unless more than
    // that were picked.
    internal static int Apply(List<(byte Id, int Role)> given, IReadOnlyDictionary<byte, int> picks, Func<int, bool> impostor, Random random)
    {
        List<int> left = given.Select(g => g.Role).ToList();
        List<int> wanted = given.Where(g => picks.ContainsKey(g.Id)).Select(g => picks[g.Id]).ToList();
        wanted.RemoveAll(role => left.Remove(role));
        wanted.RemoveAll(role => Take(left, r => impostor(r) == impostor(role), random));
        foreach (int _ in wanted) Take(left, r => true, random);

        int changed = 0;
        var without = new List<int>();
        for (int i = 0; i < given.Count; i++)
        {
            (byte id, int had) = given[i];
            if (picks.TryGetValue(id, out int role))
            {
                if (role != had) changed++;
                given[i] = (id, role);
            }
            else if (!left.Remove(had)) without.Add(i);
        }
        foreach (int i in without)
        {
            int at = random.Next(left.Count);
            given[i] = (given[i].Id, left[at]);
            left.RemoveAt(at);
        }
        return changed;
    }

    private static bool Take(List<int> from, Func<int, bool> fits, Random random)
    {
        List<int> all = Enumerable.Range(0, from.Count).Where(i => fits(from[i])).ToList();
        if (all.Count > 0) from.RemoveAt(all[random.Next(all.Count)]);
        return all.Count > 0;
    }
}

internal static class RolePicks
{
    private static readonly Random random = new();
    private static readonly List<(PlayerControl Player, RoleTypes Role, bool Override)> held = new();
    private static bool choosing;

    internal static void Begin()
    {
        held.Clear();
        choosing = Utils.isHost;
    }

    // True: the game sends it as usual.
    internal static bool Give(PlayerControl player, RoleTypes role, bool canOverride)
    {
        if (!choosing || player == null) return true;
        held.Add((player, role, canOverride));
        return false;
    }

    internal static void End()
    {
        if (!choosing) return;
        choosing = false;
        List<RoleTypes> roles = held.Select(h => h.Role).ToList();
        try { if (!Utils.isHideNSeek) Change(roles); }      // Hide and Seek has its own part, which works
        catch (Exception ex) { AndroidBoot.Log.LogError($"Role Assign: {ex}"); }

        for (int i = 0; i < held.Count; i++) Send(held[i].Player, roles[i], held[i].Override);
        try { Forgotten(); }
        catch (Exception ex) { AndroidBoot.Log.LogError($"Role Assign: {ex}"); }
        held.Clear();
    }

    private static void Change(List<RoleTypes> roles)
    {
        var picks = new Dictionary<byte, int>();
        foreach (var h in held)
            if (MalumRoleAssign.GetChosen(h.Player.PlayerId) is RoleTypes role) picks[h.Player.PlayerId] = (int)role;
        if (picks.Count == 0) return;

        var given = held.Select((h, i) => (h.Player.PlayerId, (int)roles[i])).ToList();
        int changed = RoleSwap.Apply(given, picks, role => MalumRoleAssign.IsImpostorRole((RoleTypes)role), random);
        for (int i = 0; i < roles.Count; i++) roles[i] = (RoleTypes)given[i].Item2;
        AndroidBoot.Log.LogInfo($"Role Assign: {picks.Count} picked, {changed} changed.");
    }

    // The round only starts once everyone has a role, so one player the game skipped would leave everyone on a black screen.
    private static void Forgotten()
    {
        foreach (PlayerControl p in MalumRoleAssign.CollectPlayers())
        {
            if (p.roleAssigned || p.Data.IsDead || held.Any(h => h.Player == p)) continue;
            var client = AmongUsClient.Instance.GetClient(p.OwnerId);
            if (client == null || client.Character != p) continue;       // a dummy
            AndroidBoot.Log.LogWarning($"Role Assign: the game gave player {p.PlayerId} no role, so they're a crewmate.");
            Send(p, RoleTypes.Crewmate, false);
        }
    }

    private static void Send(PlayerControl player, RoleTypes role, bool canOverride)
    {
        try { if (player != null) player.RpcSetRole(role, canOverride); }
        catch (Exception ex) { AndroidBoot.Log.LogError($"Role Assign, {role}: {ex}"); }
    }
}

[HarmonyPatch(typeof(RoleManager), nameof(RoleManager.SelectRoles))]
internal static class RolePicks_SelectRoles
{
    private static void Prefix() => RolePicks.Begin();

    // Also after an error, or the roles that were held back would never go out
    private static void Finalizer() => RolePicks.End();
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.RpcSetRole))]
internal static class RolePicks_RpcSetRole
{
    // Last, so the Hide and Seek part has changed the role by then
    [HarmonyPriority(Priority.Last)]
    private static bool Prefix(PlayerControl __instance, RoleTypes roleType, bool canOverrideRole) => RolePicks.Give(__instance, roleType, canOverrideRole);
}
