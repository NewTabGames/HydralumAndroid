// Players: Malum's Players, Schizo and Votekick tabs, and Hydra's Players and Troll tabs.
// Tap a player for their page, or switch on Select Several and tick them. Both open the same page (ActionsPage), so
// everything that makes sense for a group works for a group.

using System;
using System.Collections.Generic;
using System.Linq;
using HydraMenu.routines;
using Cheats = MalumMenu.CheatToggles;
using Fakes = MalumMenu.MalumSchizo;
using HydraMain = HydraMenu.Hydra;
using Immortality = HydraMenu.modules.self.Immortality;
using Mods = HydraMenu.modules.ModuleManager;
using ForceHost = MalumMenu.ForceHost;
using Protection = MalumMenu.VotekickProtection;
using Votes = MalumMenu.VotekickHandler;

namespace HydralumMobile;

internal static class PlayersPages
{
    internal static Category Make() => new("Players",
        new Page("Players", List, () => $"{PlayerTools.State()} {several}"),
        new Page("Everyone", Everyone, () => $"{PlayerTools.InGame} {PlayerTools.OnFungle}"),
        new Page("Room Lock", RoomLock, RoomLockState),
        new Page("Votekick", Votekick, VoteState));

    private static RoutineManager Routines => HydraMain.routines;

    // ---- the list --------------------------------------------------------------------------------------------

    private static bool several;
    private static readonly HashSet<byte> picked = new();

    private static List<PlayerControl> Picked() => PlayerTools.All().Where(p => picked.Contains(p.PlayerId)).ToList();

    private static void List(PageBuilder p)
    {
        List<PlayerControl> players = PlayerTools.All();
        if (players.Count == 0) { p.Info("Join a lobby to see players."); return; }

        p.Switch("Select Several", () => several, v => { several = v; picked.Clear(); }, "Tick players, then do something to all of them at once.");
        if (!several)
        {
            foreach (PlayerControl player in players)
            {
                PlayerControl it = player;
                string about = PlayerTools.About(it);
                Row row = p.Link(PlayerTools.Name(it), ActionsPage(PlayerTools.Name(it), () => PlayerTools.Here(it) ? new List<PlayerControl> { it } : new List<PlayerControl>(), single: true),
                    note: about.Length > 0 ? about : null);
                row.Mark = PlayerTools.ColorOf(it);
            }
            return;
        }

        Row open = p.Action("Selected", "Actions", () =>
        {
            int count = Picked().Count;
            if (count == 0) { MenuPlugin.Window.Say("Tick at least one player first."); return; }
            MenuPlugin.Window.Push(ActionsPage(count == 1 ? PlayerTools.Name(Picked()[0]) : $"{count} players", Picked, single: false));
        });
        open.LiveLabel = () => $"{Picked().Count} selected";
        p.Action("Everyone Else", "Tick", () => { foreach (PlayerControl it in PlayerTools.All()) if (!it.AmOwner) picked.Add(it.PlayerId); }).Also("Untick All", picked.Clear);
        foreach (PlayerControl player in players)
        {
            byte id = player.PlayerId;
            string about = PlayerTools.About(player);
            p.Check(PlayerTools.Name(player), () => picked.Contains(id), v => { if (v) picked.Add(id); else picked.Remove(id); },
                about.Length > 0 ? about : null).Mark = PlayerTools.ColorOf(player);
        }
    }

    // ---- one player, or a group ------------------------------------------------------------------------------

    // For chat commands: one player's page, plus what other tabs do to a player. Listing shows every row without anyone
    // being here.
    internal static bool Listing;
    internal static Action<PageBuilder, PlayerControl> Extras;

    internal static Page ForCommand(PlayerControl it) => new("Player", p =>
    {
        ActionsPage("Player", () => PlayerTools.Here(it) ? new List<PlayerControl> { it } : new List<PlayerControl>(), single: true).Build(p);
        Extras?.Invoke(p, it);
    });

    private static Page ActionsPage(string title, Func<List<PlayerControl>> who, bool single)
    {
        Page teleport = new("Teleport Them", p => TeleportThem(p, who), () => $"{who().Count > 0} {PlayerTools.InGame}");
        Page jail = new("Jail Vent", p => Jail(p, who), () => $"{who().Count > 0} {JailState()}");
        Page fakes = new("Fake Sabotages", p => FakeSabotages(p, who), () => $"{who().Count > 0} {PlayerTools.InGame}");
        Page info = new("Info", p =>
        {
            if (who().Count == 0 && !Listing) { p.Info("This player left."); return; }
            PlayerControl it = who().FirstOrDefault();
            p.Info("").GetText = () => PlayerTools.ShownInfo(it);
            p.Action("All of This", "Copy", () => PlayerTools.CopyInfo(it));
        }, () => $"{who().Count > 0} {PlayerTools.InGame}");
        Page host = new("Host Only", p => AsHost(p, who, single), () => $"{who().Count > 0} {PlayerTools.AmHost}");

        return new Page(title, p =>
        {
            List<PlayerControl> now = who();
            if (now.Count == 0 && !Listing) { p.Info(single ? "This player left." : "Everyone you selected left."); return; }

            if (single)
            {
                PlayerControl it = now.FirstOrDefault();
                p.Link("Info", info, () => PlayerTools.Here(it) ? PlayerTools.About(it) : "");

                p.Heading("Follow");
                p.Switch("Spectate", () => Mods.spectatePlayer.target == it, v =>
                {
                    Mods.spectatePlayer.target = v ? it : null;
                    Mods.spectatePlayer.Enabled = v;
                    Mods.spectatePlayer.RefreshCameraTarget();
                });
                p.Switch("Follow", () => Routines.playerFollower.target == it, v => { Routines.playerFollower.target = v ? it : null; Routines.playerFollower.Enabled = v; });
                p.Switch("Pet Player", () => Routines.petPlayer.target == it, v => { Routines.petPlayer.target = v ? it : null; Routines.petPlayer.Enabled = v; });
                p.Switch("Whisper", () => Mods.whisper.target == it, v => { Mods.whisper.target = v ? it : null; Mods.whisper.Enabled = v; }, "Your chat messages only go to this player.");
                Row reportAs = p.Switch("Auto Report Bodies As", () => Mods.autoReportBodies.target == it, v => Mods.autoReportBodies.SetTarget(v ? it : null),
                    it != null && it.AmOwner ? "You report every new body, wherever it is." : "Every new body gets reported by this player.");
                if (it != null && !it.AmOwner) reportAs.Host();
            }
            else p.Info(string.Join(", ", now.Select(PlayerTools.Name)));

            p.Heading("Actions");
            if (single) p.Action("Teleport to Them", "Go", () => Each(who, PlayerTools.TeleportTo));
            p.Action("Murder", "Kill", () => Each(who, PlayerTools.Murder), "If you're not the host, you have to be Impostor.");
            if (single)
            {
                p.Action("Telekill", "Kill", () => Each(who, PlayerTools.Telekill), "Jump to them, kill, and jump back. Same rule as Murder.");
                p.Action("Report Their Body", "Report", () => Each(who, PlayerTools.ReportBody));
                p.Action("Copy Avatar", "Copy", () => Each(who, PlayerTools.CopyAvatar), "Self > Appearance puts yours back.");
            }
            else
            {
                p.Action("Teleport to the First", "Go", () => First(who, PlayerTools.TeleportTo)).LiveLabel = () => $"Teleport to {FirstName(who)}";
                p.Action("Copy the First's Avatar", "Copy", () => First(who, PlayerTools.CopyAvatar), "Self > Appearance puts yours back.").LiveLabel = () => $"Copy {FirstName(who)}'s Avatar";
            }
            p.Action("Kick Player", "Kick", () => Each(who, PlayerTools.Kick));
            p.Switch("Immortal", () => who().Count > 0 && who().All(PlayerTools.IsImmortal), v => Each(who, it => PlayerTools.Immortal(it, v)));
            if (single) p.Action("Votekick", "Vote", () => Each(who, Votes.VotekickPlayer), "One vote, like the game's own button.");

            p.Heading("More");
            p.Link("Teleport Them", teleport);
            p.Link("Jail Vent", jail, () => PlayerTools.AllIn(Routines.jailVent.targets, who()) ? "On" : "Off");
            p.Link("Fake Sabotages", fakes);
            p.Link("Host Only", host);
        }, () => string.Join(",", who().Select(it => it.PlayerId)) + PlayerTools.InGame);
    }

    private static void Each(Func<List<PlayerControl>> who, Action<PlayerControl> action)
    {
        foreach (PlayerControl p in who()) action(p);
    }

    // The first one that isn't you, for what only works with one player.
    private static PlayerControl FirstOf(Func<List<PlayerControl>> who) => who().FirstOrDefault(it => !it.AmOwner);
    private static string FirstName(Func<List<PlayerControl>> who) => FirstOf(who) is { } it ? PlayerTools.Name(it) : "the First";

    private static void First(Func<List<PlayerControl>> who, Action<PlayerControl> action)
    {
        PlayerControl it = FirstOf(who);
        if (it == null) MenuPlugin.Window.Say("Tick someone other than yourself first.");
        else action(it);
    }

    // ---- moving them -----------------------------------------------------------------------------------------

    private static int vent;

    private static readonly Page VentPage = new("Vent", p =>
    {
        foreach (KeyValuePair<int, string> v in PlayerTools.Vents())
        {
            int id = v.Key;
            p.Option(v.Value, () => vent == id, () => vent = id);
        }
    });

    private static string VentName() => PlayerTools.Vents().TryGetValue(vent, out string name) ? name : "Pick one";

    private static void TeleportThem(PageBuilder p, Func<List<PlayerControl>> who)
    {
        if (who().Count == 0 && !Listing) { p.Info("No one is left."); return; }
        p.Action("To You", "Bring", () => PlayerTools.BringToYou(who())).Host();
        if (who().Count == 1 || Listing) p.Action("Everyone to Them", "Bring", () => { if (who().Count > 0) PlayerTools.BringEveryone(who()[0]); }).Host();

        p.Heading("Vents");
        p.Link("Vent", VentPage, VentName);
        p.Action("To That Vent", "Send", () => PlayerTools.SendToVent(who(), vent)).From("vent", VentPage);
        p.Action("To a Random Vent", "Send", () => PlayerTools.SendToRandomVents(who()));
    }

    private static string JailState() => $"{Routines.jailVent.RandomRoom} {Routines.jailVent.GetVentRooms().Count} {Routines.jailVent.Delay < 0.2f}";

    private static readonly Page JailRoomPage = new("Jail Room", p =>
    {
        foreach (SystemTypes room in Routines.jailVent.GetVentRooms())
        {
            SystemTypes r = room;
            p.Option(RoomLockRoutine.RoomName(r), () => Routines.jailVent.room == r, () => Routines.jailVent.room = r);
        }
    });

    private static void Jail(PageBuilder p, Func<List<PlayerControl>> who)
    {
        p.Info("Keeps sending them back to a vent.");
        p.Switch("Jail Vent", () => PlayerTools.AllIn(Routines.jailVent.targets, who()), v => Routines.jailVent.Enabled = PlayerTools.Put(Routines.jailVent.targets, who(), v));
        p.Slider("Delay", () => Routines.jailVent.Delay, v => Routines.jailVent.Delay = v, JailVentRoutine.MinDelay, JailVentRoutine.MaxDelay, 0.05f, v => $"{v:F2} s",
            Routines.jailVent.Delay < 0.2f ? "This short can get you kicked if more than one player is jailed." : null);
        p.Switch("Random Room", () => Routines.jailVent.RandomRoom, v => Routines.jailVent.RandomRoom = v);
        if (Routines.jailVent.RandomRoom) return;
        if (Routines.jailVent.GetVentRooms().Count == 0) p.Info("You can pick the room once the game starts.");
        else p.Link("Jail Room", JailRoomPage, () => RoomLockRoutine.RoomName(Routines.jailVent.CurrentRoom()));
    }

    // ---- fake sabotages --------------------------------------------------------------------------------------

    private static void FakeSabotages(PageBuilder p, Func<List<PlayerControl>> who)
    {
        Func<List<PlayerControl>> fooled = () => PlayerTools.CanBeFooled(who());
        if (fooled().Count == 0 && !Listing) { p.Info("This doesn't work on you or the host."); return; }
        if (!PlayerTools.InGame && !Listing) { p.Info("The game has to have started."); return; }

        p.Info("Only they see these.");
        p.Action("Reactor / Meltdown", "Fake", () => Each(fooled, Fakes.FakeReactor));
        p.Action("Oxygen", "Fake", () => Each(fooled, Fakes.FakeOxygen));
        p.Action("Comms", "Fake", () => Each(fooled, Fakes.FakeComms));
        if (PlayerTools.HasMushrooms || Listing) p.Action("Mushroom Mixup", "Fake", () => Each(fooled, Fakes.FakeMushroom));

        p.Heading("Doors");
        p.Action("All Doors", "Close", () => Each(fooled, Fakes.CloseAllDoors));
        foreach (SystemTypes room in PlayerTools.RoomsWithDoors())
        {
            SystemTypes r = room;
            p.Action(RoomLockRoutine.RoomName(r), "Close", () => Each(fooled, it => Fakes.CloseDoor(it, r)));
        }
    }

    // ---- host only -------------------------------------------------------------------------------------------

    private static byte color;
    private static string level = "200";

    private static readonly Page ColorPage = new("Color", p =>
    {
        foreach (var (name, id, shown) in PlayerTools.Colors())
            p.Option(name, () => color == id, () => color = id).Mark = shown;
    });

    private static string ColorName() => PlayerTools.Colors().FirstOrDefault(c => c.id == color).name;

    private static void AsHost(PageBuilder p, Func<List<PlayerControl>> who, bool single)
    {
        if (who().Count == 0 && !Listing) { p.Info("No one is left."); return; }
        p.HostPage();

        p.Switch("Disco Mode", () => PlayerTools.AllIn(Routines.discoHost.targets, who()), v => Routines.discoHost.Enabled = PlayerTools.Put(Routines.discoHost.targets, who(), v));
        p.Switch("Infinite Role Cooldown", () => PlayerTools.AllIn(Routines.infiniteRoleCooldown.targets, who()),
            v => Routines.infiniteRoleCooldown.Enabled = PlayerTools.Put(Routines.infiniteRoleCooldown.targets, who(), v));
        p.Action("Revive", "Revive", () => Each(who, PlayerTools.Revive));
        p.Action("Give Noclip", "Give", () => Each(who, PlayerTools.GiveNoclip));
        p.Action("Make Invisible", "Hide", () => Each(who, PlayerTools.Invisible));
        p.Action("Kill in Lobby", "Kill", () => Each(who, PlayerTools.KillInLobby), "They vanish; there's no body or ghost.");

        p.Heading("Meetings");
        if (single) p.Action("Call Meeting as Them", "Call", () => Each(who, PlayerTools.MeetingAs));
        if (single) p.Action("All Votes to Them", "Force", () => Each(who, PlayerTools.AllVotesTo));
        p.Action("Eject", "Eject", () => PlayerTools.Eject(who()));

        p.Heading("Frame");
        p.Action("Shapeshift Them", "Shift", () => Each(who, PlayerTools.FrameShapeshift), "Into a random player.");
        if (single) p.Action("Frame for Killing Everyone", "Frame", () => Each(who, PlayerTools.FrameForAll));

        p.Heading("Tasks");
        p.Action("Give Every Task", "Give", () => PlayerTools.GiveAllTasks(who()));
        p.Action("Clear Tasks", "Clear", () => PlayerTools.ClearTasks(who()));

        p.Heading("Their game options");
        p.Action("Blind", "Set", () => PlayerTools.Light(who(), -1f));
        p.Action("Fullbright", "Set", () => PlayerTools.Light(who(), 1000f));
        p.Action("Slow", "Set", () => PlayerTools.Speed(who(), 0.1f));
        p.Action("Super Speed", "Set", () => PlayerTools.Speed(who(), PlayerTools.TopSpeed));
        p.Action("Freeze", "Set", () => PlayerTools.Speed(who(), 0.1e-10f));
        p.Action("Back to Normal", "Reset", () => PlayerTools.NormalOptions(who()));

        p.Heading("Look");
        p.Link("Color", ColorPage, ColorName);
        p.Action("Give That Color", "Set", () => Each(who, it => PlayerTools.SetColor(it, color))).From("color", ColorPage);
        p.Text("Level", () => level, s => level = s, 10).Typing = Typing.Digits;
        p.Action("Give That Level", "Set", () =>
        {
            if (long.TryParse(level, out long number)) Each(who, it => PlayerTools.SetLevel(it, number));
            else MenuPlugin.Window.Say("Type a level first.");
        }, "On official servers only after the game has started.").Also("Funny", () => level = "69420").From("level", s => level = s);
    }

    // ---- everyone --------------------------------------------------------------------------------------------

    private static string lobbyTimer = "600";

    private static void Everyone(PageBuilder p)
    {
        p.Switch("Everyone Immortal", () => Immortality.ImmortalAll, Immortality.SetEveryone);
        p.Switch("Disable Security Cameras", () => Mods.disableCameras.Enabled, v => Mods.disableCameras.Enabled = v);
        p.Switch("Glitterbomb", () => Routines.glitterBomb.Enabled, v => Routines.glitterBomb.Enabled = v, "Needs you to be the host or a Phantom.");

        p.Heading("Break the lobby");
        p.Switch("Queue Lobby Crash", () => Mods.crashLobby.Enabled, v => Mods.crashLobby.Enabled = v);
        p.Switch("Blackout", () => Mods.blackout.Enabled, v => Mods.blackout.Enabled = v);
        p.Action("Kick All Players", "Kick", PlayerTools.KickEveryone);
        p.Action("Kill Host", "Kill", PlayerTools.KillHost);
        p.Action("Copy a Random Player", "Copy", PlayerTools.CopyRandom);
        p.Action("Deplete Hide and Seek Timer", "Deplete", PlayerTools.DepleteSeekTimer);

        p.Heading("Spores");
        p.Switch("Auto Trigger Spores", () => Routines.autoTriggerSpores.Enabled, v => Routines.autoTriggerSpores.Enabled = v);
        if (PlayerTools.OnFungle) p.Action("All Spores", "Trigger", PlayerTools.TriggerSpores);

        p.Heading("Vents");
        p.Link("Vent", VentPage, VentName);
        p.Action("Everyone to That Vent", "Send", () => PlayerTools.SendToVent(Moved(), vent)).From("vent", VentPage);
        p.Action("Everyone to Random Vents", "Send", () => PlayerTools.SendToRandomVents(Moved()));
        p.Switch("Teleport Flooder", () => Routines.teleportSpammer.targets.Count > 0, v =>
        {
            Routines.teleportSpammer.targets.Clear();
            if (v) Routines.teleportSpammer.targets.Add(int.MaxValue);   // Hydra's mark for "everyone"
            Routines.teleportSpammer.Enabled = v;
        }, "Keeps doing it.");
        p.Switch("Leave Yourself Out", () => Routines.teleportSpammer.excludeSelf, v => Routines.teleportSpammer.excludeSelf = v);

        p.Heading("Doors");
        p.Switch("Door Troller", () => Routines.doorTroller.Enabled, v => Routines.doorTroller.Enabled = v, "Shuts and opens every door over and over.");
        p.Slider("Door Delay", () => Routines.doorTroller.LockAndUnlockDelay, v => Routines.doorTroller.LockAndUnlockDelay = v, 0.1f, 2f, 0.05f, v => $"{v:F2} s");

        p.Heading("Expose impostors");
        p.Switch("Auto Expose Impostors", () => Mods.autoExposeImpostors.Enabled, v => Mods.autoExposeImpostors.Enabled = v);
        p.Switch("On Murder", () => Mods.autoExposeImpostors.ExposeOnMurder, v => Mods.autoExposeImpostors.ExposeOnMurder = v);
        p.Switch("On Shapeshift", () => Mods.autoExposeImpostors.ExposeOnShapeshift, v => Mods.autoExposeImpostors.ExposeOnShapeshift = v);
        p.Switch("On Vanish", () => Mods.autoExposeImpostors.ExposeOnPhantom, v => Mods.autoExposeImpostors.ExposeOnPhantom = v);

        p.Heading("Modded lobbies only");
        p.Switch("Disable Zipline", () => Mods.disableZipline.Enabled, v => Mods.disableZipline.Enabled = v);
        p.Switch("Disable Spore Triggers", () => Mods.disableSporeTriggers.Enabled, v => Mods.disableSporeTriggers.Enabled = v);
        p.Switch("Spam Influencer Cues", () => Routines.spamInfluencerCues.Enabled, v => Routines.spamInfluencerCues.Enabled = v);
        p.Text("Lobby Timer (seconds)", () => lobbyTimer, s => lobbyTimer = s, 9).Typing = Typing.Digits;
        p.Action("Show That Timer", "Set", () => PlayerTools.SetLobbyTimer(lobbyTimer)).From("seconds", s => lobbyTimer = s);
    }

    private static List<PlayerControl> Moved() => PlayerTools.All().Where(p => !p.AmOwner || !Routines.teleportSpammer.excludeSelf).ToList();

    // ---- room lock -------------------------------------------------------------------------------------------

    private static string RoomLockState()
    {
        RoomLockRoutine it = Routines.roomLock;
        return $"{it.BlockMode} {it.everyone} {it.GetRooms().Count} {it.RoomHasVent(it.room)} {PlayerTools.State()}";
    }

    private static readonly Page LockRoomPage = new("Room", p =>
    {
        foreach (SystemTypes room in Routines.roomLock.GetRooms())
        {
            SystemTypes r = room;
            p.Option(RoomLockRoutine.RoomName(r), () => Routines.roomLock.room == r, () => Routines.roomLock.room = r);
        }
    });

    private static void RoomLock(PageBuilder p)
    {
        p.Info(Routines.roomLock.BlockMode ? "Keeps players out of a room." : "Keeps players inside a room.");
        p.Switch("Room Lock", () => Routines.roomLock.Enabled, v => Routines.roomLock.Enabled = v);
        p.Switch("Keep Them Out Instead", () => Routines.roomLock.BlockMode, v => Routines.roomLock.BlockMode = v);

        List<SystemTypes> rooms = Routines.roomLock.GetRooms();
        if (rooms.Count == 0) p.Info("You can pick the room once the game starts.");
        else
        {
            if (!rooms.Contains(Routines.roomLock.room)) Routines.roomLock.room = rooms[0];
            p.Link("Room", LockRoomPage, () => RoomLockRoutine.RoomName(Routines.roomLock.room));
            if (!Routines.roomLock.BlockMode && !Routines.roomLock.RoomHasVent(Routines.roomLock.room)) p.Info("This room has no vent, so it can't be locked. Pick another one, or keep them out instead.");
        }

        p.Heading("Who");
        p.Switch("Everyone", () => Routines.roomLock.everyone, v => Routines.roomLock.everyone = v);
        if (Routines.roomLock.everyone) { p.Switch("Except You", () => Routines.roomLock.ExcludeSelf, v => Routines.roomLock.ExcludeSelf = v); return; }
        foreach (PlayerControl player in PlayerTools.All())
        {
            byte id = player.PlayerId;
            p.Check(PlayerTools.Name(player), () => Routines.roomLock.selected.Contains(id), v => { if (v) Routines.roomLock.selected.Add(id); else Routines.roomLock.selected.Remove(id); }).Mark = PlayerTools.ColorOf(player);
        }
    }

    // ---- votekick --------------------------------------------------------------------------------------------

    private static string VoteState() => PlayerTools.State() + Votes.GetVotesAgainstMe() + Votes.IsVotekickRejoinLoopRunning + (LoopStatus().Length > 0) + ForceHost.ForceHostRunning + string.Join(",", Others().Select(p => $"{Votes.GetVoteCount(p.Data.ClientId)}{Votes.HasVotedThisSession(p.Data.ClientId)}"));

    // What the votekick loop is doing, or how it ended.
    private static string LoopStatus()
        => Votes.IsVotekickRejoinLoopRunning || Platform.InLobbyOrGame ? PlayerTools.Plain(Votes.VotekickRejoinStatus ?? "") : "";

    // The host first, then by name.
    private static List<PlayerControl> Others() => PlayerTools.All().Where(p => !p.AmOwner)
        .OrderByDescending(PlayerTools.IsHost).ThenBy(PlayerTools.Name, StringComparer.OrdinalIgnoreCase).ToList();

    private static void Votekick(PageBuilder p)
    {
        p.Switch("Votekick Protection", () => Protection.Enabled, v => { Protection.Enabled = v; Cheats.preventVotekick = v; });
        p.Switch("Votekick Notifications", () => Votes.NotifyVotekickInfo, v => { Votes.NotifyVotekickInfo = v; Cheats.notifVotekick = v; });
        p.Switch("Rejoin After Disconnect", () => Votes.AutoRejoinEnabled, v => Votes.AutoRejoinEnabled = v);
        p.Action("Rejoin Lobby", "Rejoin", Votes.RejoinGame);

        p.Heading("Automation (patched)");
        p.Info("Rejoining over and over now hits the game's lobby-request limit, so these mostly don't work anymore. Kept anyway.");
        p.Switch("Votekick & Rejoin Loop", () => Votes.IsVotekickRejoinLoopRunning,
            v => { if (v) Votes.StartVotekickRejoinLoop(); else Votes.StopVotekickRejoinLoop(); });
        if (LoopStatus().Length > 0) p.Info("").GetText = LoopStatus;
        p.Action("Votekick Everyone Once", "Vote", Votes.VotekickAllNow);
        p.Switch("Force Host", () => ForceHost.ForceHostRunning,
            v => { if (v) ForceHost.StartForceHost(); else ForceHost.StopForceHost(); },
            "Keeps votekicking the host and rejoining until you become host.");

        p.Heading("Players");
        List<PlayerControl> others = Others();
        if (others.Count == 0) { p.Info("No other players in the lobby."); return; }
        p.Info($"Votes against you: {Votes.GetVotesAgainstMe()} of 3");
        foreach (PlayerControl player in others)
        {
            PlayerControl it = player;
            int id = it.Data.ClientId;
            bool voted = Votes.HasVotedThisSession(id);
            string note = $"{Votes.GetVoteCount(id)} of 3 votes{(PlayerTools.IsHost(it) ? ", host" : "")}{(voted ? ", you voted" : "")}";
            p.Action(PlayerTools.Name(it), voted ? "Voted" : "Vote", () => { if (PlayerTools.Here(it)) Votes.VotekickPlayer(it); }, note).Mark = PlayerTools.ColorOf(it);
        }
        p.Action("Vote Counts", "Reset", Votes.ResetTracking, "Only what this menu remembers.");
    }
}
