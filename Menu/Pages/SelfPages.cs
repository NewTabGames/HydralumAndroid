// Self: Malum's Self, Roles and Level tabs and Hydra's Self and Roles tabs, sorted by what they do.
// Getters check for null instead of relying on catch: they run several times a second while the page is open.

using System;
using System.Collections.Generic;
using System.Linq;
using AmongUs.Data;
using AmongUs.GameOptions;
using HydraMenu.modules.self;
using UnityEngine;
using Cheats = MalumMenu.CheatToggles;
using HydraMain = HydraMenu.Hydra;
using HydraTools = HydraMenu.Utilities;
using Malum = MalumMenu.Utils;
using Mods = HydraMenu.modules.ModuleManager;
using SelfTab = MalumMenu.MovementTab;

namespace HydralumMobile;

internal static class SelfPages
{
    internal static Category Make() => new("Self",
        new Page("General", General),
        new Page("Movement", Movement, () => $"{Physics != null} {IsGhost}"),
        new Page("Teleport", Teleport, () => $"{Me != null} {Malum.GetCurrentMapID()}"),
        new Page("Tasks", Tasks, TaskState),
        new Page("Abilities", Abilities),
        new Page("Appearance", Appearance, () => $"{Malum.isHost}"),
        new Page("Account", Account, AccountState),
        new Page("Level", Level, () => $"{Malum.isHost}", visible: () => Cheats.showLevelTab));

    private static PlayerControl Me => PlayerControl.LocalPlayer;
    private static PlayerPhysics Physics => Me != null && Me.Data != null ? Me.MyPhysics : null;
    private static bool IsGhost => Me != null && Me.Data != null && Me.Data.IsDead;

    // ---- General ---------------------------------------------------------------------------------------------

    private static void General(PageBuilder p)
    {
        p.Switch("Invisibility", () => Cheats.invisibility, v => Cheats.invisibility = v, "Teleports you off the map.");
        p.Switch("Become Immortal", () => Mods.immortality.Enabled, v => Mods.immortality.Enabled = v);
        p.Switch("Unlimited Meetings", () => Mods.unlimitedMeetings.Enabled, v => Mods.unlimitedMeetings.Enabled = v);
        p.Switch("Set Fake Alive", () => Cheats.setFakeAlive, v => Cheats.setFakeAlive = v);
        p.Switch("Bypass Comms Sabotage", () => Cheats.bypassComms, v => Cheats.bypassComms = v);
        p.Switch("Always Show Task Animations", () => Mods.alwaysShowTaskAnimations.Enabled, v => Mods.alwaysShowTaskAnimations.Enabled = v);
        p.Switch("Rejoin After Game End", () => Mods.autoRejoinGame.Enabled, v => Mods.autoRejoinGame.Enabled = v);
        p.Switch("Update Stats in Freeplay", () => Mods.updateStatsFreeplay.Enabled, v => Mods.updateStatsFreeplay.Enabled = v);
        p.Action("Murder Myself", "Murder", SelfTab.MurderMyself, "Requires Impostor.");
        p.Action("Leave Game", "Leave", PlayerTools.Leave).Sure();
    }

    // ---- Movement --------------------------------------------------------------------------------------------

    private static void Movement(PageBuilder p)
    {
        if (Physics == null) p.Info("Join a game to change your speed.");
        else
        {
            bool ghost = IsGhost;
            p.Slider(ghost ? "Ghost Speed" : "Speed",
                () => ghost ? Physics.GhostSpeed : Physics.Speed,
                v => { if (ghost) Physics.GhostSpeed = v; else Physics.Speed = v; Malum.SnapSpeedToDefault(0.05f, ghost); },
                0f, 20f, 0.1f,
                v => Malum.IsSpeedDefault(ghost) ? $"{v:F1} (default)" : $"{v:F1}").Id = "Speed";
            p.Action("Default Speed", "Reset", () =>
            {
                if (ghost) Physics.GhostSpeed = Malum.DefaultGhostSpeed; else Physics.Speed = Malum.DefaultSpeed;
            });
        }

        p.Heading("Moving");
        p.Switch("NoClip", () => Cheats.noClip, v => Cheats.noClip = v);
        p.Switch("Invert Controls", () => Cheats.invertControls, v => Cheats.invertControls = v);
        p.Switch("Move In Vents", () => Mods.moveInVents.Enabled, v => Mods.moveInVents.Enabled = v);
        p.Switch("No Ladder Cooldown", () => Mods.noLadderCooldown.Enabled, v => Mods.noLadderCooldown.Enabled = v);
        p.Switch("No Zipline Cooldown", () => Mods.noZiplineCooldown.Enabled, v => Mods.noZiplineCooldown.Enabled = v);
    }

    // ---- Teleport --------------------------------------------------------------------------------------------

    private static void Teleport(PageBuilder p)
    {
        p.Action("To a Player", "Pick", () => Cheats.teleportPlayer = true, closeAfter: true);
        p.Switch("To Where You Tap", () => Cheats.teleportCursor, v => Cheats.teleportCursor = v, "Tap the map with two fingers at once.");
        p.Switch("Use SnapTo RPC", () => Cheats.useSnapToRpc, v => Cheats.useSnapToRpc = v);

        p.Heading("Locations");
        if (Me == null) { p.Info("Join a game to teleport."); return; }
        foreach (KeyValuePair<string, Vector2> place in global::MalumMenu.MalumTeleport.GetTeleportLocations())
        {
            Vector2 at = place.Value;
            p.Action(place.Key, "Go", () => global::MalumMenu.MalumTeleport.TeleportTo(at));
        }
    }

    // ---- Tasks -----------------------------------------------------------------------------------------------

    private static void Tasks(PageBuilder p)
    {
        p.Action("Complete All Tasks", "Complete", () => Cheats.completeMyTasks = true);

        p.Heading("Automatic");
        p.Switch("Auto Complete Tasks", () => Cheats.autoCompleteTasks, v => Cheats.autoCompleteTasks = v);
        p.Switch("Not if Taskbar Updates = Always", () => Cheats.autoCompleteNoAlwaysUpdates, v => Cheats.autoCompleteNoAlwaysUpdates = v);
        p.Slider("Start Delay", () => Cheats.autoCompleteDelay, v => Cheats.autoCompleteDelay = v, 0f, 60f, 0.5f, v => $"{v:0.#} s");
        p.Slider("Time Between Tasks", () => Cheats.autoCompleteInterval, v => Cheats.autoCompleteInterval = v, 0f, 20f, 0.5f, v => $"{v:0.#} s");

        p.Heading("Your tasks");
        if (Me == null || Me.myTasks == null) { p.Info("Join a game to see tasks."); return; }
        ListTasks(p, Me);

        p.Heading("Everyone else");
        bool any = false;
        foreach (PlayerControl player in PlayerControl.AllPlayerControls)
        {
            if (!HasTasks(player) || player == Me) continue;
            any = true;
            PlayerControl of = player;
            p.Link(of.Data.PlayerName, new Page(of.Data.PlayerName, page => { if (HasTasks(of)) ListTasks(page, of); }, TaskState),
                () => HasTasks(of) ? TaskCount(of) : "");
        }
        if (!any) p.Info("No one else has tasks right now.");
    }

    private static bool HasTasks(PlayerControl player)
        => player != null && player.Data != null && player.Data.Role != null && !string.IsNullOrEmpty(player.Data.PlayerName) && player.myTasks != null;

    private static void ListTasks(PageBuilder p, PlayerControl player)
    {
        bool any = false;
        foreach (PlayerTask task in player.myTasks)
        {
            if (!IsRealTask(task)) continue;
            string text = TaskText(task);
            if (text == null) continue;
            any = true;
            PlayerTask it = task;
            if (it.IsComplete) p.Info($"{text}  -  done");
            else if (player == Me) p.Action(text, "Complete", () => { if (it != null) Malum.CompleteTask(it); });
            else p.Info(text);
        }
        if (!any) p.Info("No tasks.");
    }

    // Sabotages are tasks too, as far as the game is concerned.
    private static bool IsRealTask(PlayerTask task) => task != null && task.TaskType is not (TaskTypes.ResetReactor or TaskTypes.RestoreOxy
        or TaskTypes.FixLights or TaskTypes.FixComms or TaskTypes.ResetSeismic or TaskTypes.StopCharles or TaskTypes.MushroomMixupSabotage);

    // Null for the hints the game keeps in the task list ("You're dead...", "Sabotage and kill everyone").
    private static string TaskText(PlayerTask task)
    {
        var builder = new Il2CppSystem.Text.StringBuilder();
        task.AppendTaskText(builder);
        string text = System.Text.RegularExpressions.Regex.Replace(builder.ToString(), "<.*?>", "").Replace("\n", " ").Trim();
        return text.Length == 0 || text.Contains("You're dead") || text.Contains("Sabotage and kill") ? null : text;
    }

    private static string TaskCount(PlayerControl player)
    {
        int done = 0, all = 0;
        foreach (PlayerTask task in player.myTasks)
        {
            if (!IsRealTask(task)) continue;
            all++;
            if (task.IsComplete) done++;
        }
        return $"{done}/{all}";
    }

    private static string TaskState()
    {
        if (!HasTasks(Me)) return "none";
        var state = new System.Text.StringBuilder(TaskCount(Me));
        foreach (PlayerControl player in PlayerControl.AllPlayerControls)
            if (HasTasks(player)) state.Append(' ').Append(player.PlayerId);
        return state.ToString();
    }

    // ---- Abilities -------------------------------------------------------------------------------------------

    private static RoleTypes chosenRole = RoleTypes.Crewmate;

    private static readonly Page RolePage = new("Role", p =>
    {
        foreach (RoleTypes role in global::MalumMenu.MalumHost.AssignableRoles)
        {
            RoleTypes r = role;
            p.Option(Malum.GetRoleDisplayName(r), () => chosenRole == r, () => chosenRole = r);
        }
    });

    private static void Abilities(PageBuilder p)
    {
        p.Heading("Change role");
        p.Link("Role", RolePage, () => Malum.GetRoleDisplayName(chosenRole));
        p.Action("Become This Role", "Apply", () => global::MalumMenu.MalumRoles.ChangeRole(chosenRole), "Only you see it, unless you're the host.");
        p.Switch("Set Fake Role", () => Cheats.setFakeRole, v => Cheats.setFakeRole = v, "Opens the game's role list.", closeAfter: true);

        p.Heading("Impostor");
        p.Switch("Kill Reach", () => Cheats.killReach, v => Cheats.killReach = v);
        p.Switch("Allow Tasks", () => Cheats.impostorTasks, v => Cheats.impostorTasks = v, "Finishing them only counts if you're the host.");
        p.Switch("No Sabotage Cooldown", () => Mods.noSabotageCooldown.Enabled, v => Mods.noSabotageCooldown.Enabled = v);
        p.Switch("Sabotage From Vents", () => Mods.unlockSabotageButton.SabotageInVents, v => Mods.unlockSabotageButton.SabotageInVents = v);

        p.Heading("No kill checks");
        p.Switch("No Kill Checks", () => Mods.noKillChecks.Enabled, v => Mods.noKillChecks.Enabled = v, "Turns on the options below.");
        p.Switch("Kill Other Impostors", () => Mods.noKillChecks.KillOtherImpostors, v => Mods.noKillChecks.KillOtherImpostors = v);
        p.Switch("Kill While Vanished", () => Mods.noKillChecks.KillAsPhantom, v => Mods.noKillChecks.KillAsPhantom = v);
        p.Switch("No Kill Cooldown", () => Mods.noKillChecks.NoKillCooldown, v => Mods.noKillChecks.NoKillCooldown = v).Host();
        p.Switch("Kill Ghosts", () => Mods.noKillChecks.KillGhosts, v => Mods.noKillChecks.KillGhosts = v).Host();
        p.Switch("Kill Vented Players", () => Mods.noKillChecks.KillVentedPlayers, v => Mods.noKillChecks.KillVentedPlayers = v).Host();

        p.Heading("Shapeshifter");
        p.Switch("No Shapeshift Animation", () => Cheats.noShapeshiftAnim, v => Cheats.noShapeshiftAnim = v);
        p.Switch("Endless Shapeshift", () => Cheats.endlessSsDuration, v => Cheats.endlessSsDuration = v);
        p.Switch("No Shapeshift Cooldown", () => Cheats.noShapeshiftCooldown, v => Cheats.noShapeshiftCooldown = v,
            "Works normally as host. Otherwise it's broken: shifting again while the cooldown still runs kicks the player you shift into.");

        p.Heading("Phantom");
        p.Switch("Endless Vanish", () => Mods.phantomVanish.EndlessDuration, v => Mods.phantomVanish.EndlessDuration = v);
        p.Switch("No Vanish Cooldown", () => Mods.phantomVanish.NoCooldown, v => Mods.phantomVanish.NoCooldown = v);

        p.Heading("Seeker");
        p.Switch("Always Show Seeker Map", () => Cheats.seekerMap, v => Cheats.seekerMap = v);
        p.Switch("Always Show Alert Pings", () => Cheats.seekerPings, v => Cheats.seekerPings = v);
        p.Switch("Can Vent As Seeker", () => Cheats.seekerVent, v => Cheats.seekerVent = v, "Easy for others to notice.");

        p.Heading("Engineer");
        p.Switch("Endless Vent Time", () => Cheats.endlessVentTime, v => Cheats.endlessVentTime = v);
        p.Switch("No Vent Cooldown", () => Cheats.noVentCooldown, v => Cheats.noVentCooldown = v);

        p.Heading("Scientist");
        p.Switch("Endless Battery", () => Cheats.endlessBattery, v => Cheats.endlessBattery = v);
        p.Switch("No Vitals Cooldown", () => Cheats.noVitalsCooldown, v => Cheats.noVitalsCooldown = v);

        p.Heading("Tracker");
        p.Switch("Endless Tracking", () => Cheats.endlessTracking, v => Cheats.endlessTracking = v);
        p.Switch("No Track Delay", () => Cheats.noTrackingDelay, v => Cheats.noTrackingDelay = v);
        p.Switch("No Track Cooldown", () => Cheats.noTrackingCooldown, v => Cheats.noTrackingCooldown = v);
        p.Switch("Track Reach", () => Cheats.trackReach, v => Cheats.trackReach = v);

        p.Heading("Detective");
        p.Switch("Interrogate Reach", () => Cheats.interrogateReach, v => Cheats.interrogateReach = v);
        p.Switch("No Interrogate Cooldown", () => Cheats.noInterrogateCooldown, v => Cheats.noInterrogateCooldown = v);
        p.Switch("Auto Body Location", () => Cheats.autoDetectiveLocation, v => Cheats.autoDetectiveLocation = v, "Fills in the room where a victim died in your notes.");
        p.Switch("Max Suspect Limit", () => Cheats.maxSuspects, v => Cheats.maxSuspects = v);

        p.Heading("Guardian Angel");
        p.Switch("Infinite Protection Range", () => Cheats.gaInfiniteRange, v => Cheats.gaInfiniteRange = v);
        p.Switch("Don't Protect Impostors", () => Cheats.gaIgnoreImpostors, v => Cheats.gaIgnoreImpostors = v);
        p.Switch("No Protect Cooldown", () => Cheats.gaNoCooldown, v => Cheats.gaNoCooldown = v).Host();

        p.Heading("Influencer");
        p.Switch("Influencer Reach", () => Cheats.spiritGuideReach, v => Cheats.spiritGuideReach = v);

        p.Heading("Judge");
        p.Switch("Overrule Without Tasks", () => Cheats.judgeNoTasks, v => Cheats.judgeNoTasks = v);
        p.Switch("Judge Immune", () => Cheats.judgeImmune, v => Cheats.judgeImmune = v).Host();

        p.Heading("Ghost");
        p.Switch("Fix Sabotages While Dead", () => Cheats.ghostFixSabotage, v => Cheats.ghostFixSabotage = v);
        p.Switch("Vote While Dead", () => Cheats.voteWhileDead, v => Cheats.voteWhileDead = v).Host();
    }

    // ---- Appearance ------------------------------------------------------------------------------------------

    private static readonly Page PatternPage = new("Pattern", p =>
    {
        for (int i = 0; i < SelfTab.HandPatterns.Length; i++)
        {
            int index = i;
            p.Option(SelfTab.HandPatterns[i], () => Cheats.handAnimPattern == index, () => Cheats.handAnimPattern = index);
        }
    });

    private const byte HandsOnMe = 255;

    private static readonly Page TargetPage = new("Target", p =>
    {
        p.Option("You", () => Cheats.handAnimTargetId == HandsOnMe, () => Cheats.handAnimTargetId = HandsOnMe);
        foreach (PlayerControl player in PlayerControl.AllPlayerControls)
        {
            if (player == null || player.Data == null || player.Data.Disconnected || player.AmOwner) continue;
            byte id = player.PlayerId;
            p.Option(player.Data.PlayerName, () => Cheats.handAnimTargetId == id, () => Cheats.handAnimTargetId = id);
        }
    }, TaskPlayers);

    // Changes when someone joins or leaves.
    private static string TaskPlayers()
    {
        var ids = new System.Text.StringBuilder();
        foreach (PlayerControl player in PlayerControl.AllPlayerControls)
            if (player != null && player.Data != null && !player.Data.Disconnected) ids.Append(player.PlayerId).Append(' ');
        return ids.ToString();
    }

    private static string TargetName()
    {
        if (Cheats.handAnimTargetId == HandsOnMe) return "You";
        foreach (PlayerControl player in PlayerControl.AllPlayerControls)
            if (player != null && player.Data != null && player.PlayerId == Cheats.handAnimTargetId) return player.Data.PlayerName;
        return "Player left";
    }

    private static void Appearance(PageBuilder p)
    {
        p.Heading("Avatar");
        p.Action("Random Avatar", "Randomize", RandomAvatar);
        p.Action("Random Color", "Randomize", () =>
        {
            if (Me == null) { MenuPlugin.Window.Say("Join a game first."); return; }
            Me.CmdCheckColor((byte)HydraTools.GetRandomUnusedColor());
        });
        p.Action("Your Own Avatar", "Restore", RestoreAvatar);

        p.Heading("Disco");
        float max = Malum.isHost ? 100f : 7f;
        if (Cheats.discoSpeed > max) Cheats.discoSpeed = max;
        p.Switch("Disco", () => Cheats.disco, v => Cheats.disco = v);
        p.Slider("Disco Speed", () => Cheats.discoSpeed, v => Cheats.discoSpeed = v, 1f, max, 1f, v => $"{v:F0} colors/s",
            Malum.isHost ? null : "As host you can go above 7.");

        p.Heading("Hand animation");
        p.Switch("Hand Animation", () => Cheats.handAnimEnabled, v => Cheats.handAnimEnabled = v, "Everyone sees it.");
        p.Link("Pattern", PatternPage, () => SelfTab.HandPatterns[Mathf.Clamp(Cheats.handAnimPattern, 0, SelfTab.HandPatterns.Length - 1)]);
        p.Link("Target", TargetPage, TargetName);
        p.Slider("Hand Speed", () => Cheats.handAnimSpeed, v => Cheats.handAnimSpeed = v, 0.5f, 8f, 0.1f, v => $"{v:F1}x",
            "Above about 1.3x it looks choppy on other people's screens.");
        p.Slider("Hand Radius", () => Cheats.handAnimRadius, v => Cheats.handAnimRadius = v, 0.2f, 3.5f, 0.1f, v => $"{v:F1}");
    }

    private static void RandomAvatar()
    {
        bool online = AmongUsClient.Instance != null && AmongUsClient.Instance.AmConnected && Me != null;
        HydraTools.RandomizePlayer(online);
        MenuPlugin.Window.Say(online ? "Your avatar has been randomized for this game." : "Your name and avatar have been randomized.");
    }

    private static void RestoreAvatar()
    {
        if (Me == null) { MenuPlugin.Window.Say("Join a game first."); return; }
        var own = DataManager.Player.Customization;
        Me.CmdCheckColor(own.Color);
        Me.RpcSetHat(own.Hat);
        Me.RpcSetVisor(own.Visor);
        Me.RpcSetSkin(own.Skin);
        Me.RpcSetPet(own.Pet);
    }

    // ---- Account ---------------------------------------------------------------------------------------------

    private const int FriendCodeMax = 32, FriendCodeAccepted = 10;

    private static readonly Page CodeColorPage = new("Friend code color", p =>
    {
        foreach (var (name, hex) in SelfTab.FriendCodeColors)
            p.Option(name, () => HasCodeColor(hex), () => SelfTab.SetFriendCodeColor(hex));
    });

    private static readonly Page CodeNumbersPage = new("Friend code numbers", p =>
    {
        foreach (var (name, tag) in SelfTab.FriendCodeEndings)
            p.Option(name, () => HasCodeEnding(tag), () => SelfTab.SetFriendCodeEnding(tag));
    });

    private static string Code => Cheats.customFriendCode ?? "";
    private static bool HasCodeColor(string hex) => hex == null ? !Code.StartsWith("<#") : Code.StartsWith($"<#{hex}>", StringComparison.OrdinalIgnoreCase);
    private static bool HasCodeEnding(string tag) => tag == null
        ? !SelfTab.FriendCodeEndings.Any(e => e.tag != null && Code.EndsWith(e.tag, StringComparison.OrdinalIgnoreCase))
        : Code.EndsWith(tag, StringComparison.OrdinalIgnoreCase);

    private static readonly List<BlockedBy.Entry> blocked = new();

    private static string AccountState() => $"{BlockedBy.Get(blocked)} {blocked.Count} {Code.Length > FriendCodeAccepted}";

    private static void Account(PageBuilder p)
    {
        p.Action("Unlock All Achievements", "Unlock", () =>
        {
            global::MalumMenu.AchievementUnlocker.UnlockAll();
            MenuPlugin.Window.Say("Sent for your Among Us account. Google Play doesn't accept them from Hydralum.");
        });

        p.Heading("Custom friend code");
        p.Switch("Use Custom Friend Code", () => Cheats.useCustomFriendCode, v => Cheats.useCustomFriendCode = v, "New accounts only.");
        p.Text("Friend Code", () => Code, s => Cheats.customFriendCode = s, FriendCodeMax);
        p.Link("Color", CodeColorPage, () => SelfTab.FriendCodeColors.FirstOrDefault(c => HasCodeColor(c.hex)).name ?? "Custom");
        p.Link("Numbers", CodeNumbersPage, () => SelfTab.FriendCodeEndings.FirstOrDefault(e => HasCodeEnding(e.tag)).name ?? "Show");
        // The game shows friend codes with the same text system this menu uses, so this is the real thing.
        Row preview = p.Info("-");
        preview.Rich = true;
        preview.GetText = () => Code.Length == 0 ? "In game: -" : $"In game: {Code.ToLowerInvariant()}#1234";
        p.Info("").GetText = () => Code.Length > FriendCodeAccepted
            ? $"{Code.Length} of {FriendCodeAccepted} characters. That's too long, the server will reject it."
            : $"{Code.Length} of {FriendCodeAccepted} characters. Colors and tags count too.";

        p.Heading("Who blocked you");
        BlockedBy.State state = BlockedBy.Get(blocked);
        if (state == BlockedBy.State.Unavailable) p.Info("Your account can't use the friends list.");
        else if (state == BlockedBy.State.NotLoaded) p.Info("Not loaded yet.");
        else if (blocked.Count == 0) p.Info("No one has blocked you.");
        else
        {
            foreach (BlockedBy.Entry entry in blocked.ToArray())
            {
                string code = entry.FriendCode.Length > 0 ? entry.FriendCode : "(no friend code)";
                string name = BlockedBy.NameInLobby(entry);
                p.Action(name == null ? code : $"{code} ({name}, in this lobby)", "Copy",
                    () => Copy($"{entry.FriendCode} {entry.Puid}".Trim(), $"Copied {code}."),
                    $"PUID: {(entry.Puid.Length > 0 ? entry.Puid : "unknown")}");
            }
            p.Action("All of them", "Copy", () => Copy(string.Join("\n", blocked.Select(e => $"{e.FriendCode} {e.Puid}".Trim())), $"Copied {blocked.Count} player(s)."));
        }
    }

    private static void Copy(string text, string message)
    {
        GUIUtility.systemCopyBuffer = text;
        MenuPlugin.Window.Say(message);
    }

    // ---- Level (hidden unless it's switched on in Malum's Config tab, as on PC) ----------------------------------

    private static void Level(PageBuilder p)
    {
        p.HostPage();

        p.Heading("Shield method");
        p.Switch("Shield Method", () => Cheats.levelStrobe, v => Cheats.levelStrobe = v);
        p.Slider("Kills Per Second", () => Cheats.levelKillsPerSecond, v => Cheats.levelKillsPerSecond = v,
            1f, global::MalumMenu.MalumLevelStrobe.MaxKillsPerSecond, 1f, v => $"{v:F0}", "The more fps you have, the quicker you can kill.");

        p.Heading("Auto loop");
        p.Switch("Auto Loop", () => Cheats.levelLoop, v => Cheats.levelLoop = v, "Start it as the host of a private lobby.");
        p.Slider("Shield Per Cycle", () => Cheats.levelLoopDuration, v => Cheats.levelLoopDuration = v,
            global::MalumMenu.MalumLevelLoop.MinDuration, global::MalumMenu.MalumLevelLoop.MaxDuration, 1f, v => $"{v:F0} s");
    }
}
