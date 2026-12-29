// Host and Ship: Hydra's Host tab plus Malum's Host, Ship and role-assign tabs. Most of Host needs you
// to be the host, most of Ship does not; every option that does carries a HOST mark.

using System.Collections.Generic;
using System.Linq;
using AmongUs.GameOptions;
using UnityEngine;
using Cheats = MalumMenu.CheatToggles;
using HydraMain = HydraMenu.Hydra;
using Malum = MalumMenu.Utils;
using Doors_ = MalumMenu.DoorsHandler;
using DoorsWindow = MalumMenu.DoorsUI;
using Guarded = MalumMenu.ProtectUI;
using Mods = HydraMenu.modules.ModuleManager;
using RoleAssign = MalumMenu.MalumRoleAssign;
using Routines = HydraMenu.routines.RoutineManager;
using Shift = HydraMenu.modules.host.ShapeshiftControls;

namespace HydralumMobile;

internal static class HostPages
{
    private static Routines R => HydraMain.routines;

    internal static Category Make() => new("Host",
        new Page("Game", Game),
        LobbySettingsPages.Make(),
        new Page("Meetings", Meetings),
        new Page("Roles", Roles, () => $"{Malum.isHideNSeek} {PlayerTools.State()}"),
        new Page("Protect", Protect, PlayerTools.State),
        new Page("Shapeshift", Shapeshift, () => $"{Shift.everyone} {PlayerTools.State()} {Shift.into}"),
        new Page("Colors", Colors));

    internal static Category MakeShip() => new("Ship",
        new Page("Sabotage", Sabotage, () => $"{Malum.isHost} {Cheats.customSabTimer} {Cheats.customO2Code}"),
        new Page("Doors", Doors, () => $"{Malum.isShip} {DoorRooms().Count} {Malum.isHost}"),
        new Page("Vents", Vents, () => $"{Cheats.ventNetwork} {Cheats.ventRange}"),
        new Page("Ship FX", ShipFx),
        new Page("Maps", Maps));

    // ---- Game -------------------------------------------------------------------------------------

    private static void Game(PageBuilder p)
    {
        p.HostOnly = true;
        p.Action("Force Start Game", "Start", HostTools.ForceStart);
        p.Action("Revive Yourself", "Revive", HostTools.Revive);

        p.Heading("Kill");
        p.Action("Kill Everyone", "Kill", HostTools.KillEveryone);
        p.Action("Kill All Crewmates", "Kill", () => HostTools.KillTeam(RoleTeamTypes.Crewmate));
        p.Action("Kill All Impostors", "Kill", () => HostTools.KillTeam(RoleTeamTypes.Impostor));
        p.Action("Kill Everyone in Lobby", "Kill", HostTools.KillInLobby, "Clients won't see a body or ghost.");
        p.Action("Make Everyone Invisible", "Hide", HostTools.InvisibleAll);

        p.Heading("End the game");
        p.Action("Force Crewmate Victory", "End", HostTools.CrewVictory);
        p.Action("Force Impostor Victory", "End", HostTools.ImpostorVictory);
        p.Action("Boom 480", "Boom", HostTools.Boom, "Crashes the lobby.");
        p.Action("Boom 480 Buffed", "Boom", HostTools.BoomBuffed, "Crashes the lobby harder.");

        p.Heading("Lobby rules");
        p.Switch("Ban Players Mid-Game", () => Mods.banMidGame.Enabled, v => Mods.banMidGame.Enabled = v);
        p.Switch("Extend Lobby Timer", () => Mods.extendLobbyTimer.Enabled, v => Mods.extendLobbyTimer.Enabled = v);
        p.Switch("Flipped Skeld", () => Mods.flipSkeld.Enabled, v => Mods.flipSkeld.Enabled = v, "Without host it only works in local lobbies.");
        p.Switch("Disable Game End", () => Mods.disableGameEnd.Enabled, v => Mods.disableGameEnd.Enabled = v);
        p.Switch("Disable Vent Clean", () => Mods.disableVentClean.Enabled, v => Mods.disableVentClean.Enabled = v);
        p.Switch("Kick Low Levels", () => Mods.blockLowLevels.Enabled, v => Mods.blockLowLevels.Enabled = v);
        p.Slider("Minimum Level", () => Mods.blockLowLevels.MinLevel, v => Mods.blockLowLevels.MinLevel = (uint)v, 0f, 100f, 1f, v => $"{v:F0}");
        p.Slider("Start Kicking After", () => Mods.blockLowLevels.AfterPlayers, v => Mods.blockLowLevels.AfterPlayers = (uint)v, 0f, 14f, 1f, v => v == 1f ? "1 player" : $"{v:F0} players");

        p.HostOnly = false;
        p.Heading("Works without host");
        p.Switch("Disable Close Doors", () => Mods.disableCloseDoors.Enabled, v => Mods.disableCloseDoors.Enabled = v, "Without host, only works on Polus, Airship and Fungle.");
        p.Switch("Fake Shapeshift Bubble", () => Mods.fakeShapeshiftBubble.Enabled, v => Mods.fakeShapeshiftBubble.Enabled = v);
    }

    // ---- Maps -------------------------------------------------------------------------------------

    private static int map;

    private static readonly Page MapPage = new("Map", p =>
    {
        List<string> maps = HostTools.Maps();
        for (int i = 0; i < maps.Count; i++) { int id = i; p.Option(maps[i], () => map == id, () => map = id); }
    });

    private static void Maps(PageBuilder p)
    {
        p.HostPage();
        p.Link("Map", MapPage, () => HostTools.Maps()[map]);
        p.Action("Spawn Map", "Spawn", () => HostTools.SpawnMap(map)).From("map", MapPage);
        p.Action("Spawn Map x100", "Spawn", () => HostTools.SpawnMapMany(map)).From("map", MapPage);
        p.Action("Despawn Map", "Despawn", HostTools.DespawnMap);
        p.Action("Clear All Spawned", "Clear", HostTools.ClearSpawned);

        p.Heading("Lobby");
        p.Action("Spawn Lobby", "Spawn", HostTools.SpawnLobby);
        p.Action("Despawn Lobby", "Despawn", HostTools.DespawnLobby);

        p.Heading("Platform Troller (Airship)");
        p.Switch("Platform Troller", () => R.platformTroller.Enabled, v => R.platformTroller.Enabled = v, "Keeps flipping the moving platform so nobody can ride it.");
        p.Slider("Flip Delay", () => R.platformTroller.FlipDelay, v => R.platformTroller.FlipDelay = v, 0.1f, 2f, 0.05f, v => $"{v:F2} s");
    }

    // ---- Meetings ---------------------------------------------------------------------------------

    private static void Meetings(PageBuilder p)
    {
        p.HostOnly = true;
        p.Switch("Disable Meetings", () => Mods.disableMeetings.Enabled, v => Mods.disableMeetings.Enabled = v);
        p.Switch("Vote Immune", () => Mods.voteImmune.Enabled, v => Mods.voteImmune.Enabled = v, "You can't be voted out.");
        p.Switch("Spam Report Bodies", () => R.reportBodySpam.Enabled, v => R.reportBodySpam.Enabled = v);
        p.Switch("Spam Votes", () => R.voteSpammer.targets.Count > 0, v =>
        {
            R.voteSpammer.targets.Clear();
            if (v) R.voteSpammer.targets.Add(int.MaxValue);
            R.voteSpammer.Enabled = v;
        });
        p.Action("Close Meeting", "Close", HostTools.CloseMeeting);

        p.HostOnly = false;
        p.Heading("Works without host");
        p.Switch("Call Meeting", () => Cheats.callMeeting, v => Cheats.callMeeting = v);
        p.Switch("Close Meeting (toggle)", () => Cheats.closeMeeting, v => Cheats.closeMeeting = v, "Only on your screen.");
        p.Switch("Open Meeting", () => Cheats.openMeeting, v => Cheats.openMeeting = v, "Brings back a meeting you closed on your screen.");
        p.Switch("Vote During Discussion", () => Cheats.voteDuringDiscussion, v => Cheats.voteDuringDiscussion = v);
        p.Switch("Auto-Report Dead Bodies", () => Cheats.autoReportBodies, v => Cheats.autoReportBodies = v);
    }

    // ---- Sabotage ---------------------------------------------------------------------------------

    private static string o2 = "";

    private static void Sabotage(PageBuilder p)
    {
        p.Action("Sabotage All", "Sabotage", () => Cheats.sabotageAll = true);
        p.Action("Sabotage All, Not Doors", "Sabotage", () => Cheats.sabotageAllNoDoors = true);
        p.Action("Random Sabotage", "Sabotage", () => Cheats.randomSabotage = true);
        p.Action("Fix Sabotages", "Fix", () => Cheats.fixSabotage = true);

        p.Heading("Hold a sabotage on");
        p.Switch("Reactor", () => Cheats.reactorSab, v => Cheats.reactorSab = v);
        p.Switch("Oxygen", () => Cheats.oxygenSab, v => Cheats.oxygenSab = v);
        p.Switch("Lights", () => Cheats.elecSab, v => Cheats.elecSab = v);
        p.Switch("Unfixable Lights", () => Cheats.unfixableLights, v => Cheats.unfixableLights = v);
        p.Switch("Disable Lights (Moving Switches)", () => Cheats.autoMovingSwitches, v => Cheats.autoMovingSwitches = v);
        p.Switch("Comms", () => Cheats.commsSab, v => { Cheats.commsSab = v; if (v) Cheats.unfixableComms = false; });
        p.Switch("Unfixable Comms", () => Cheats.unfixableComms, v => { Cheats.unfixableComms = v; if (v) Cheats.commsSab = false; });
        p.Switch("Mushroom Mixup", () => Cheats.mushSab, v => Cheats.mushSab = v);
        p.Switch("Trigger Spores", () => Cheats.mushSpore, v => Cheats.mushSpore = v);
        p.Switch("Open Sabotage Map", () => Cheats.sabotageMap, v => Cheats.sabotageMap = v);
        p.Switch("Sabotage All: Pin Doors", () => Cheats.sabotageAllDoors, v => Cheats.sabotageAllDoors = v);

        p.Heading("Stop sabotages");
        p.Switch("Disable Sabotage", () => Cheats.disableSabotage, v => Cheats.disableSabotage = v);
        p.Switch("Auto-Fix Reactor/O2 (Last 3s)", () => Cheats.autoFixCriticalSab, v => Cheats.autoFixCriticalSab = v);

        p.Heading("Timers");
        p.Switch("Custom Sabotage Timer", () => Cheats.customSabTimer, v => Cheats.customSabTimer = v).Host();
        if (Cheats.customSabTimer)
            p.Slider("Reactor/O2 Timer", () => Cheats.customSabTimerSeconds, v => Cheats.customSabTimerSeconds = Mathf.Round(v), 5f, 999f, 1f, v => $"{v:F0} s");

        p.Heading("Custom O2 code");
        p.Switch("Custom O2 Code", () => Cheats.customO2Code, v => Cheats.customO2Code = v, "Only you see it on the keypad note.");
        if (Cheats.customO2Code)
        {
            p.Text("Code", () => o2, s => o2 = s, 5).Typing = Typing.Digits;
            p.Action("Set Code", "Set", () => { if (int.TryParse(o2, out int c)) Cheats.o2Code = Mathf.Clamp(c, 0, 99999); }).From("number", s => o2 = s);
            p.Info("").GetText = () => $"Current: {Cheats.o2Code:D5}";
        }
    }

    // ---- Vents ------------------------------------------------------------------------------------

    private static void Vents(PageBuilder p)
    {
        p.Switch("Unlock Vents", () => Cheats.unlockVents, v => Cheats.unlockVents = v);
        p.Switch("Vent Network", () => Cheats.ventNetwork, v => Cheats.ventNetwork = v, "Arrows link every vent; tap a vent to enter or go to it.");
        if (Cheats.ventNetwork) p.Switch("Hide Guide Lines", () => Cheats.ventNetworkHideLines, v => Cheats.ventNetworkHideLines = v);
        p.Switch("Vent Interaction Range", () => Cheats.ventRange, v => Cheats.ventRange = v);
        if (Cheats.ventRange) p.Slider("Range", () => Cheats.ventRangeMult, v => Cheats.ventRangeMult = Mathf.Round(v * 10f) / 10f, 1f, 8f, 0.5f, v => $"{v:F1}x");
        p.Switch("Kick All From Vents", () => Cheats.kickVents, v => Cheats.kickVents = v);
        p.Switch("Disable Vents", () => Cheats.disableVents, v => Cheats.disableVents = v);
        p.Switch("Leave Yourself Out", () => Cheats.ventsExcludeSelf, v => Cheats.ventsExcludeSelf = v);
    }

    // ---- Ship FX ----------------------------------------------------------------------------------

    private static void ShipFx(PageBuilder p)
    {
        p.Switch("Auto-Open Doors On Use", () => Cheats.autoOpenDoorsOnUse, v => Cheats.autoOpenDoorsOnUse = v);

        p.Heading("Play an animation");
        p.Switch("Shields", () => Cheats.animShields, v => Cheats.animShields = v);
        p.Switch("Asteroids", () => Cheats.animAsteroids, v => Cheats.animAsteroids = v);
        p.Switch("Empty Garbage", () => Cheats.animEmptyGarbage, v => Cheats.animEmptyGarbage = v);
        p.Switch("Medbay Scan", () => Cheats.animMedScan, v => Cheats.animMedScan = v);
        p.Switch("Enable Med Scan", () => Cheats.enableMedScan, v => Cheats.enableMedScan = v);
        p.Switch("Cams In Use", () => Cheats.animCamsInUse, v => Cheats.animCamsInUse = v);
        p.Switch("Pet Animation", () => Cheats.animPet, v => Cheats.animPet = v);
        p.Switch("Moonwalk", () => Cheats.moonWalk, v => Cheats.moonWalk = v, "Only on your screen.");
    }

    // ---- Shapeshift -------------------------------------------------------------------------------

    private static readonly Page ShiftWhoPage = new("Who shapeshifts", p =>
    {
        p.Switch("Everyone", () => Shift.everyone, v => Shift.everyone = v);
        if (Shift.everyone) { p.Info("Everyone will shapeshift."); return; }
        p.Info("Nobody ticked means you.");
        foreach (PlayerControl player in PlayerTools.All())
        {
            byte id = player.PlayerId;
            p.Check(PlayerTools.Name(player), () => Shift.who.Contains(id), v => { if (v) Shift.who.Add(id); else Shift.who.Remove(id); }).Mark = PlayerTools.ColorOf(player);
        }
    }, () => $"{Shift.everyone} {PlayerTools.State()}");

    private static readonly Page ShiftIntoPage = new("Shapeshift into", p =>
    {
        p.Option("A random player", () => Shift.into == Shift.IntoRandom, () => Shift.into = Shift.IntoRandom);
        p.Option("Shuffle (each different)", () => Shift.into == Shift.IntoShuffle, () => Shift.into = Shift.IntoShuffle);
        foreach (PlayerControl player in PlayerTools.All())
        {
            int id = player.PlayerId;
            p.Option(PlayerTools.Name(player), () => Shift.into == id, () => Shift.into = id).Mark = PlayerTools.ColorOf(player);
        }
    }, PlayerTools.State);

    private static string IntoName()
    {
        if (Shift.into == Shift.IntoRandom) return "Random";
        if (Shift.into == Shift.IntoShuffle) return "Shuffle";
        PlayerControl into = Shift.FindPlayer(Shift.into);
        return into != null ? PlayerTools.Name(into) : "Random";
    }

    private static void Shapeshift(PageBuilder p)
    {
        p.HostPage();
        p.Link("Who", ShiftWhoPage, () => Shift.everyone ? "Everyone" : (Shift.who.Count == 0 ? "You" : $"{Shift.who.Count} picked"));
        p.Link("Into", ShiftIntoPage, IntoName);
        p.Switch("Skip Animation", () => Shift.skipAnimation, v => Shift.skipAnimation = v);
        p.Action("Shapeshift", "Shift", Shift.ShapeshiftWho);
        p.Action("Revert", "Revert", Shift.RevertWho);
        p.Switch("Shapeshift Spam", () => R.shapeshiftSpam.Enabled, v => R.shapeshiftSpam.Enabled = v, "The picked players keep turning into different random players.");
    }

    // ---- Colors -----------------------------------------------------------------------------------

    private static byte color;

    private static readonly Page ColorPage = new("Color", p =>
    {
        foreach (var (name, id, shown) in PlayerTools.Colors()) p.Option(name, () => color == id, () => color = id).Mark = shown;
    });

    private static void Colors(PageBuilder p)
    {
        p.HostPage();
        p.Link("Color", ColorPage, () => PlayerTools.Colors().FirstOrDefault(c => c.id == color).name);
        p.Action("Change Everyone's Color", "Set", () => HostTools.ChangeAllColors(color)).From("color", ColorPage);
        p.Switch("Schizo Colors", () => R.schizoColors.Enabled, v => R.schizoColors.Enabled = v, "Everyone sees different colors.");
        p.Switch("Disco Party", () => R.discoHost.targets.Count > 0, v =>
        {
            R.discoHost.targets.Clear();
            if (v) R.discoHost.targets.Add(int.MaxValue);
            R.discoHost.Enabled = v;
        });
        p.Slider("Disco Delay", () => R.discoHost.RandomizationDelay, v => R.discoHost.RandomizationDelay = v, 0.1f, 2f, 0.05f, v => $"{v:F2} s");
    }

    // ---- Roles (assign each player's role for next round) -----------------------------------------

    private static readonly Dictionary<byte, Page> rolePages = new();

    private static Page RolePageFor(PlayerControl player)
    {
        byte id = player.PlayerId;
        if (rolePages.TryGetValue(id, out Page page)) return page;
        page = new Page("Role", pb =>
        {
            if (Malum.isHideNSeek)
            {
                pb.Option("Random", () => RoleAssign.GetChosenHns(id) == null, () => SetHns(id, null));
                pb.Option("Seeker", () => RoleAssign.GetChosenHns(id) == true, () => SetHns(id, true));
                pb.Option("Hider", () => RoleAssign.GetChosenHns(id) == false, () => SetHns(id, false));
                return;
            }
            pb.Option("Random", () => RoleAssign.GetChosen(id) == null, () => RoleAssign.CycleRole(id, -RoleIndex(id)));
            foreach (RoleTypes role in RoleAssign.SelectableRoles)
            {
                RoleTypes r = role;
                pb.Option(Malum.GetRoleDisplayName(r), () => RoleAssign.GetChosen(id) == r, () => RoleAssign.SetChosen(id, r));
            }
        });
        rolePages[id] = page;
        return page;
    }

    // What these tabs do to one player, for chat commands (no player: only to list them).
    internal static void ForPlayer(PageBuilder p, PlayerControl it)
    {
        p.Heading("Other tabs");
        p.Action("Protect", "Protect", () => HostTools.Protect(new List<PlayerControl> { it })).Host();
        p.Link("Role Next Round", it == null ? new Page("Role", pb => pb.Option("Random", () => false, () => { })) : RolePageFor(it)).Host();
        p.Switch("Flagged", () => HydraMenu.anticheat.Blacklist.IsBlacklisted(it), v =>
        {
            if (!v) HydraMenu.anticheat.Blacklist.RemovePlayer(it);
            else if (HydraMenu.anticheat.Whitelist.IsWhitelisted(it)) MenuPlugin.Window.Say("Can't flag: they're whitelisted.");
            else if (!HydraMenu.anticheat.Blacklist.AddManual(it)) MenuPlugin.Window.Say("Can't flag: no PUID or friend code.");
        });
        p.Switch("Whitelisted", () => HydraMenu.anticheat.Whitelist.IsWhitelisted(it), v => SafetyPages.SetWhitelisted(it, v));
    }

    // Cycle the H&S pick to the wanted value (no direct setter is exposed).
    private static void SetHns(byte id, bool? want)
    {
        for (int i = 0; i < 3 && RoleAssign.GetChosenHns(id) != want; i++) RoleAssign.CycleHns(id, 1);
    }

    private static int RoleIndex(byte id)
    {
        RoleTypes? chosen = RoleAssign.GetChosen(id);
        return chosen == null ? 0 : System.Array.IndexOf(RoleAssign.SelectableRoles, chosen.Value) + 1;
    }

    private static string RoleName(PlayerControl player)
    {
        byte id = player.PlayerId;
        if (Malum.isHideNSeek)
        {
            bool? s = RoleAssign.GetChosenHns(id);
            return s == null ? "Random" : s.Value ? "Seeker" : "Hider";
        }
        RoleTypes? chosen = RoleAssign.GetChosen(id);
        return chosen == null ? "Random" : Malum.GetRoleDisplayName(chosen.Value);
    }

    // Two lines at most, and always two, because a row keeps the height it had when the page was built.
    private static string RoleSummary(List<PlayerControl> players)
    {
        int count = players.Count;
        if (Malum.isHideNSeek)
        {
            int picked = players.Count(it => it != null && RoleAssign.GetChosenHns(it.PlayerId) != null);
            int seekers = players.Count(it => it != null && RoleAssign.GetChosenHns(it.PlayerId) == true);
            return $"{count} players, {picked} assigned. Seekers: {(seekers == 0 ? "Random" : seekers.ToString())}\n"
                + (seekers > 0 && seekers >= count ? "Someone has to hide, so the last player in the list will." : " ");
        }
        int most = RoleAssign.GetMaxImpostorAmount(count), impostors = RoleAssign.CountChosenImpostors();
        return $"{count} players, {RoleAssign.CountChosen()} assigned. Impostors: {impostors} of {most}\n"
            + (impostors > most ? "That's more impostors than the limit. They'll all still be forced." : " ");
    }

    private static void Roles(PageBuilder p)
    {
        p.HostPage();
        p.Info("Pick each player's role for the next round. Anyone on Random is filled in normally.");
        p.Action("Clear All (Random)", "Clear", RoleAssign.ClearAll);
        List<PlayerControl> players = RoleAssign.CollectPlayers();
        if (players.Count == 0) { p.Info("Join a lobby to assign roles."); return; }
        p.Info("").GetText = () => RoleSummary(players);
        p.HostOnly = false;   // one mark at the top is enough for a list of players
        foreach (PlayerControl player in players)
        {
            PlayerControl it = player;
            p.Link(PlayerTools.Name(it), RolePageFor(it), () => RoleName(it)).Mark = PlayerTools.ColorOf(it);
        }
    }

    // ---- Doors ------------------------------------------------------------------------------------

    private static List<SystemTypes> DoorRooms()
        => Malum.isShip && (MapNames)Malum.GetCurrentMapID() != MapNames.MiraHQ ? Doors_.GetRoomsWithDoors() : new List<SystemTypes>();

    // The other maps' doors can only be shut; they open by themselves.
    private static bool CanOpenDoors => Malum.isShip && (MapNames)Malum.GetCurrentMapID() is MapNames.Polus or MapNames.Airship or MapNames.Fungle;

    private static string RoomName(SystemTypes room) => HydraMenu.routines.RoomLockRoutine.RoomName(room);

    private static Page HoldPage(string title, System.Func<Il2CppSystem.Collections.Generic.List<SystemTypes>> held) => new(title, p =>
    {
        List<SystemTypes> rooms = DoorRooms();
        if (rooms.Count == 0) { p.Info("There are no doors here."); return; }
        p.Switch("Every Room", () => rooms.All(r => held().Contains(r)), v =>
        {
            held().Clear();
            if (v) foreach (SystemTypes r in rooms) held().Add(r);
        });
        foreach (SystemTypes room in rooms)
        {
            SystemTypes r = room;
            p.Check(RoomName(r), () => held().Contains(r), v => { held().Remove(r); if (v) held().Add(r); });
        }
    }, () => $"{Malum.isShip} {DoorRooms().Count}");

    private static readonly Page KeepShutPage = HoldPage("Keep Shut", () => DoorsWindow._doorsToSpamClose);
    private static readonly Page KeepOpenPage = HoldPage("Keep Open", () => DoorsWindow._doorsToSpamOpen);

    private static string HeldCount(int count) => count == 0 ? "None" : count == 1 ? "1 room" : $"{count} rooms";

    private static void Doors(PageBuilder p)
    {
        List<SystemTypes> rooms = DoorRooms();
        if (rooms.Count == 0) { p.Info(Malum.isShip ? "This map has no doors." : "You can use the doors once a game starts."); return; }

        bool open = CanOpenDoors;
        Row all = p.Action("Every Door", "Close", () => Cheats.closeAllDoors = true);
        if (open) all.Also("Open", () => Cheats.openAllDoors = true);

        p.Heading("Hold them");
        p.Link("Keep Shut", KeepShutPage, () => HeldCount(DoorsWindow._doorsToSpamClose.Count), "Shuts them again each time they open.");
        if (open) p.Link("Keep Open", KeepOpenPage, () => HeldCount(DoorsWindow._doorsToSpamOpen.Count));
        if (open) p.Switch("Keep Every Door Open", () => Cheats.spamOpenAllDoors, v =>
        {
            // As in the old Doors window, where only the host gets this one.
            if (v && !HostTools.AmHost) MenuPlugin.Window.Say("You must be the host of the lobby.");
            else Cheats.spamOpenAllDoors = v;
        }).Host();

        p.Switch("Keep Every Door Shut", () => Cheats.spamCloseAllDoors, v => Cheats.spamCloseAllDoors = v);

        p.Heading("Rooms");
        foreach (SystemTypes room in rooms)
        {
            SystemTypes r = room;
            string name = RoomName(r);
            Row row = p.Action(name, "Close", () => Doors_.CloseDoorsInRoom(r));
            row.LiveLabel = () => $"{name} ({Doors_.GetStatusOfDoorsInRoom(r, false).ToLowerInvariant()})";
            if (open) row.Also("Open", () => Doors_.OpenDoorsInRoom(r));
        }
    }

    // ---- Protect ----------------------------------------------------------------------------------

    private static readonly Page KeepProtectedPage = new("Keep Protected", p =>
    {
        p.Switch("Everyone", () => HostTools.KeepEveryoneProtected, HostTools.SetKeepEveryoneProtected, "People who join later too.");
        foreach (PlayerControl player in PlayerTools.All())
        {
            PlayerControl it = player;
            p.Check(PlayerTools.Name(it), () => it != null && Guarded.playersToProtect.Contains(it), v =>
            {
                Guarded.playersToProtect.Remove(it);
                if (v) Guarded.playersToProtect.Add(it);
            }).Mark = PlayerTools.ColorOf(it);
        }
    }, PlayerTools.State);

    private static string Shield(PlayerControl player)
    {
        if (!PlayerTools.Here(player) || player.protectedByGuardianId == -1) return "not protected";
        PlayerControl by = PlayerTools.All().FirstOrDefault(it => it.PlayerId == player.protectedByGuardianId);
        return "protected by " + (by != null ? PlayerTools.Name(by) : $"ID {player.protectedByGuardianId}");
    }

    private static void Protect(PageBuilder p)
    {
        p.HostPage();
        List<PlayerControl> players = PlayerTools.All();
        if (players.Count == 0) return;
        p.Info("Guardian Angel shields, once the game has started.");
        p.Action("Everyone", "Protect", () => HostTools.Protect(PlayerTools.All()));
        p.Link("Keep Protected", KeepProtectedPage, () => HostTools.KeepEveryoneProtected ? "Everyone" : Guarded.playersToProtect.Count == 0 ? "No one" : $"{Guarded.playersToProtect.Count} picked");

        p.HostOnly = false;   // one mark at the top is enough for a list of players
        p.Heading("Players");
        foreach (PlayerControl player in players)
        {
            PlayerControl it = player;
            string name = PlayerTools.Name(it);
            Row row = p.Action(name, "Protect", () => HostTools.Protect(new List<PlayerControl> { it }));
            row.Mark = PlayerTools.ColorOf(it);
            row.LiveLabel = () => $"{name} ({Shield(it)})";
        }
    }
}
