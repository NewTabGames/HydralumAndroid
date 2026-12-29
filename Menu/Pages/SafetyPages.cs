// Safety: Hydra's Protections, Anticheat, Blacklist (with the Whitelist) and Anti-Bot tabs.

using System.Linq;
using AmongUs.Data;
using HydraMenu.anticheat;
using HydraMenu.modules.host;
using UnityEngine;
using BotTab = HydraMenu.ui.sections.AntiBotSection;
using Mods = HydraMenu.modules.ModuleManager;

namespace HydralumMobile;

internal static class SafetyPages
{
    internal static Category Make() => new("Safety",
        new Page("Protections", Protections),
        new Page("Anticheat", AntiCheat),
        new Page("Blacklist", Blacklist_, () => $"{Blacklist.AutoDetect} {Blacklist.AutoKick} {Blacklist.Entries.Count} {Whitelist.Entries.Count} {PlayerTools.State()}"),
        new Page("Anti-Bot", AntiBot, AntiBotState));

    private static void Protections(PageBuilder p)
    {
        p.Switch("Force DTLS Encryption", () => Mods.forceDtls.Enabled, v => Mods.forceDtls.Enabled = v);
        p.Switch("Bypass Disconnect Penalties", () => Mods.bypassDisconnectPenalty.Enabled, v => Mods.bypassDisconnectPenalty.Enabled = v);
        p.Switch("Block Server Position Updates", () => Mods.blockServerTeleports.Enabled, v => Mods.blockServerTeleports.Enabled = v);
        p.Switch("Block Unauthorized System Updates", () => Mods.blockUnauthorizedUpdates.Enabled, v => Mods.blockUnauthorizedUpdates.Enabled = v, "Only does something while you're not the host.");
        p.Switch("Bypass Shapeshift Ratelimits", () => Mods.bypassShapeshiftRatelimits.Enabled, v => Mods.bypassShapeshiftRatelimits.Enabled = v).Host();
        p.Switch("Anti ReportDeadBody Crash", () => Mods.antiCrash.Enabled, v => Mods.antiCrash.Enabled = v);

        p.Heading("Anti Overload");
        p.Switch("Anti Overload", () => Mods.antiOverload.Enabled, v => Mods.antiOverload.Enabled = v);
        p.Switch("Block Large Game Messages", () => Mods.antiOverload.BlockLargeGameMessages, v => Mods.antiOverload.BlockLargeGameMessages = v);
        p.Switch("Block Invalid Game Data", () => Mods.antiOverload.BlockInvalidGameDataMessages, v => Mods.antiOverload.BlockInvalidGameDataMessages = v);
        p.Switch("Hardened Int Deserializer", () => Mods.antiOverload.HardenedPacketUIntDeserializer, v => Mods.antiOverload.HardenedPacketUIntDeserializer = v);
        p.Switch("Block VotingComplete Overload", () => Mods.antiOverload.BlockVotingCompleteOverload, v => Mods.antiOverload.BlockVotingCompleteOverload = v);

        p.Heading("Anti Kick");
        p.Switch("Anti Kick", () => Mods.antiKick.Enabled, v => Mods.antiKick.Enabled = v);
        p.Switch("Block Votekicks", () => Mods.antiKick.BlockVotekicks, v => Mods.antiKick.BlockVotekicks = v).Host();
        p.Switch("Block Host-Only RPC Kick", () => Mods.antiKick.BlockHostOnlyRpcExploit, v => Mods.antiKick.BlockHostOnlyRpcExploit = v);
    }

    private static readonly Page PunishPage = new("Punishment", p =>
    {
        foreach (Anticheat.Punishments pun in System.Enum.GetValues(typeof(Anticheat.Punishments)))
        {
            Anticheat.Punishments it = pun;
            p.Option(it.ToString(), () => Anticheat.punishment == it, () => Anticheat.punishment = it);
        }
    });

    private static void AntiCheat(PageBuilder p)
    {
        p.Switch("Hydra Anticheat", () => Anticheat.Enabled, v => Anticheat.Enabled = v);
        p.Switch("Block Door Close in Meeting", () => Anticheat.BlockDoorCloseInMeeting, v => Anticheat.BlockDoorCloseInMeeting = v);

        p.Heading("When a cheater is detected");
        p.Switch("Send Notification", () => Anticheat.sendNotification, v => Anticheat.sendNotification = v);
        p.Switch("Discard the RPC", () => Anticheat.discardRpc, v => Anticheat.discardRpc = v).Host();
        p.Link("Punishment", PunishPage, () => Anticheat.punishment.ToString()).Host();

        p.Heading("RPCs to check");
        foreach (var kv in Anticheat.RpcHandlers)
        {
            RpcCheck h = kv.Value;
            p.Switch(kv.Key.ToString(), () => h.Enabled, v => h.Enabled = v);
        }
    }

    private static void Blacklist_(PageBuilder p)
    {
        p.Switch("Auto-Flag", () => Blacklist.AutoDetect, v => { Blacklist.AutoDetect = v; Blacklist.Save(); }, "Turn off on modded servers.");
        p.Switch("Auto-Kick Flagged", () => Blacklist.AutoKick, v => { Blacklist.AutoKick = v; Blacklist.Save(); });
        p.Switch("Flag Spoofed Platform Data", () => Anticheat.CheckSpoofedPlatforms, v => Anticheat.CheckSpoofedPlatforms = v);
        p.Switch("Flag Illegal Cosmetics", () => Anticheat.CheckIllegalCosmetics, v => Anticheat.CheckIllegalCosmetics = v);
        p.Switch("Flag Sabotage in Meeting", () => Anticheat.FlagSabotageInMeeting, v => Anticheat.FlagSabotageInMeeting = v);
        p.Link("Whitelist", WhitelistPage, () => Whitelist.Entries.Count.ToString());

        p.Heading("Online");
        bool any = false;
        foreach (PlayerControl player in PlayerTools.All())
        {
            if (player.AmOwner) continue;
            any = true;
            PlayerControl it = player;
            if (Whitelist.IsWhitelisted(it)) { p.Info($"{PlayerTools.Name(it)} is whitelisted."); continue; }
            bool flagged = Blacklist.IsBlacklisted(it);
            p.Action(PlayerTools.Name(it), flagged ? "Unflag" : "Flag", () =>
            {
                if (!PlayerTools.Here(it)) return;
                if (Blacklist.IsBlacklisted(it)) Blacklist.RemovePlayer(it);
                else if (!Blacklist.AddManual(it)) MenuPlugin.Window.Say("Can't flag: no PUID or friend code.");
            }, flagged ? "Flagged" : null).Mark = PlayerTools.ColorOf(it);
        }
        if (!any) p.Info("No other players online.");

        p.Heading($"Flagged ({Blacklist.Entries.Count})");
        if (Blacklist.Entries.Count == 0) p.Info("Nothing flagged.");
        p.Action("Blacklist Files", "Edit", () => System.Diagnostics.Process.Start("explorer.exe", Blacklist.FOLDER_PATH));
        foreach (Blacklist.Entry entry in Blacklist.Entries.ToList())
        {
            Blacklist.Entry e = entry;
            string name = string.IsNullOrEmpty(e.Name) ? "(unknown)" : PlayerTools.Plain(e.Name);
            string note = (Whitelist.Contains(e.Puid, e.FriendCode) ? "Whitelisted - " : "") + (e.Auto ? "Auto" : "Manual") + (string.IsNullOrEmpty(e.Reason) ? "" : " - " + PlayerTools.Plain(e.Reason));
            p.Action(name, "Remove", () => Blacklist.Remove(e), note).Passes();
        }
    }

    private static string friendCode = "";

    private static readonly Page WhitelistPage = new("Whitelist", p =>
    {
        p.Info("The anticheat, Auto-Kick, Anti-Bot and Kick Low Levels leave these players alone.");
        p.Text("Friend Code", () => friendCode, v => friendCode = v, 40, null, "name#1234");
        p.Action("Add Friend Code", "Add", () =>
        {
            switch (Whitelist.AddFriendCode(friendCode))
            {
                case Whitelist.AddResult.Added: MenuPlugin.Window.Say("Added."); friendCode = ""; break;
                case Whitelist.AddResult.AlreadyAdded: MenuPlugin.Window.Say("Already whitelisted."); break;
                default: MenuPlugin.Window.Say("Type the full friend code, like name#1234."); break;
            }
        }).From("friend code", v => friendCode = v);

        p.Heading("Online");
        bool any = false;
        foreach (PlayerControl player in PlayerTools.All())
        {
            if (player.AmOwner) continue;
            any = true;
            PlayerControl it = player;
            p.Switch(PlayerTools.Name(it), () => Whitelist.IsWhitelisted(it), v => SetWhitelisted(it, v)).Passes().Mark = PlayerTools.ColorOf(it);
        }
        if (!any) p.Info("No other players online.");

        p.Heading($"Whitelisted ({Whitelist.Entries.Count})");
        if (Whitelist.Entries.Count == 0) p.Info("Nobody is whitelisted.");
        p.Action("Whitelist Files", "Edit", () => System.Diagnostics.Process.Start("explorer.exe", Blacklist.FOLDER_PATH));
        bool hide = DataManager.Settings.Gameplay.StreamerMode;
        foreach (Whitelist.Entry entry in Whitelist.Entries.ToList())
        {
            Whitelist.Entry e = entry;
            string code = string.IsNullOrEmpty(e.FriendCode) ? null : hide ? "Friend code hidden (streamer mode)" : PlayerTools.Plain(e.FriendCode);
            bool named = !string.IsNullOrEmpty(e.Name);
            p.Action(named ? PlayerTools.Plain(e.Name) : code ?? "(unknown)", "Remove", () => Whitelist.Remove(e), named ? code : null).Passes();
        }
    }, () => $"{Whitelist.Entries.Count} {string.Join("|", Whitelist.Entries.Select(e => e.Name))} {DataManager.Settings.Gameplay.StreamerMode} {PlayerTools.State()}");

    internal static void SetWhitelisted(PlayerControl player, bool on)
    {
        if (!PlayerTools.Here(player)) return;
        if (!on) Whitelist.RemovePlayer(player);
        else if (Whitelist.AddPlayer(player) == Whitelist.AddResult.Invalid) MenuPlugin.Window.Say("Can't whitelist: no PUID or friend code.");
    }

    private const int Batch = 25;
    private static int recordedShown = Batch;

    private static string AntiBotState()
    {
        AntiBot ab = Mods.antiBot;
        var recorded = ab.GetRecordedSnapshot();
        return $"{ab.NonHostAlert} {ab.LoadedCount > 0} {recorded.Count} {(recorded.Count > 0 ? recorded[0].puid : "")} {ab.GetCustomBotsSnapshot().Count} {recordedShown}";
    }

    private static string Blank(string s) => string.IsNullOrEmpty(s) ? "-" : s;

    private static void AntiBot(PageBuilder p)
    {
        AntiBot ab = Mods.antiBot;
        p.Switch("Anti-Bot", () => Mods.antiBot.Enabled, v =>
        {
            Mods.antiBot.Enabled = v;
            // Hydra's old window switches this back off when its own Anti-Bot tab is hidden.
            if (v) HydraMenu.Hydra.mainUI.showAntiBotTab = true;
        });
        p.Switch("Block Meetings at Match Start", () => Mods.antiBot.BlockMeetings, v => Mods.antiBot.BlockMeetings = v).Host();
        p.Switch("Kick Bots in Lobby", () => Mods.antiBot.KickBotsInLobby, v => Mods.antiBot.KickBotsInLobby = v, "Needs the bot list.").Host();
        p.Switch("Expose Bots in Chat", () => Mods.antiBot.NonHostAlert, v => Mods.antiBot.NonHostAlert = v, "While you're not the host: names each bot in chat so the host can kick them.");
        if (Mods.antiBot.NonHostAlert) p.Slider("Chat Alert Every", () => Mods.antiBot.NonHostAlertInterval, v => Mods.antiBot.NonHostAlertInterval = Mathf.Round(v), 5f, 10f, 1f, v => $"{v:F0} s");
        p.Info("").GetText = () => ab.GetStatusLine() + (ab.BannedThisSession > 0 ? $"  |  {ab.BannedThisSession} banned this session" : "");
        p.Action(ab.LoadedCount > 0 ? "Update Bot List" : "Download Bot List", "Get", ab.DownloadBotList).Id = "Bot List";

        var recorded = ab.GetRecordedSnapshot();
        p.Heading($"Recorded Players ({recorded.Count})");
        if (recorded.Count == 0) p.Info("No players recorded yet.");
        else
        {
            p.Action("Recorded list", "Clear", ab.ClearRecorded).Sure();
            foreach (RecordedPlayer r in recorded.Take(recordedShown))
            {
                if (r == null) continue;
                RecordedPlayer it = r;
                bool bot = ab.IsCustomBot(it.puid, it.friendCode);
                p.Action((bot ? "[Bot] " : "") + PlayerTools.Plain(it.name), bot ? "Un-bot" : "Add Bot",
                    () => { if (bot) ab.RemoveCustomBot(it.puid, it.friendCode); else ab.AddCustomBot(it); },
                    $"Level {(it.level > 0 ? it.level.ToString() : "?")}, {(string.IsNullOrEmpty(it.platform) ? "unknown platform" : it.platform)}, {BotTab.ColorName(it.colorId)}, seen {BotTab.Ago(it.seenTicks)}\nFC {Blank(it.friendCode)}\nPUID {Blank(it.puid)}")
                    .Mark = it.colorId >= 0 && it.colorId < Palette.PlayerColors.Length ? (Color)Palette.PlayerColors[it.colorId] : null;
            }
            if (recorded.Count > recordedShown) p.Action($"{recorded.Count - recordedShown} more", "Show more", () => recordedShown += Batch).Passes();
        }

        var custom = ab.GetCustomBotsSnapshot();
        p.Heading($"Custom Bots ({custom.Count})");
        if (custom.Count == 0) p.Info("None yet. Mark a recorded player with Add Bot.");
        else
        {
            p.Action("Custom bots", "Clear", ab.ClearCustomBots).Sure();
            foreach (RecordedPlayer b in custom)
            {
                if (b == null) continue;
                RecordedPlayer it = b;
                p.Action(string.IsNullOrEmpty(it.name) ? "(unnamed)" : PlayerTools.Plain(it.name), "Remove",
                    () => ab.RemoveCustomBot(it.puid, it.friendCode), $"FC {Blank(it.friendCode)}\nPUID {Blank(it.puid)}").Passes();
            }
        }
    }
}
