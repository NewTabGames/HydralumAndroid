// Host-only game actions for the touch menu. Thin wrappers over Hydra's HostSection (private methods exposed on
// Android by rewrite-rules.txt) plus a few short bits replicated here where the PC code only had them inline.

using System.Collections.Generic;
using AmongUs.GameOptions;
using BepInEx.Unity.IL2CPP.Utils.Collections;
using HydraMenu.network;
using InnerNet;
using UnityEngine;
using Guarded = MalumMenu.ProtectUI;
using Host = HydraMenu.ui.sections.HostSection;
using HydraTools = HydraMenu.Utilities;

namespace HydralumMobile;

internal static class HostTools
{
    internal static bool AmHost => AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost;
    internal static bool InGame => ShipStatus.Instance != null;
    private static void Say(string m) => MenuPlugin.Window.Say(m);

    internal static void ForceStart()
    {
        AmongUsClient c = AmongUsClient.Instance;
        if (c == null) return;
        if (c.NetworkMode != NetworkModes.LocalGame && !c.AmHost) { Say("You must be the host of the lobby."); return; }
        if (c.GameState == InnerNetClient.GameStates.Started && HydraTools.IsAnticheatPresent()) { Say("The game has already started."); return; }
        c.StartGame();
        // Freeplay needs the intro forced, or it's a black screen.
        if (c.NetworkMode == NetworkModes.FreePlay) HudManager.Instance.StartCoroutine(HudManager.Instance.CoShowIntro());
    }

    internal static void Revive() => HydraTools.RevivePlayer(PlayerControl.LocalPlayer);
    internal static void KillEveryone() => Host.KillAllPlayers();
    internal static void KillTeam(RoleTeamTypes team) => Host.KillAllPlayers(team);
    internal static void KillInLobby() => Host.KillAllPlayersInLobby();
    internal static void InvisibleAll() => Host.InvisibleAllPlayers();
    internal static void Boom() => Host.Boom480();
    internal static void BoomBuffed() => Host.Boom480Buffed();

    internal static void CrewVictory()
    {
        GameOverReason r = GameManager.Instance.IsNormal() ? GameOverReason.CrewmatesByTask : GameOverReason.HideAndSeek_CrewmatesByTimer;
        if (Host.EndGame(r)) Say("Ended the game with a crewmate victory.");
    }

    internal static void ImpostorVictory()
    {
        GameOverReason r = GameManager.Instance.IsNormal() ? GameOverReason.ImpostorsByKill : GameOverReason.HideAndSeek_ImpostorsByKills;
        if (Host.EndGame(r)) Say("Ended the game with an impostor victory.");
    }

    // ---- maps -------------------------------------------------------------------------------------

    internal static List<string> Maps()
    {
        var names = new List<string>();
        for (byte i = 0; i <= 5; i++) names.Add(((MapNames)i).ToString());
        return names;
    }

    internal static void SpawnMap(int id) => AmongUsClient.Instance.StartCoroutine(Host.SpawnMap((byte)id).WrapToIl2Cpp());
    internal static void SpawnMapMany(int id) => AmongUsClient.Instance.StartCoroutine(Host.SpawnMapMultiple((byte)id, 100).WrapToIl2Cpp());
    internal static void ClearSpawned() => AmongUsClient.Instance.StartCoroutine(Host.ClearAllSpawned().WrapToIl2Cpp());
    internal static void SpawnLobby() => Host.SpawnLobby();
    internal static void DespawnMap() => DespawnOne(Host.shipList, "map");

    internal static void DespawnLobby()
    {
        if (HydraTools.IsAnticheatPresent() && !AmHost) { Say("You must be the host of the lobby."); return; }
        DespawnOne(Host.lobbyList, "lobby");
    }

    private static void DespawnOne(Queue<InnerNetObject> queue, string what)
    {
        while (queue.Count > 0)
        {
            InnerNetObject o = queue.Dequeue();
            if (o == null) continue;
            o.Despawn();
            Say($"Despawned the {what}.");
            return;
        }
        Say($"No spawned {what} to despawn.");
    }

    // ---- meetings / colors ------------------------------------------------------------------------

    internal static void CloseMeeting()
    {
        if (HydraTools.IsAnticheatPresent() && !AmHost) { Say("You must be the host of the lobby."); return; }
        if (MeetingHud.Instance == null) { Say("This only works during a meeting."); return; }
        var batch = new BatchedMessage();
        batch.QueueCloseMeeting();
        batch.FinishBatch();
    }

    internal static void ChangeAllColors(byte color)
    {
        var batch = new BatchedMessage();
        foreach (PlayerControl p in PlayerControl.AllPlayerControls) batch.QueueSetColor(p, color);
        batch.FinishBatch();
    }

    // ---- Guardian Angel shields -------------------------------------------------------------------

    internal static bool KeepEveryoneProtected { get; private set; }

    internal static void SetKeepEveryoneProtected(bool on)
    {
        KeepEveryoneProtected = on;
        if (!on) Guarded.playersToProtect.Clear();
    }

    internal static void Protect(List<PlayerControl> players)
    {
        if (!AmHost || !InGame || PlayerControl.LocalPlayer == null) { Say("Only the host can, once the game has started."); return; }
        foreach (PlayerControl p in players)
            if (p != null) PlayerControl.LocalPlayer.RpcProtectPlayer(p, p.cosmetics != null ? p.cosmetics.ColorId : 0);
    }

    // Malum keeps shielding whoever is on its list. Its own window kept that list tidy, so do that here: drop people
    // who left, and add newcomers while everyone is meant to be protected.
    private static float nextTidy;

    internal static void Tick()
    {
        if (Time.unscaledTime < nextTidy) return;
        nextTidy = Time.unscaledTime + 0.5f;

        var list = Guarded.playersToProtect;
        for (int i = list.Count - 1; i >= 0; i--)
            if (!CanGuard(list[i])) list.RemoveAt(i);

        if (!KeepEveryoneProtected || PlayerControl.AllPlayerControls == null) return;
        foreach (PlayerControl p in PlayerControl.AllPlayerControls)
            if (CanGuard(p) && !list.Contains(p)) list.Add(p);
    }

    private static bool CanGuard(PlayerControl p) => p != null && p.Data != null && p.Data.Role != null && !string.IsNullOrEmpty(p.Data.PlayerName);
}
