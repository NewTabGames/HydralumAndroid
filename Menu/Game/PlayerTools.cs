// Actions on other players, for one player or several at once. Mostly calls into Hydra and Malum; the few that PC
// writes straight into its buttons (votes, tasks, one player's game options) are here in the same form.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AmongUs.Data;
using AmongUs.GameOptions;
using BepInEx.Unity.IL2CPP.Utils.Collections;
using Hazel;
using HydraMenu;
using HydraMenu.anticheat;
using HydraMenu.modules.host;
using HydraMenu.network;
using UnityEngine;
using Actions = HydraMenu.ui.sections.PlayersSection;
using HydraTools = HydraMenu.Utilities;
using Malum = MalumMenu.Utils;
using PlayersTab = MalumMenu.PlayersTab;
using TrollSection = HydraMenu.ui.sections.TrollSection;

namespace HydralumMobile;

internal static class PlayerTools
{
    internal static PlayerControl Me => PlayerControl.LocalPlayer;
    internal static bool AmHost => AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost;
    internal static bool InGame => ShipStatus.Instance != null;

    // True where the server refuses host-only actions from everyone else (official servers).
    private static bool HostOnly => HydraTools.IsAnticheatPresent() && !AmHost;

    // ---- who's here ------------------------------------------------------------------------------------------

    // Everyone in the lobby, you first, without Hydra's dummies.
    internal static List<PlayerControl> All()
    {
        if (PlayerControl.AllPlayerControls == null) return new List<PlayerControl>();
        return DummySpawner.RealPlayers().OrderByDescending(p => p.AmOwner).ToList();
    }

    internal static bool Here(PlayerControl p) => p != null && p.Data != null && !p.Data.Disconnected;
    // The closest player who's alive, or the closest ghost when no one else is.
    internal static PlayerControl Nearest()
    {
        if (PlayerControl.LocalPlayer == null) return null;
        Vector2 from = PlayerControl.LocalPlayer.transform.position;
        return All().Where(p => !p.AmOwner).OrderBy(p => p.Data.IsDead).ThenBy(p => ((Vector2)p.transform.position - from).sqrMagnitude).FirstOrDefault();
    }

    internal static bool IsHost(PlayerControl p) => AmongUsClient.Instance != null && p.OwnerId == AmongUsClient.Instance.HostId;

    // Names can carry text tags (colours, sizes); the menu shows them plain.
    internal static string Name(PlayerControl p) => p == null || p.Data == null ? "?" : Plain(p.Data.PlayerName);
    internal static string Plain(string text) => string.IsNullOrEmpty(text) ? "" : text.IndexOf('<') < 0 ? text : Regex.Replace(text, "<.*?>", "");
    internal static Color ColorOf(PlayerControl p) => p.Data.Color;

    // Your current Among Us colour as "#RRGGBB" (lobby/game colour, else the one picked in the menus).
    internal static string MyColorHex()
    {
        try
        {
            int id = -1;
            PlayerControl local = Me;
            if (local != null && local.Data != null && local.Data.DefaultOutfit != null) id = local.Data.DefaultOutfit.ColorId;
            if (id < 0) id = DataManager.Player.Customization.Color;
            if (id < 0 || id >= Palette.PlayerColors.Length) return "";
            Color32 c = Palette.PlayerColors[id];
            return $"#{c.r:X2}{c.g:X2}{c.b:X2}";
        }
        catch { return ""; }
    }

    // "You, host, Impostor, dead": the line under a name.
    internal static string About(PlayerControl p)
    {
        var parts = new List<string>();
        if (p.AmOwner) parts.Add("You");
        if (IsHost(p)) parts.Add("Host");
        if (InGame) parts.Add(Plain(PlayersTab.GetRole(p.Data)));
        if (p.Data.IsDead) parts.Add("Dead");
        return string.Join(", ", parts);
    }

    // Changes when the list has to be drawn again.
    internal static string State()
    {
        var state = new System.Text.StringBuilder(InGame ? "game" : "lobby");
        foreach (PlayerControl p in All()) state.Append(' ').Append(p.PlayerId).Append(p.Data.IsDead ? "d" : "").Append(IsHost(p) ? "h" : "").Append((int)p.Data.RoleType);
        return state.ToString();
    }

    internal static string Info(PlayerControl p)
    {
        if (!Here(p)) return "This player left.";
        string info = PlayersTab.BuildInfo(p, p.Data);
        var client = AmongUsClient.Instance != null ? AmongUsClient.Instance.GetClientFromCharacter(p) : null;
        var platform = client != null ? client.PlatformData : null;
        // Only Xbox, PlayStation and Switch players have a real account name here.
        if (platform != null && !string.IsNullOrEmpty(platform.PlatformName) && !PlatformSpoofer.IsGenericPlatformName(platform.PlatformName))
            info += $"\nPlatform Name: {platform.PlatformName}";
        return info;
    }

    // The same without IDs while the game's streamer mode is on.
    internal static string ShownInfo(PlayerControl p)
    {
        string info = Info(p);
        if (!DataManager.Settings.Gameplay.StreamerMode) return info;
        return Regex.Replace(info, "^(Friend Code|PUID|Platform Name): .*$", "$1: hidden (streamer mode)", RegexOptions.Multiline);
    }

    internal static void CopyInfo(PlayerControl p)
    {
        GUIUtility.systemCopyBuffer = Info(p);
        Say("Copied.");
    }

    // ---- switches that keep a list of players (Hydra's routines) ---------------------------------------------------

    internal static bool AllIn(HashSet<int> set, List<PlayerControl> who) => who.Count > 0 && who.All(p => set.Contains(p.GetHashCode()));

    internal static bool Put(HashSet<int> set, List<PlayerControl> who, bool on)
    {
        foreach (PlayerControl p in who)
        {
            if (on) set.Add(p.GetHashCode());
            else set.Remove(p.GetHashCode());
        }
        return set.Count > 0;
    }

    // ---- actions ---------------------------------------------------------------------------------------------

    internal static void TeleportTo(PlayerControl p) => Teleporter.TeleportTo(p.transform.position);

    internal static void BringToYou(List<PlayerControl> who)
    {
        if (Me == null) { Say("Join a game first."); return; }
        if (HostOnly) { Say("Moving other players needs you to be the host on official servers."); return; }
        foreach (PlayerControl p in who) Teleporter.TeleportPlayerTo(p, Me.transform.position);
    }

    internal static void BringEveryone(PlayerControl to)
    {
        if (HostOnly) { Say("Moving other players needs you to be the host on official servers."); return; }
        Teleporter.TeleportAllTo(to.transform.position);
    }

    internal static void SendToVent(List<PlayerControl> who, int vent)
    {
        if (!InGame) { Say("The game has to have started."); return; }
        foreach (PlayerControl p in who) Teleporter.TeleportToVent(p, vent);
    }

    internal static void SendToRandomVents(List<PlayerControl> who)
    {
        if (!InGame || ShipStatus.Instance.AllVents == null || ShipStatus.Instance.AllVents.Count == 0) { Say("The game has to have started."); return; }
        foreach (PlayerControl p in who) Teleporter.TeleportToVent(p, UnityEngine.Random.Range(0, ShipStatus.Instance.AllVents.Count));
    }

    internal static SortedDictionary<int, string> Vents() => HydraMenu.assets.MapAssets.GetVents() ?? new SortedDictionary<int, string>();

    internal static void Murder(PlayerControl p) => Actions.AttemptMurder(p);
    internal static void Telekill(PlayerControl p) => Actions.AttemptTelekill(p);
    internal static void CopyAvatar(PlayerControl p) => HydraTools.CopyPlayer(p);
    internal static void ReportBody(PlayerControl p) => HydraTools.AttemptStartMeeting(Me, p.Data);
    internal static void Immortal(PlayerControl p, bool on) => HydraMenu.modules.self.Immortality.SetImmortal(p, on);
    internal static bool IsImmortal(PlayerControl p) => HydraMenu.modules.self.Immortality.IsImmortal(p.PlayerId);

    // Hydra's Kick Player: the game's own kick as host, the vent-boot trick otherwise. It says itself when it can't.
    internal static void Kick(PlayerControl p) => HydraTools.KickPlayer(p);

    // Hydra's Kill Host (Troll tab): floods the host with shapeshift requests until it trips its own rate limit and
    // the backend kicks it. Server-authoritative lobbies only; it says itself when it can't.
    internal static void KillHost() => HydraTools.ForceHost();

    // Kicks everyone but you and the host, the same way Hydra's Troll tab does (the vent-boot anticheat trick, so it
    // works even when you're not the host on official servers).
    internal static void KickEveryone()
    {
        if (Me == null || AmongUsClient.Instance == null) return;
        MessageWriter writer = MessageWriter.Get(SendOption.Reliable);
        writer.Write((ushort)0);
        writer.Write((byte)VentilationSystem.Operation.Enter);
        writer.Write((byte)0);
        var batch = new BatchedMessage();
        batch.QueueUpdateSystem(Me, SystemTypes.Ventilation, writer);
        batch.FinishBatch();
        writer.Recycle();
        foreach (PlayerControl p in All())
        {
            if (p.AmOwner || IsHost(p)) continue;
            HydraTools.KickPlayer(p, true);
        }
    }

    internal static void CopyRandom()
    {
        PlayerControl p = HydraTools.GetRandomPlayer();
        if (p == null) Say("There's no one to copy.");
        else HydraTools.CopyPlayer(p);
    }

    // ---- as host ---------------------------------------------------------------------------------------------

    private static bool NeedHost()
    {
        if (!HostOnly) return true;
        Say("You must be the host of the lobby.");
        return false;
    }

    internal static void Revive(PlayerControl p) => HydraTools.RevivePlayer(p);
    internal static void GiveNoclip(PlayerControl p) => HydraTools.GiveNoclip(p);
    internal static void MeetingAs(PlayerControl p) => HydraTools.AttemptStartMeeting(p, null);
    internal static void Invisible(PlayerControl p) => Actions.SetPlayerInvisible(p);
    internal static void FrameShapeshift(PlayerControl p) => HydraTools.ShapeshiftPlayer(p, HydraTools.GetRandomPlayer(false, false, false, false));
    internal static void FrameForAll(PlayerControl p) => Actions.AttemptFrameForKillingAll(p);
    internal static void SetLevel(PlayerControl p, long level) => HydraTools.SetPlayerLevel(p, HydraTools.ClampLevel(level));
    internal static void SetColor(PlayerControl p, byte color) => p.RpcSetColor(color);

    internal static void KillInLobby(PlayerControl p)
    {
        if (!NeedHost()) return;
        Me.MurderPlayer(p, MurderResultFlags.Succeeded);
        Say($"Killed {Name(p)} (in the lobby).");
    }

    internal static void AllVotesTo(PlayerControl p)
    {
        if (!NeedHost()) return;
        if (MeetingHud.Instance == null) { Say("This only works during a meeting."); return; }

        MeetingHud.VoterState[] votes = All().Select(voter => new MeetingHud.VoterState { VoterId = voter.PlayerId, VotedForId = p.PlayerId }).ToArray();
        var batch = new BatchedMessage();
        batch.QueueVotingComplete(votes, p.Data, false, false, 0);
        batch.FinishBatch();
    }

    internal static void Eject(List<PlayerControl> who)
    {
        if (!NeedHost()) return;
        if (MeetingHud.Instance == null) MeetingHud.Instance = UnityEngine.Object.Instantiate<MeetingHud>(HudManager.Instance.MeetingPrefab);

        var batch = new BatchedMessage();
        foreach (PlayerControl p in who) batch.QueueVotingComplete(Array.Empty<MeetingHud.VoterState>(), p.Data, false, false, 0);
        batch.QueueCloseMeeting();
        batch.FinishBatch();
    }

    internal static void GiveAllTasks(List<PlayerControl> who) => SetTasks(who, Enumerable.Range(0, 255).Select(i => (byte)i).ToArray());
    internal static void ClearTasks(List<PlayerControl> who) => SetTasks(who, Array.Empty<byte>());

    private static void SetTasks(List<PlayerControl> who, byte[] tasks)
    {
        if (!NeedHost()) return;
        foreach (PlayerControl p in who) p.Data.RpcSetTasks(tasks);
    }

    // ---- game options for just these players -----------------------------------------------------------------------

    internal static void Light(List<PlayerControl> who, float light) => SendOptions(who, o =>
    {
        o.SetFloat(FloatOptionNames.CrewLightMod, light);
        o.SetFloat(FloatOptionNames.ImpostorLightMod, light);
    });

    internal static void Speed(List<PlayerControl> who, float speed) => SendOptions(who, o => o.SetFloat(FloatOptionNames.PlayerSpeedMod, speed));
    internal static float TopSpeed => HydraTools.IsAnticheatPresent() ? 3f : 5f;
    internal static void NormalOptions(List<PlayerControl> who) => SendOptions(who, _ => { });

    private static void SendOptions(List<PlayerControl> who, Action<IGameOptions> change)
    {
        IGameOptions current = GameManager.Instance != null && GameManager.Instance.LogicOptions != null ? GameManager.Instance.LogicOptions.currentGameOptions : null;
        if (current == null) { Say("Join a game first."); return; }
        foreach (PlayerControl p in who)
        {
            IGameOptions options = HydraMenu.GameOptions.CreateCloneOptions(current);
            change(options);
            HydraMenu.GameOptions.SendGameOptionsToClient(options, p.OwnerId);
        }
    }

    // ---- everyone --------------------------------------------------------------------------------------------

    internal static bool OnFungle => InGame && HydraTools.GetCurrentMap() == MapNames.Fungle;

    internal static void TriggerSpores()
    {
        if (!OnFungle) { Say("This only works on the Fungle."); return; }
        var ship = ShipStatus.Instance.Cast<FungleShipStatus>();
        var batch = new BatchedMessage();
        foreach (Mushroom mushroom in ship.sporeMushrooms.Values) batch.QueueTriggerSpore(Me, mushroom);
        batch.FinishBatch();
        Say("All spores have been triggered.");
    }

    internal static void DepleteSeekTimer()
    {
        if (!InGame || GameManager.Instance == null) { Say("Join a Hide and Seek game first."); return; }
        AmongUsClient.Instance.StartCoroutine(new TrollSection().DepleteSeekTimer().WrapToIl2Cpp());
    }

    internal static void SetLobbyTimer(string seconds)
    {
        if (LobbyBehaviour.Instance == null) { Say("This only works in a lobby."); return; }
        if (!int.TryParse(seconds, out int timer)) { Say("Type a number of seconds first."); return; }
        var batch = new BatchedMessage();
        batch.QueueLobbyTimeExpiring(timer);
        batch.FinishBatch();
    }

    // ---- fake sabotages (Malum's Schizo tab): only the picked players see them ------------------------------------------

    // Not you, and not the host: the host decides what's real, so a fake sent there would happen for everyone.
    internal static List<PlayerControl> CanBeFooled(List<PlayerControl> who) => who.Where(p => !p.AmOwner && !global::MalumMenu.MalumSchizo.IsHost(p)).ToList();

    internal static bool HasMushrooms => OnFungle;

    internal static List<SystemTypes> RoomsWithDoors()
    {
        var rooms = new List<SystemTypes>();
        if (!InGame || ShipStatus.Instance.AllDoors == null) return rooms;
        foreach (var door in ShipStatus.Instance.AllDoors)
            if (door != null && !rooms.Contains(door.Room)) rooms.Add(door.Room);
        return rooms;
    }

    // ---- colors ----------------------------------------------------------------------------------------------

    internal static List<(string name, byte id, Color color)> Colors()
    {
        var colors = new List<(string, byte, Color)>();
        foreach (HydraMenu.ui.Controls.PlayerColors c in Enum.GetValues(typeof(HydraMenu.ui.Controls.PlayerColors)))
        {
            int id = (int)c;
            colors.Add((c.ToString(), (byte)id, id < Palette.PlayerColors.Length ? (Color)Palette.PlayerColors[id] : Color.black));
        }
        return colors;
    }

    // What a player's color is called, in English and in the game's language.
    internal static string[] ColorNames(PlayerControl p)
    {
        int id = p.Data.DefaultOutfit != null ? p.Data.DefaultOutfit.ColorId : -1;
        if (id < 0) return Array.Empty<string>();
        string english = Colors().FirstOrDefault(c => c.id == id).name, shown = null;
        try { shown = Palette.GetColorName(id); } catch { }
        return new[] { english, shown }.Where(n => !string.IsNullOrEmpty(n)).ToArray();
    }

    // The same as Leave in the game's own pause menu.
    internal static void Leave()
    {
        if (!Platform.InLobbyOrGame || AmongUsClient.Instance == null) { Say("You're not in a lobby or game."); return; }
        AmongUsClient.Instance.ExitGame(DisconnectReasons.ExitGame);
    }

    private static void Say(string message) => MenuPlugin.Window.Say(message);
}
