// Looks & Chat: the outfit library, the Hydralum global chat, and the in-game chat settings. Also the Spoofer tab of Settings.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using Mods = HydraMenu.modules.ModuleManager;
using HydraTools = HydraMenu.Utilities;
using Cheats = MalumMenu.CheatToggles;
using OutfitMgr = MalumMenu.OutfitManager;
using MalumOutfit = MalumMenu.MalumOutfit;
using Sniper = MalumMenu.MalumColorSniper;
using Avatar = MalumMenu.MalumAvatar;
using Chat = HydraMenu.HydralumChat;
using Translator = HydraMenu.ChatTranslator;
using ColorNamesOf = MalumMenu.OutfitsTab;
using Sender = MalumMenu.ChatSender;

namespace HydralumMobile;

internal static class LooksChatPages
{
    internal static Category Make() => new("Looks & Chat",
        new Page("Outfits", Outfits, () => $"{outfitsVersion} {PlayerTools.State()} {Cheats.colorSniper}"),
        ChatTab,
        new Page("Chat Settings", ChatSettings),
        LogPages.ChatLogTab());

    // ---- Spoofer (a tab of Settings) ---------------------------------------------------------------

    internal static Page SpooferTab() => new("Spoofer", Spoofer);

    private static readonly (string label, int value)[] Versions =
    {
        ("16.1.0", 50632950), ("17.1", 50643450), ("17.1.2", 50647000), ("17.2", 50645050), ("17.2.1", 50652900),
        ("17.2.2", 50653700), ("17.3", 50652400), ("17.4", 50656300), ("18.0", 50663350),
    };

    private static readonly (string guid, string name)[] ModRegs =
    {
        ("", "None"), ("446420cc-ce35-4c2f-8f5d-b14f84354421", "Endless Host Roles"),
        ("789bf6f3-41e4-439f-82d3-ed6d2d2fb710", "Town of Next"), ("9f21dfdc-1224-4322-af7b-63db54cea706", "Super New Roles"),
    };

    private static readonly Page VersionPage = new("Version", p =>
    {
        int current = Constants.GetBroadcastVersion();
        p.Option($"{Constants.AddressablesVersion} (current)", () => Mods.spoofVersion.spoofedVersion == current, () => Mods.spoofVersion.spoofedVersion = current);
        foreach (var (label, value) in Versions) { int v = value; p.Option(label, () => Mods.spoofVersion.spoofedVersion == v, () => Mods.spoofVersion.spoofedVersion = v); }
    }, () => $"{Mods.spoofVersion.spoofedVersion}");

    private static readonly Page ModRegPage = new("Mod Registration", p =>
    {
        foreach (var (guid, name) in ModRegs) { string g = guid; p.Option(name, () => CurrentModRegistration.ModRegistrationGuidString == g, () => CurrentModRegistration.ModRegistrationGuidString = g); }
    }, () => CurrentModRegistration.ModRegistrationGuidString ?? "");

    private static readonly Page PlatformPage = new("Platform", p =>
    {
        foreach (var plat in HydraMenu.modules.spoofer.SpoofDevice.SpoofablePlatforms)
        {
            var it = plat;
            p.Option(HydraMenu.modules.spoofer.SpoofDevice.PlatformName(it), () => Mods.spoofDevice.SpoofedPlatform == it, () => Mods.spoofDevice.SpoofedPlatform = it);
        }
    }, () => $"{Mods.spoofDevice.SpoofedPlatform}");

    private static string VersionName()
    {
        int v = Mods.spoofVersion.spoofedVersion;
        var found = System.Array.Find(Versions, x => x.value == v);
        return found.label ?? $"{Constants.AddressablesVersion} (current)";
    }

    private static void Spoofer(PageBuilder p)
    {
        p.Heading("Version");
        p.Switch("Version Spoofing", () => Mods.spoofVersion.Enabled, v => Mods.spoofVersion.Enabled = v);
        p.Link("Spoofed Version", VersionPage, VersionName);
        p.Switch("Use Modded Protocol", () => Mods.spoofVersion.UseModdedProtocol, v => Mods.spoofVersion.UseModdedProtocol = v);
        p.Link("Spoof Mod Registration", ModRegPage, () => System.Array.Find(ModRegs, m => m.guid == (CurrentModRegistration.ModRegistrationGuidString ?? "")).name ?? "None");

        p.Heading("Level");
        p.Switch("Level Spoofing", () => Mods.spoofLevel.Enabled, v => Mods.spoofLevel.Enabled = v);
        p.Text("Spoofed Level", () => Mods.spoofLevel.SpoofedLevel.ToString(), s => { if (long.TryParse(s, out long n)) Mods.spoofLevel.SpoofedLevel = HydraTools.ClampLevel(n); }, 10).Typing = Typing.Digits;
        p.Action("Send Level Update", "Send", () =>
        {
            if (PlayerControl.LocalPlayer == null) { MenuPlugin.Window.Say("Join a game first."); return; }
            PlayerControl.LocalPlayer.RpcSetLevel(Mods.spoofLevel.SpoofedLevel - 1);
            MenuPlugin.Window.Say($"Level changed to {Mods.spoofLevel.SpoofedLevel}.");
        });

        p.Heading("Platform");
        p.Switch("Platform Spoofing", () => Mods.spoofDevice.Enabled, v => Mods.spoofDevice.Enabled = v);
        p.Link("Spoofed Platform", PlatformPage, () => HydraMenu.modules.spoofer.SpoofDevice.PlatformName(Mods.spoofDevice.SpoofedPlatform));

        p.Heading("Mods");
        p.Switch("Spoof BetterAmongUs User", () => Mods.spoofBetterAmongUs.Enabled, v => Mods.spoofBetterAmongUs.Enabled = v);
    }

    // ---- Outfits ----------------------------------------------------------------------------------

    private static List<MalumOutfit> outfits;
    private static int outfitsVersion;
    private static string outfitName = "Outfit 1";
    private static byte cloneFrom = byte.MaxValue;

    internal static void Reload() { outfits = OutfitMgr.LoadAllOutfits(); outfitsVersion++; }
    private static List<MalumOutfit> Outfits_() { if (outfits == null) Reload(); return outfits; }

    private static readonly Page ClonePage = new("Clone from", p =>
    {
        bool any = false;
        foreach (PlayerControl player in PlayerTools.All())
        {
            if (player.AmOwner) continue;
            any = true;
            byte id = player.PlayerId;
            p.Option(PlayerTools.Name(player), () => cloneFrom == id, () => cloneFrom = id).Mark = PlayerTools.ColorOf(player);
        }
        if (!any) p.Info("No other players in the lobby.");
    }, PlayerTools.State);

    private static PlayerControl CloneTarget() => PlayerTools.All().FirstOrDefault(p => p.PlayerId == cloneFrom && !p.AmOwner);

    private static readonly Page SniperColorPage = new("Target color", p =>
    {
        foreach (var (name, id, shown) in PlayerTools.Colors()) p.Option(name, () => Cheats.colorSniperTargetColor == id, () => { Sniper.SetTargetColor(id); if (Cheats.colorSniper) Sniper.TrySnipeColor(); }).Mark = shown;
    });

    private static string rename = "";

    private static string CosmeticName(string id, string prefix)
    {
        if (string.IsNullOrEmpty(id) || id.Contains("Empty", StringComparison.OrdinalIgnoreCase)) return "None";
        return id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? id.Substring(prefix.Length) : id;
    }

    private static string OutfitColor(int id) => id >= 0 && id < ColorNamesOf.ColorNames.Length ? ColorNamesOf.ColorNames[id] : $"Color {id}";

    // Names to pick from, for people who'd rather not type.
    private static Page NamesPage(Action<string> pick) => new("Name", p =>
    {
        foreach (string name in ColorNamesOf.PresetTemplates) { string it = name; p.Option(it, () => false, () => pick(it)); }
    });

    private static readonly Page SaveNames = NamesPage(n => outfitName = n), RenameNames = NamesPage(n => rename = n);

    private static void Paste(Action<string> into)
    {
        string copied = GUIUtility.systemCopyBuffer;
        if (string.IsNullOrWhiteSpace(copied)) { MenuPlugin.Window.Say("Nothing is copied."); return; }
        copied = copied.Trim();
        into(copied.Length > 32 ? copied.Substring(0, 32) : copied);
    }

    private static Page OutfitPage(MalumOutfit outfit) => new(outfit.Name, p =>
    {
        p.Info($"Color: {OutfitColor(outfit.ColorId)}\nHat: {CosmeticName(outfit.HatId, "hat_")}\nSkin: {CosmeticName(outfit.SkinId, "skin_")}\nVisor: {CosmeticName(outfit.VisorId, "visor_")}\nPet: {CosmeticName(outfit.PetId, "pet_")}");
        p.Action("Equip", "Equip", () => MenuPlugin.Window.Say(OutfitMgr.ApplyOutfit(outfit) ? $"Equipped '{outfit.Name}'." : "Join a lobby to equip."));
        p.Action("Overwrite with Current", "Save", () =>
        {
            var u = OutfitMgr.CaptureCurrentOutfit(outfit.Name);
            if (u == null || !OutfitMgr.SaveOutfit(u)) { MenuPlugin.Window.Say("Couldn't save."); return; }
            Reload();
            MenuPlugin.Window.Back();
            MenuPlugin.Window.Say($"Updated '{outfit.Name}'.");
        }).Sure();

        p.Heading("Rename");
        p.Text("New Name", () => rename, v => rename = v, 32);
        p.Link("Pick a Name", RenameNames);
        p.Action("Rename", "Rename", () =>
        {
            if (rename.Trim().Length == 0) { MenuPlugin.Window.Say("Type a name first."); return; }
            if (!OutfitMgr.RenameOutfit(outfit.Name, rename)) { MenuPlugin.Window.Say("Couldn't rename."); return; }
            string now = rename.Trim();
            rename = "";
            Reload();
            MenuPlugin.Window.Back();
            MenuPlugin.Window.Say($"Renamed to '{now}'.");
        }).Also("Paste", () => Paste(v => rename = v));

        p.Heading("Delete");
        p.Action("Delete This Outfit", "Delete", () => { if (OutfitMgr.DeleteOutfit(outfit.Name)) { Reload(); MenuPlugin.Window.Back(); } }).Sure();
    });

    private static void Outfits(PageBuilder p)
    {
        p.Heading("Save current outfit");
        p.Text("Name", () => outfitName, v => outfitName = v, 32);
        p.Link("Pick a Name", SaveNames);
        p.Action("Name From", "Color", () =>
        {
            int color = 0;
            try { color = AmongUs.Data.DataManager.Player.Customization.Color; } catch { }
            PlayerControl me = PlayerControl.LocalPlayer;
            if (me != null && me.Data != null && me.Data.DefaultOutfit != null) color = me.Data.DefaultOutfit.ColorId;
            outfitName = $"{OutfitColor(color)} Look";
        }).Also("Paste", () => Paste(v => outfitName = v));
        p.Action("Save as Preset", "Save", () =>
        {
            var o = OutfitMgr.CaptureCurrentOutfit(outfitName);
            if (o != null && OutfitMgr.SaveOutfit(o)) { Reload(); MenuPlugin.Window.Say($"Saved '{o.Name}'."); }
            else MenuPlugin.Window.Say("Couldn't save.");
        });

        p.Heading("Clone from a player");
        p.Link("Player", ClonePage, () => { PlayerControl t = CloneTarget(); return t == null ? "Pick one" : PlayerTools.Name(t); });
        p.Action("Clone & Equip", "Equip", () =>
        {
            PlayerControl t = CloneTarget();
            if (t == null) { MenuPlugin.Window.Say("Pick a player first."); return; }
            var c = OutfitMgr.ClonePlayerOutfit(t, t.Data.PlayerName);
            if (c != null) { OutfitMgr.ApplyOutfit(c); MenuPlugin.Window.Say($"Equipped {PlayerTools.Name(t)}'s outfit."); }
        });
        p.Action("Clone & Save", "Save", () =>
        {
            PlayerControl t = CloneTarget();
            if (t == null) { MenuPlugin.Window.Say("Pick a player first."); return; }
            var c = OutfitMgr.ClonePlayerOutfit(t, t.Data.PlayerName);
            if (c != null && OutfitMgr.SaveOutfit(c)) { Reload(); MenuPlugin.Window.Say("Saved."); }
        });

        p.Heading("Color Sniper");
        p.Switch("Color Sniper", () => Cheats.colorSniper, v => Sniper.SetEnabled(v), "Grabs a color the moment it's free.");
        p.Switch("Only in Lobby", () => Cheats.colorSniperLobbyOnly, v => Cheats.colorSniperLobbyOnly = v);
        p.Link("Target Color", SniperColorPage, () => PlayerTools.Colors().FirstOrDefault(c => c.id == Cheats.colorSniperTargetColor).name ?? "?");
        p.Action("Claim It Now", "Claim", () => { Sniper.SetTargetColor(Cheats.colorSniperTargetColor); if (PlayerControl.LocalPlayer != null) PlayerControl.LocalPlayer.CmdCheckColor(Cheats.colorSniperTargetColor); });

        p.Heading("Tools");
        p.Action("Restore Default Avatar", "Restore", Avatar.RestoreAvatar);
        p.Switch("Wardrobe Overlay", () => Cheats.showWardrobeOverlay, v => { Cheats.showWardrobeOverlay = v; global::MalumMenu.MalumMenu.showWardrobeOverlay.Value = v; }, "Shows saved outfits on the inventory screen.");
        p.Slider("Wardrobe Overlay Size", () => Cheats.GetWindowScale("Wardrobe"), v => Cheats.WindowScales["Wardrobe"] = (float)Math.Round(v, 2), Cheats.MinWindowScale, Cheats.MaxWindowScale, 0.05f, v => $"{v:F2}x");
        p.Action("Outfit Files", "Edit", OutfitMgr.OpenOutfitsFolder);

        var list = Outfits_();
        p.Heading($"Saved Presets ({list.Count})");
        p.Action("Saved presets", "Refresh", Reload);
        if (list.Count == 0) p.Info("None yet. Save an outfit above.");
        foreach (MalumOutfit o in list)
        {
            if (o == null) continue;
            MalumOutfit it = o;
            p.Link(it.Name, OutfitPage(it), () => OutfitColor(it.ColorId));
        }
    }

    // ---- Chat (Hydralum global chat) --------------------------------------------------------------

    private const int FeedRows = 30;
    private static string chatInput = "";

    // Polling for messages and showing finished translations only happens while the page is open, as on PC.
    internal static readonly Page ChatTab = new("Chat", ChatPage, ChatState)
    {
        Tick = () => { if (Chat.Configured) { Chat.Tick(); Translator.ApplyFinished(); } }
    };

    private static readonly Page LanguagePage = new("Translate to", p =>
    {
        foreach (var (code, name) in Translator.Languages)
        {
            string it = code;
            p.Option(name, () => Translator.Language == it, () => Translator.Language = it);
        }
    });

    private static List<Chat.Message> Newest()
    {
        List<Chat.Message> all = Chat.Snapshot();
        return all.Skip(Math.Max(0, all.Count - FeedRows)).Reverse().ToList();
    }

    private static string ChatState()
    {
        var state = new System.Text.StringBuilder($"{Chat.Version} {Translator.Language}");
        foreach (Chat.Message m in Newest())
        {
            Translator.Entry t = Translator.Get(m.Key);
            state.Append(t == null ? '-' : t.Loading ? 'l' : t.Failed ? 'f' : t.Shown ? 's' : 'h');
        }
        return state.ToString();
    }

    private static string ChatStatus()
    {
        if (Chat.Sending) return "Sending...";
        if (Chat.Status.Length > 0) return PlayerTools.Plain(Chat.Status);
        double wait = Chat.CooldownLeft;
        return wait > 0.5 ? $"You can send again in {wait:F0} s." : "Messages disappear after 12 hours. Uses your Among Us username.";
    }

    private static void ChatPage(PageBuilder p)
    {
        if (!Chat.Configured) { p.Info("Chat isn't set up yet."); return; }

        p.Text("Message", () => chatInput, s => chatInput = s, Chat.MaxTextLength);
        p.Action("Send It", "Send", () =>
        {
            string error = Chat.Send(chatInput, HydraMenu.PresenceTracker.LocalPlayerName, PlayerTools.MyColorHex());
            if (error == null) chatInput = "";
            else MenuPlugin.Window.Say(PlayerTools.Plain(error));
        });
        p.Info("").GetText = ChatStatus;
        p.Switch("Enable Notifications", () => Chat.notificationsEnabled, v => Chat.notificationsEnabled = v);
        p.Link("Translate to", LanguagePage, () => Translator.LanguageName);

        List<Chat.Message> messages = Newest();
        p.Heading("Messages, newest first");
        if (messages.Count == 0) { p.Info("No messages in the last 12 hours. Say hi!"); return; }
        foreach (Chat.Message message in messages)
        {
            Chat.Message m = message;
            string time = DateTimeOffset.FromUnixTimeMilliseconds(m.Ts).ToLocalTime().ToString("h:mm tt", CultureInfo.InvariantCulture);
            string name = $"<color={LookTools.Readable(m.Color)}><b>{PlayerTools.Plain(m.Name)}</b></color> <size=75%>{time}</size>\n{PlayerTools.Plain(m.Text)}";

            // Nothing to translate in your own messages, or in ones with no words
            if (m.Uid == Chat.MyUid || !m.Text.Any(char.IsLetter)) { p.Info(name).Rich = true; continue; }
            Translator.Entry t = Translator.Get(m.Key);
            bool shown = t != null && t.Shown;
            string verb = t == null ? "Translate" : t.Loading ? "..." : t.Failed ? "Try again" : shown ? "Hide" : "Translate";
            p.Action(name, verb, () => Translator.Toggle(m), shown ? PlayerTools.Plain(t.Text) : null).Rich = true;
        }
    }

    // ---- Chat settings (Malum) --------------------------------------------------------------------

    private static string Interval(float seconds) => seconds >= 1f ? $"{seconds:0.#} s" : $"{seconds * 1000f:0.#} ms";

    private static void ChatSettings(PageBuilder p)
    {
        p.Heading("Chat sender");
        p.Text("Message", () => Sender.Message ?? "", s => Sender.Message = s, Sender.MaxLength);
        p.Action("Send Once", "Send", Sender.SendOnce);
        p.Switch("Spam", () => Sender.Spam, v => Sender.Spam = v, "Repeats the message on a timer.");
        // Each step of the bar multiplies, so the tiny intervals are as easy to pick as the long ones.
        float low = Mathf.Log(Sender.MinInterval), high = Mathf.Log(Sender.MaxInterval);
        p.Slider("Interval", () => (Mathf.Log(Mathf.Clamp(Sender.Interval, Sender.MinInterval, Sender.MaxInterval)) - low) / (high - low),
            v => Sender.Interval = Mathf.Exp(low + v * (high - low)), 0f, 1f, 0.005f, _ => Interval(Sender.Interval));
        p.Info("").GetText = () => !Sender.Spam ? "Spam is off." : string.IsNullOrWhiteSpace(Sender.Message) ? "Type a message to spam." : $"Spamming every {Interval(Sender.Interval)}.";

        p.Heading("Chat features");
        p.Switch("Enable Chat (anytime)", () => Cheats.enableChat, v => Cheats.enableChat = v);
        p.Switch("Bypass URL Block", () => Cheats.bypassUrlBlock, v => Cheats.bypassUrlBlock = v);
        p.Switch("Lower Rate Limits", () => Cheats.lowerRateLimits, v => Cheats.lowerRateLimits = v);
        p.Switch("Dark Mode Chat", () => Cheats.chatDarkMode, v => Cheats.chatDarkMode = v);

        p.Heading("Textbox");
        p.Switch("Unlock Extra Characters", () => Cheats.unlockCharacters, v => Cheats.unlockCharacters = v);
        p.Switch("Unlock Clipboard", () => Cheats.unlockClipboard, v => Cheats.unlockClipboard = v);
        p.Switch("Add Timestamps", () => Cheats.chatTimestamps, v => Cheats.chatTimestamps = v, "12 or 24 hours is in Settings > Config.");

        p.Heading("Chat tags");
        p.Switch("Show Tasks (X/Y)", () => Cheats.chatShowTasks, v => Cheats.chatShowTasks = v);
        p.Switch("Show Votekick Counter", () => Cheats.chatShowVK, v => Cheats.chatShowVK = v);
        p.Switch("Show Friend Code", () => Cheats.chatShowFriendCode, v => Cheats.chatShowFriendCode = v);
    }
}
