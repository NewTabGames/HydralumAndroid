// Visuals: Malum's ESP tab, Hydra's Visual tab, and the Radar and Replay sizes from Malum's window scales.

using UnityEngine;
using Cheats = MalumMenu.CheatToggles;
using Mods = HydraMenu.modules.ModuleManager;

namespace HydralumMobile;

internal static class VisualsPages
{
    internal static Category Make() => new("Visuals",
        new Page("Players", Players, () => $"{Cheats.visionRangeEsp}"),
        new Page("World", World),
        new Page("Tracers", Tracers),
        new Page("Map", Map),
        new Page("Replay", Replay),
        new Page("Screen", OnScreen));

    private static void Players(PageBuilder p)
    {
        p.Switch("See Player Info", () => Cheats.seePlayerInfo, v => Cheats.seePlayerInfo = v);
        p.Switch("See Roles", () => Cheats.seeRoles, v => Cheats.seeRoles = v);
        p.Switch("See Friend Code", () => Cheats.showFriendCode, v => Cheats.showFriendCode = v);
        p.Switch("Name Tag Colors", () => Cheats.nameTagColors, v => Cheats.nameTagColors = v);
        if (global::MalumMenu.PresenceTracker.IsLocalDev())
            p.Switch("Hide My [DEV] Tag", () => Cheats.hideMyDevTag, v => Cheats.hideMyDevTag = v, "Only on your own screen.");
        p.Switch("See Ghosts", () => Cheats.seeGhosts, v => Cheats.seeGhosts = v);
        p.Switch("See Vanished Phantoms", () => Cheats.seeVanishedPhantoms, v => Cheats.seeVanishedPhantoms = v);
        p.Switch("Chat Color Tags", () => Cheats.chatColorTags, v => Cheats.chatColorTags = v);
        p.Switch("Reveal Votes", () => Cheats.revealVotes, v => Cheats.revealVotes = v);
        p.Switch("Show Protections", () => Mods.showProtections.Enabled, v => Mods.showProtections.Enabled = v);
        p.Switch("Vision Range", () => Cheats.visionRangeEsp, v => Cheats.visionRangeEsp = v, "A circle for how far each player sees. Blue is crewmate, red is impostor.");
        if (Cheats.visionRangeEsp)
            p.Slider("Vision Range Opacity", () => Cheats.visionRangeOpacity, v => Cheats.visionRangeOpacity = Mathf.RoundToInt(v), 5f, 100f, 5f, Percent);

        p.Heading("Cooldowns");
        p.Switch("Impostor Kill", () => Cheats.killCooldownEsp, v => Cheats.killCooldownEsp = v);
        p.Switch("Guardian Angel Protect", () => Cheats.gaProtectCooldownEsp, v => Cheats.gaProtectCooldownEsp = v);
        p.Switch("Advanced Role Cooldown", () => Cheats.advancedRoleCooldownEsp, v => Cheats.advancedRoleCooldownEsp = v);
    }

    private static void World(PageBuilder p)
    {
        p.Switch("No Shadows", () => Cheats.noShadows, v => Cheats.noShadows = v);
        p.Switch("Vent ESP", () => Cheats.ventEsp, v => Cheats.ventEsp = v);
        p.Switch("Task Arrows", () => Cheats.taskArrows, v => Cheats.taskArrows = v);

        p.Heading("Camera");
        p.Switch("Zoom Out", () => Cheats.zoomOut, v => Cheats.zoomOut = v, "Pinch the screen with two fingers.");
        p.Switch("Spectate", () => Cheats.spectate, v => Cheats.spectate = v, closeAfter: true);
        p.Switch("Freecam", () => Cheats.freecam, v => Cheats.freecam = v);
    }

    private static void Tracers(PageBuilder p)
    {
        p.Heading("Lines to");
        p.Switch("Tracers: Crewmates", () => Cheats.tracersCrew, v => Cheats.tracersCrew = v);
        p.Switch("Tracers: Impostors", () => Cheats.tracersImps, v => Cheats.tracersImps = v);
        p.Switch("Tracers: Ghosts", () => Cheats.tracersGhosts, v => Cheats.tracersGhosts = v);
        p.Switch("Tracers: Dead Bodies", () => Cheats.tracersBodies, v => Cheats.tracersBodies = v);

        p.Heading("Look");
        p.Switch("Player Colors", () => Cheats.colorBasedTracers, v => Cheats.colorBasedTracers = v);
        p.Switch("Color by Distance", () => Cheats.distanceBasedTracers, v => Cheats.distanceBasedTracers = v);
        p.Switch("Hide Tracers in Lobby", () => Cheats.hideTracersInLobby, v => Cheats.hideTracersInLobby = v);
    }

    private static void Map(PageBuilder p)
    {
        p.Heading("Minimap");
        p.Switch("Map: Crewmates", () => Cheats.mapCrew, v => Cheats.mapCrew = v);
        p.Switch("Map: Impostors", () => Cheats.mapImps, v => Cheats.mapImps = v);
        p.Switch("Map: Ghosts", () => Cheats.mapGhosts, v => Cheats.mapGhosts = v);
        p.Switch("Map: Player Colors", () => Cheats.colorBasedMap, v => Cheats.colorBasedMap = v);

        p.Heading("Radar");
        p.Switch("Show Radar", () => Cheats.radar, v => Cheats.radar = v, "Tap a door on it to shut it, tap twice to keep it shut.");
        p.Switch("Radar: Bodies", () => Cheats.radarBodies, v => Cheats.radarBodies = v);
        p.Switch("Radar: Ghosts", () => Cheats.radarGhosts, v => Cheats.radarGhosts = v);
        p.Switch("Radar: Doors", () => Cheats.radarDoors, v => Cheats.radarDoors = v);
        p.Slider("Radar Size", () => Cheats.radarSize, v => Cheats.radarSize = Mathf.RoundToInt(v), 60f, 180f, 5f, Percent);
        p.Slider("Radar Opacity", () => Cheats.radarOpacity, v => Cheats.radarOpacity = Mathf.RoundToInt(v), 30f, 100f, 5f, Percent);
    }

    private static void Replay(PageBuilder p)
    {
        p.Switch("Show Replay", () => Cheats.replay, v => Cheats.replay = v);
        p.Switch("Record", () => Cheats.replayRecording, v => Cheats.replayRecording = v);
        p.Switch("Clear After Meeting", () => Cheats.replayClearAfterMeeting, v => Cheats.replayClearAfterMeeting = v);
        p.Slider("Replay Size", () => Cheats.replaySize, v => Cheats.replaySize = Mathf.RoundToInt(v), 60f, 180f, 5f, Percent);
        p.Slider("Replay Opacity", () => Cheats.replayOpacity, v => Cheats.replayOpacity = Mathf.RoundToInt(v), 30f, 100f, 5f, Percent);
    }

    private static void OnScreen(PageBuilder p)
    {
        p.Heading("Overlay");
        p.Switch("See Lobby Info", () => Cheats.seeLobbyInfo, v => Cheats.seeLobbyInfo = v);
        p.Switch("Show Ping", () => Cheats.showPing, v => Cheats.showPing = v);
        p.Switch("Show FPS", () => Cheats.showFps, v => Cheats.showFps = v);
        p.Switch("Show Clock", () => Cheats.showClock, v => Cheats.showClock = v, "Time and date.");

        p.Heading("Game");
        p.Text("Kill Button Text", () => Platform.KillText, v => Platform.KillText = v, 16, "Only on your own screen.", "KILL");
        p.Switch("Skip Shhh Animation", () => Mods.skipShhhAnimation.Enabled, v => Mods.skipShhhAnimation.Enabled = v);
        p.Switch("Skip Seeker Animation", () => Mods.noSeekerAnimation.Enabled, v => Mods.noSeekerAnimation.Enabled = v);
        p.Switch("Accurate Disconnect Reasons", () => Mods.accurateDisconnectReason.Enabled, v => Mods.accurateDisconnectReason.Enabled = v, "Shows why someone really left.");
    }

    private static string Percent(float v) => $"{v:F0}%";
}
