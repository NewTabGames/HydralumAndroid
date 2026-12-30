// Settings: the menu's own options, plus Config (profiles), Logging, Console, Themes, the old menus' own
// options, Stuff and Info.

using System;
using System.Collections.Generic;
using System.Linq;
using Cheats = MalumMenu.CheatToggles;
using HydraConfig = HydraMenu.Hydra;
using Lobbies = MalumMenu.LobbyHistory;
using Players = MalumMenu.PlayerHistory;
using Profiles = MalumMenu.ProfileManager;
using LobbyEntry = MalumMenu.LobbyEntry;
using PlayerEntry = MalumMenu.PlayerEntry;
using MalumRoot = MalumMenu.MalumMenu;
using Fps = MalumMenu.FpsUnlocker;
using Presets = HydraMenu.ui.sections.ThemesSection;
using ThemeStore = HydraMenu.CustomThemeStore;
using BlankName = HydraMenu.InvisibleName;
using UnityEngine;

namespace HydralumMobile;

internal static class SettingsPages
{
    internal static Category Make() => new("Settings",
        new Page("Menu", Menu, SignInNote),
        new Page("Config", Config, () => $"{HydraConfig.config.currentConfig} {string.Join(",", HydraConfig.config.configList)} {Profiles.CurrentProfile} {Profiles.Profiles.Count}"),
        new Page("Logging", Logging, () => $"{Lobbies.Entries.Count} {Players.Entries.Count}"),
        LogPages.ConsoleTab(),
        ErrorPages.ErrorsTab(),
        new Page("Themes", Themes, () => $"{LookTools.Theme} {LookTools.Rainbow} {saved.Count} {gradientCount}") { Tick = ReadSaved },
        LooksChatPages.SpooferTab(),
        new Page("Stuff", Stuff, () => $"{Cheats.fuckPlayer} {PlayerTools.State()}", () => Cheats.showStuffTab),
        new Page("Info", Info));

    // ---- Menu ------------------------------------------------------------------------------------

    private static readonly (string name, float factor)[] Sizes =
    {
        ("Tiny", 0.5f), ("Extra small", 0.6f), ("Small", Style.FullFrom), ("Normal", 0.88f), ("Large", 1f), ("Extra large", 1.14f)
    };

    private static readonly (string name, float factor)[] TextSizes =
    {
        ("Small", 0.85f), ("Normal", 1f), ("Large", 1.2f), ("Extra large", 1.4f)
    };

    // Every kind of menu there is, in the order they're listed.
    private static readonly (string name, MenuType type, string note)[] MenuTypes =
    {
        ("Normal Menu", MenuType.Normal, "Everything, in categories and tabs."),
        ("Pill Menu", MenuType.Pill, "Search bar only. You can drag it anywhere."),
        ("Side Tabs", MenuType.SideTabs, "Only the tabs. The Hydralum button opens and closes them."),
        ("Neon Menu", MenuType.Neon, "A window with tabs along the top."),
        ("Sicko Menu", MenuType.Compact, "A small window with more options on each line."),
        ("PC Version", MenuType.Pc, "The real Malum and Hydra menus. Their Menu Type button brings you back here."),
    };

    internal static readonly Page TypePage = new("Menu Type", p =>
    {
        foreach (var (name, type, note) in MenuTypes) p.Option(name, () => Platform.Type == type, () => Platform.Type = type, note);
    });

    private static readonly Page SizePage = new("Menu size", p =>
    {
        foreach (var (name, factor) in Sizes) p.Option(name, () => name == SizeName, () => Platform.SizeFactor = factor);
        p.Info("Two fingers on the menu resize it too.");
    });

    // Two fingers can leave it between two of them.
    private static string SizeName => Sizes.FirstOrDefault(s => Math.Abs(s.factor - Platform.SizeFactor) < 0.005f).name ?? "Custom";

    private static readonly Page TextSizePage = new("Text size", p =>
    {
        foreach (var (name, factor) in TextSizes) p.Option(name, () => name == Nearest(TextSizes, Platform.TextFactor), () => Platform.TextFactor = factor);
    });

    private static readonly Page FontPage = new("Font", p =>
    {
        p.Action("Your own font", "Add", () => { if (!Fonts.Add()) Say("Install the newest Hydralum app to add fonts."); }, "Pick a .ttf or .otf file, or a .zip with one in it.");
        p.Heading("Fonts");
        p.Option("Normal", () => Platform.FontName == "", () => UseFont(""));
        foreach (string file in Fonts.Ours.Concat(Fonts.Files))
        {
            string it = file;
            p.Option(Fonts.Name(it), () => Platform.FontName == it, () => UseFont(it));
        }
        if (Fonts.Files.Contains(Platform.FontName)) p.Action("Delete This Font", "Delete", () => Fonts.Delete(Platform.FontName)).Sure();
    }, () => string.Join("/", Fonts.Files) + "/" + Platform.FontName);

    private static void UseFont(string font)
    {
        string wrong = Fonts.Choose(font);
        if (wrong != null) Say(wrong);
    }

    private static string Nearest((string name, float factor)[] sizes, float now) => sizes.OrderBy(s => Math.Abs(s.factor - now)).First().name;

    private static void Say(string message) => MenuPlugin.Window.Say(message);
    private static void Copy(string text) => LogPages.Copy(text, "Copied.");

    private static void Menu(PageBuilder p)
    {
        p.Heading("Saving");
        p.Action("Save all settings", "Save", Save, "This page saves by itself. Cheats need this button.");

        p.Heading("This menu");
        p.Link("Menu Type", TypePage, () => MenuTypes.First(t => t.type == Platform.Type).name, "In Pill Menu, search for \"Menu Type\" to change back.");
        p.Switch("Transparent", () => Platform.Transparent, v => Platform.Transparent = v);
        p.Switch("Rounded", () => Platform.Rounded, v => Platform.Rounded = v, "Round corners on every menu type.");
        p.Link("Menu size", SizePage, () => SizeName);
        p.Link("Text size", TextSizePage, () => Nearest(TextSizes, Platform.TextFactor));
        p.Link("Font", FontPage, () => Fonts.Name(Platform.FontName));
        p.Link("Customize", LookPages.Customize);

        p.Heading("Account");
        p.Action("Innersloth sign-in", "Open", OpenAccount, SignInNote());

        p.Heading("Notifications");
        p.Switch("Disable Notifications", () => HydraConfig.notifications.disableNotifications, v => { HydraConfig.notifications.disableNotifications = v; Saving.KeepInHydra("DisableNotifications", v); }, "Hides Hydra's pop-up messages, including alerts and new chat messages.");
        p.Action("Clear Notifications", "Clear", HydraConfig.notifications.ClearNotifications);
        p.Switch("Version Warning Popup", () => MalumRoot.showVersionWarning.Value, v => { MalumRoot.showVersionWarning.Value = v; Saving.Keep(MalumRoot.showVersionWarning); }, "For Malum. Warns you if it doesn't support your Among Us version.");

        p.Heading("Unload");
        p.Action("Eject Everything", "Eject", Eject, "Switches it all off and removes the menus until you restart the game.").Sure();
    }

    internal static void Eject()
    {
        Saving.Finish();
        HydraConfig.Eject();
        global::MalumMenu.Utils.Eject();
    }

    private static void Save()
    {
        Profiles.SaveCurrent();
        HydraConfig.config.SaveConfig(HydraConfig.config.currentConfig);
        Say("Saved.");
    }

    private static string SignInNote() => SignIn.Note;

    private static void OpenAccount()
    {
        MenuPlugin.Window.Close();
        SignIn.Open();
    }

    // ---- Config (profiles) -----------------------------------------------------------------------

    private static string hydraName = "", malumName = "", fps = "";
    private const string BadName = "That name is empty or already used.";

    private static readonly Page HydraConfigPage = new("Config", p =>
    {
        foreach (string name in HydraConfig.config.configList)
        {
            string it = name;
            p.Option(it, () => HydraConfig.config.currentConfig == it, () => { Saving.Finish(); HydraConfig.config.LoadConfig(it); Say($"Loaded '{it}'."); });
        }
    }, () => string.Join(",", HydraConfig.config.configList) + HydraConfig.config.currentConfig);

    private static readonly Page MalumProfilePage = new("Profile", p =>
    {
        if (Profiles.Profiles.Count == 0) { p.Info("No profiles yet."); return; }
        foreach (string name in Profiles.Profiles)
        {
            string it = name;
            p.Option(it, () => Profiles.CurrentProfile == it, () => { Saving.Finish(); if (Profiles.Load(it)) { Saving.Remember(); Say($"Loaded '{it}'."); } });
        }
    }, () => string.Join(",", Profiles.Profiles) + Profiles.CurrentProfile);

    private static void NewHydraConfig()
    {
        if (hydraName.Trim().Length > 0)
        {
            if (!HydraConfig.config.CreateNamedConfig(hydraName)) { Say(BadName); return; }
            hydraName = "";
        }
        else
        {
            string name = HydraConfig.config.GetUnusedConfigName();   // "Hydra 1", "Hydra 2", ...
            if (name == null) { Say("Type a name first."); return; }
            HydraConfig.config.CreateNewConfig(name);
        }
        Say($"Created '{HydraConfig.config.currentConfig}'.");
    }

    private static void Config(PageBuilder p)
    {
        p.Heading("Hydra config");
        p.Link("Load", HydraConfigPage, () => HydraConfig.config.currentConfig);
        p.Action("Save", "Save", () => { HydraConfig.config.SaveConfig(HydraConfig.config.currentConfig); Say($"Saved '{HydraConfig.config.currentConfig}'."); });
        p.Text("Name", () => hydraName, s => hydraName = s, 32, "For New and Rename. New picks a name if this is empty.");
        p.Action("New or Rename", "Rename", () =>
        {
            Saving.Finish();
            if (HydraConfig.config.RenameConfig(HydraConfig.config.currentConfig, hydraName)) { hydraName = ""; Say("Renamed."); }
            else Say(BadName);
        }).Also("New", NewHydraConfig);
        p.Action("Delete This Config", "Delete", () => { Saving.Finish(); if (!HydraConfig.config.DeleteConfig(HydraConfig.config.currentConfig)) Say("Can't delete the last config."); }).Sure();
        p.Action("Config Files", "Edit", () => System.Diagnostics.Process.Start("explorer.exe", HydraConfig.config.CONFIG_PATH));

        p.Heading("Malum profile");
        if (Profiles.Profiles.Count == 0) p.Action("Default Profile", "Create", () => Profiles.Create("Default"));
        p.Link("Load", MalumProfilePage, () => Profiles.Profiles.Count == 0 ? "None" : Profiles.CurrentProfile);
        p.Action("Update", "Save", () => { Profiles.SaveCurrent(); Say($"Saved '{Profiles.CurrentProfile}'."); });
        p.Text("Name", () => malumName, s => malumName = s, 32, "For New and Rename.");
        p.Action("New or Rename", "Rename", () =>
        {
            Saving.Finish();
            if (Profiles.Rename(Profiles.CurrentProfile, malumName)) { Saving.Remember(); malumName = ""; Say("Renamed."); }
            else Say(BadName);
        }).Also("New", () =>
        {
            if (Profiles.Create(malumName)) { malumName = ""; Say($"Created '{Profiles.CurrentProfile}'."); }
            else Say(BadName);
        });
        p.Action("Delete This Profile", "Delete", () => { Saving.Finish(); if (Profiles.Delete(Profiles.CurrentProfile)) Saving.Remember(); }).Sure();
        p.Action("Profile Files", "Edit", Profiles.OpenFolder);
        p.Switch("Auto Load on Startup", () => MalumRoot.autoLoadProfile.Value, v => { MalumRoot.autoLoadProfile.Value = v; Saving.Remember(); }, "When off, Malum starts with everything off.");

        p.Heading("Extra tabs");
        p.Switch("Show Level Tab", () => Cheats.showLevelTab, v => Cheats.showLevelTab = v, "Adds Self > Level.");
        p.Switch("Show Stuff Tab", () => Cheats.showStuffTab, v => Cheats.showStuffTab = v, "Adds Settings > Stuff. Contains inappropriate options.");

        p.Heading("Account & misc");
        p.Switch("Free Cosmetics", () => Cheats.freeCosmetics, v => Cheats.freeCosmetics = v);
        p.Switch("Avoid Penalties", () => Cheats.avoidPenalties, v => Cheats.avoidPenalties = v);
        p.Switch("Unlock Extra Features", () => Cheats.unlockFeatures, v => Cheats.unlockFeatures = v);
        p.Switch("Copy Lobby Code on Disconnect", () => Cheats.copyLobbyCodeOnDisconnect, v => Cheats.copyLobbyCodeOnDisconnect = v);
        p.Switch("Spoof Date to April 1st", () => Cheats.spoofAprilFoolsDate, v => Cheats.spoofAprilFoolsDate = v);
        p.Switch("24-hour Time", () => Cheats.chatTimestamp24hr, v => Cheats.chatTimestamp24hr = v);

        p.Heading("Screen");
        p.Link("Resolution", ResolutionPage, () => ScreenTools.Name(ScreenTools.Now), "The game draws in a low resolution by itself. Higher is sharper, lower is smoother.");
        p.Switch("High Refresh Rate", () => Platform.HighRefresh, SetHighRefresh, "Asks your phone for its fastest screen mode, like 90 or 120 Hz. Also turns on Unlock FPS.");
        p.Info("").GetText = () => RefreshRate.Text;

        p.Heading("Frame rate");
        p.Switch("Unlock FPS", () => Cheats.unlockFps, v => Cheats.unlockFps = v, "Uses the limit below instead of the game's own.");
        p.Info("").GetText = () => $"Limit: {(Fps.TargetFps == int.MaxValue ? "none" : $"{Fps.TargetFps} FPS")}";
        p.Text("FPS Limit", () => fps, s => fps = s, 9, typing: Typing.Digits);
        p.Action("Use a Limit", "Set", () =>
        {
            if (int.TryParse(fps, out int limit)) { SetFps(Mathf.Max(1, limit)); fps = ""; }
            else Say("Type a number first.");
        }).Also("No limit", () => { SetFps(int.MaxValue); Cheats.unlockFps = true; }).From("number", s => fps = s);

        p.Heading("Files");
        p.Action("All Files", "Open", () => System.Diagnostics.Process.Start("explorer.exe", BepInEx.Paths.ConfigPath), "Every config, log and list, to read or edit.");
        p.Action("Malum Config File", "Edit", () => Cheats.openConfig = true);
        p.Action("Reload Config File", "Reload", () => Cheats.reloadConfig = true);
    }

    private static readonly Page ResolutionPage = new("Resolution", p =>
    {
        if (ScreenTools.Trying)
            p.Action("Keep this resolution?", "Keep", () => { ScreenTools.Keep(); Say("Kept."); }).LiveLabel = () => ScreenTools.CountsDown ? $"Keep this resolution? Goes back in {ScreenTools.SecondsLeft}." : "Keep this resolution? Goes back when you close the game.";
        foreach (int percent in ScreenTools.Percents.Prepend(ScreenTools.Normal))
        {
            if (!ScreenTools.Possible(percent)) continue;
            Vector2 size = ScreenTools.Size(percent);
            string note = percent == ScreenTools.Normal ? "What the game uses by itself" : percent == 100 ? "Your whole screen" : null;
            p.Check(ScreenTools.Name(percent), () => ScreenTools.Now == percent, _ => ScreenTools.Try(percent, hold: !MenuPlugin.Window.Showing(ResolutionPage)), $"{size.x:0} x {size.y:0}{(note == null ? "" : $". {note}.")}");
        }
        p.Info("More pixels than Normal is sharper, but more work for the phone. Fewer is blurrier, but smoother.");
    }, () => $"{ScreenTools.Trying} {ScreenTools.FullHeight} {ScreenTools.Size(ScreenTools.Normal)}");

    private static void SetHighRefresh(bool on)
    {
        bool worked = RefreshRate.Ask(on);
        Platform.HighRefresh = on && worked;
        if (!on) { PutFpsBack(); return; }
        if (!worked) { Say("Your phone doesn't let the game change this."); return; }

        bool wasOn = Cheats.unlockFps;
        Platform.TurnedOnFps = !wasOn;
        Platform.LimitBefore = Fps.TargetFps < RefreshRate.Best ? Fps.TargetFps : 0;
        Cheats.unlockFps = true;
        if (Platform.LimitBefore > 0) SetFps(RefreshRate.Best);

        if (RefreshRate.Best <= 61) Say($"Your screen only goes up to {RefreshRate.Best} Hz.");
        else if (RefreshRate.AtBest) Say(wasOn ? $"Your screen already runs at {RefreshRate.Best} Hz." : $"Your screen already runs at {RefreshRate.Best} Hz, so this only turned on Unlock FPS.");
    }

    // Undoes what turning it on changed, but not a limit that was typed in since.
    private static void PutFpsBack()
    {
        if (Platform.TurnedOnFps) Cheats.unlockFps = false;
        if (Platform.LimitBefore > 0 && Fps.TargetFps == RefreshRate.Best) SetFps(Platform.LimitBefore);
        Platform.TurnedOnFps = false;
        Platform.LimitBefore = 0;
    }

    private static void SetFps(int limit)
    {
        Fps.TargetFps = limit;
        MalumRoot.fpsLimit.Value = limit;
    }

    // ---- Logging --------------------------------------------------------------------------------

    private const int Batch = 25;
    private static int lobbiesShown = Batch, playersShown = Batch;

    private static readonly Page LobbyHistoryPage = new("Lobby History", p =>
    {
        List<LobbyEntry> entries = Lobbies.Entries.ToList();
        if (entries.Count == 0) { p.Info("No lobbies yet. Join an online game and it shows up here."); return; }
        p.Action($"{entries.Count} lobbies", "Clear", Lobbies.Clear).Sure();
        foreach (LobbyEntry entry in entries.Take(lobbiesShown))
        {
            LobbyEntry it = entry;
            string now = it.GameId != 0 && it.GameId == Lobbies.CurrentGameId ? ", current" : "";
            p.Action($"{it.Code} ({it.Map})", "Join", () => Lobbies.Rejoin(it),
                $"{PlayerTools.Plain(it.Host)}, {it.Players} players, {it.Region}, {(it.Public ? "public" : "private")}\n{Lobbies.FormatWhen(it.WhenTicks)}{now}")
                .Also("Copy", () => { Lobbies.CopyCode(it); Say("Copied."); });
        }
        if (entries.Count > lobbiesShown) p.Action($"{entries.Count - lobbiesShown} older", "Show more", () => lobbiesShown += Batch);
    }, () => $"{Lobbies.Entries.Count} {(Lobbies.Entries.Count > 0 ? Lobbies.Entries[0].WhenTicks : 0)} {Lobbies.CurrentGameId} {lobbiesShown}") { Passing = true };

    private static readonly Page PlayerLogPage = new("Player Log", p =>
    {
        // This lobby first, then the newest
        List<PlayerEntry> entries = Players.Entries.OrderByDescending(Players.InLobby).ToList();
        if (entries.Count == 0) { p.Info("No players logged yet. Join an online lobby and everyone in it shows up here."); return; }
        p.Action($"{entries.Count} players", "Clear", Players.Clear).Sure();
        foreach (PlayerEntry entry in entries.Take(playersShown))
        {
            PlayerEntry it = entry;
            string note = $"{(Players.InLobby(it) ? "In this lobby" : Players.FormatWhen(it.LastSeenTicks))}, seen in {(it.TimesSeen == 1 ? "1 lobby" : $"{it.TimesSeen} lobbies")}\n"
                + $"{Blank(it.FriendCode)}, {(it.Platform.Length > 0 ? it.Platform : "unknown platform")}, level {(it.Level > 0 ? it.Level.ToString() : "?")}, lobby {it.LobbyCode}\nPUID: {Blank(it.Puid)}";
            if (it.Client.Length > 0) note += $"\nClient: {PlayerTools.Plain(it.Client)}";
            if (it.OtherNames.Length > 0) note += $"\nAlso seen as: {PlayerTools.Plain(it.OtherNames)}";
            p.Action(PlayerTools.Plain(it.Name), "Copy", () => Copy(Players.BuildInfo(it)), note);
        }
        if (entries.Count > playersShown) p.Action($"{entries.Count - playersShown} more", "Show more", () => playersShown += Batch);
    }, () => $"{Players.Entries.Count} {Players.Entries.Count(Players.InLobby)} {playersShown}") { Passing = true };

    private static void Logging(PageBuilder p)
    {
        p.Link("Lobby History", LobbyHistoryPage, () => $"{Lobbies.Entries.Count}", "Copy a code or join again.");
        p.Link("Player Log", PlayerLogPage, () => $"{Players.Entries.Count}", "Everyone you've met.");

        p.Heading("When the game starts");
        p.Switch("Clear Lobby History on Startup", () => MalumRoot.clearLobbyLogOnStartup.Value, v => MalumRoot.clearLobbyLogOnStartup.Value = v);
        p.Switch("Clear Player Log on Startup", () => MalumRoot.clearPlayerLogOnStartup.Value, v => MalumRoot.clearPlayerLogOnStartup.Value = v);
    }

    private static string Blank(string s) => string.IsNullOrEmpty(s) ? "-" : s;

    // ---- Themes ---------------------------------------------------------------------------------

    private static string themeHex = "", themeName = "";
    private static List<(string name, string value)> saved = new();
    private static float nextRead;

    // The saved themes are files, shared by both menus.
    private static void ReadSaved()
    {
        if (Time.unscaledTime < nextRead) return;
        nextRead = Time.unscaledTime + 2f;
        saved = ThemeStore.LoadAll();
    }

    private static string GradientOf(string a, string b) => $"grad:{a},{b}";
    private static bool IsOn(string theme) => !LookTools.Rainbow && string.Equals(LookTools.Theme, theme, StringComparison.OrdinalIgnoreCase);

    // The first preset is the normal look.
    private static string NormalColor => Platform.Neon ? "purple" : Platform.Compact ? "pink" : "green";
    private static string ThemeName(string name, string hex) => hex.Length == 0 ? $"Normal ({NormalColor})" : name;

    private static readonly Page SolidPage = new("Solid Theme", p =>
    {
        foreach (var (name, hex) in Presets.Themes) p.Option(ThemeName(name, hex), () => IsOn(hex), () => LookTools.Apply(hex)).Mark = LookTools.FirstColor(hex);
    });

    private static readonly Page GradientPage = new("Gradient", p =>
    {
        foreach (var (name, a, b) in Presets.Gradients) p.Option(name, () => IsOn(GradientOf(a, b)), () => LookTools.Apply(GradientOf(a, b))).Mark = LookTools.FirstColor(a);
    });

    private const int MostColors = 10;
    private static int gradientCount = 2;
    private static readonly string[] gradient = Enumerable.Repeat("", MostColors).ToArray();

    private static readonly Page CustomGradientPage = new("Custom Gradient", p =>
    {
        p.Info("Type hex colors, like #3FA77A.");
        p.Slider("Colors", () => gradientCount, v => gradientCount = Mathf.RoundToInt(v), 2f, MostColors, 1f, v => $"{v:F0}");
        for (int i = 0; i < gradientCount; i++)
        {
            int at = i;
            p.Text($"Color {at + 1}", () => gradient[at], s => gradient[at] = s, 7);
        }
        p.Action("Use This Gradient", "Apply", () =>
        {
            var colors = new List<string>();
            for (int i = 0; i < gradientCount; i++)
            {
                if (!LookTools.ReadHex(gradient[i], out string hex, out _)) { Say($"Color {i + 1} isn't a valid hex color."); return; }
                colors.Add(hex);
            }
            LookTools.Apply("grad:" + string.Join(",", colors));
            Say("Applied.");
        });
    }, () => $"{gradientCount}");

    private static void Themes(PageBuilder p)
    {
        p.Info($"Changes the {NormalColor} parts of this menu.");
        p.Switch("Rainbow (RGB) Mode", () => LookTools.Rainbow, v => LookTools.Rainbow = v);

        p.Heading("Pick a color");
        p.Link("Solid Theme", SolidPage, () => Presets.Themes.Where(t => IsOn(t.hex)).Select(t => ThemeName(t.name, t.hex)).FirstOrDefault() ?? "");
        p.Link("Gradient", GradientPage, () => Presets.Gradients.FirstOrDefault(t => IsOn(GradientOf(t.a, t.b))).name ?? "");
        p.Text("Custom Color", () => themeHex, s => themeHex = s, 7, "Type a hex color, like #3FA77A.");
        p.Action("Use That Color", "Apply", () =>
        {
            if (LookTools.ReadHex(themeHex, out string hex, out _)) { LookTools.Apply(hex); Say("Applied."); }
            else Say(string.IsNullOrWhiteSpace(themeHex) ? "Type a color in Custom Color first." : "That's not a valid hex color.");
        }).From("hex color", s => themeHex = s);
        p.Link("Custom Gradient", CustomGradientPage, null, "2 to 10 colors.");

        p.Heading("Saved themes");
        p.Text("Name", () => themeName, s => themeName = s, 32);
        p.Action("Save the Current Theme", "Save", () =>
        {
            string name = ThemeStore.Sanitize(themeName);
            if (LookTools.Rainbow) Say("Turn off Rainbow first.");
            else if (LookTools.Theme.Length == 0) Say("Pick a color first.");
            else if (string.IsNullOrEmpty(name)) Say("Type a name first.");
            else if (ThemeStore.Save(name, LookTools.Theme)) { themeName = ""; nextRead = 0; Say($"Saved '{name}'."); }
            else Say("Couldn't save.");
        });
        foreach (var (name, value) in saved)
            p.Action(name, "Delete", () => { ThemeStore.Delete(name); nextRead = 0; }).Sure().Also("Apply", () => LookTools.Apply(value)).Mark = LookTools.FirstColor(value);
        p.Action("Theme Files", "Edit", ThemeStore.OpenFolder);

        p.Heading("Radar and more");
        p.Action("Use This Theme There Too", "Copy", () => { LookTools.CopyToOverlays(); Say("Copied."); }, "Colors the radar, replay and wardrobe overlay.");
    }

    // ---- Stuff (joke options, hidden unless switched on in Config, as on PC) -----------------------

    private static void Stuff(PageBuilder p)
    {
        p.Info("Shoutout Cyberleek\nHappy Birthday to MSF_Steamy. 12/24");
        p.Switch("Fuck Player", () => Cheats.fuckPlayer, v => Cheats.fuckPlayer = v);
        if (Cheats.fuckPlayer)
        {
            foreach (PlayerControl player in PlayerTools.All())
            {
                if (player.AmOwner || player.Data.IsDead) continue;
                PlayerControl it = player;
                p.Check(PlayerTools.Name(it), () => global::MalumMenu.FuckPlayer.Target == it, v => global::MalumMenu.FuckPlayer.Target = v ? it : null).Mark = PlayerTools.ColorOf(it);
            }
        }
        p.Action("Overdose on Fentanyl", "Do it", () => { while (true) { } }).Sure();
        p.Switch("Enable Jiggle Physics", () => Cheats.jigglePhysics, v => Cheats.jigglePhysics = v);
        p.Switch("Water Pouring Physics", () => Cheats.waterPouringPhysics, v => Cheats.waterPouringPhysics = v);
        p.Switch("Install GTA 6", () => Cheats.installGta6, v => Cheats.installGta6 = v);
        p.Switch("Nuke Cyberleek", () => Cheats.nukeCyberleek, v => Cheats.nukeCyberleek = v);
        p.Switch("Long wee wee physics", () => Cheats.longWeeWeePhysics, v => Cheats.longWeeWeePhysics = v);
        p.Switch("Sex", () => Cheats.sex, v => Cheats.sex = v);
        p.Switch("Launch the El culo del diablo de puro dolor, agon\u00EDa y sufrimiento firework", () => Cheats.launchFirework, v => Cheats.launchFirework = v);
        p.Switch("Coke Can Physics", () => Cheats.cokeCanPhysics, v => Cheats.cokeCanPhysics = v);
        p.Switch("sussy", () => Cheats.sussy, v => Cheats.sussy = v);
        p.Switch("dueling for ones honour", () => Cheats.duelingForHonour, v => Cheats.duelingForHonour = v);
        p.Switch("Musket Line Battles and die", () => Cheats.musketLineBattles, v => Cheats.musketLineBattles = v);
        p.Switch("Sex with Cyberleek", () => Cheats.sexWithCyberleek, v => Cheats.sexWithCyberleek = v);
        p.Switch("Ricky", () => Cheats.ricky, v => Cheats.ricky = v);
        p.Switch("Creampie Imposters", () => Cheats.CreamPie, v => Cheats.CreamPie = v);
        p.Switch("Let TyGamer4 Rest", () => Cheats.letTyGamer4Rest, v => Cheats.letTyGamer4Rest = v);
        p.Switch("Say Gex", () => Cheats.sayGex, v => Cheats.sayGex = v);
        p.Switch("Make TyGamer4 Work Harder", () => Cheats.makeTyGamer4WorkHarder, v => Cheats.makeTyGamer4WorkHarder = v);
        p.Switch("Goon to Fortegreen Feet", () => Cheats.goonToFortegreenFeet, v => Cheats.goonToFortegreenFeet = v);
        p.Action("When The Imposter Is Gay", "Open", () => Application.OpenURL("https://www.youtube.com/watch?v=4o-625plsMk"));

        p.Heading("Rules");
        p.Info(string.Join("\n", global::MalumMenu.PhysicsTab.Rules.Select(r => $"{r.left}\n{r.right}")) + "\nNO COMPLAINING ABOUT MY RULES!");
    }

    // ---- Info -----------------------------------------------------------------------------------


    // Hydra's and Malum's Info tabs have the same buttons, so your old name is kept where they look for it. This menu
    // used to keep it in its own settings.
    private static void MoveOldName()
    {
        if (Platform.NameBefore.Length == 0) return;
        string file = System.IO.Path.Combine(HydraMenu.ConfigFolders.Hydralum, "NameBefore.txt");
        if (!System.IO.File.Exists(file))
        {
            System.IO.Directory.CreateDirectory(HydraMenu.ConfigFolders.Hydralum);
            System.IO.File.WriteAllText(file, Platform.NameBefore);
        }
        Platform.NameBefore = "";
    }

    private static readonly Page BlankNamePage = new("Invisible Name", p =>
    {
        MoveOldName();
        p.Info("Gives you a blank name, starting with the next lobby you join. It stays until you change it back.");
        p.Option("Invisible name 1", () => BlankName.Saved == BlankName.One, () => Say(BlankName.Use(BlankName.One)));
        p.Option("Invisible name 2", () => BlankName.Saved == BlankName.Two, () => Say(BlankName.Use(BlankName.Two)));
        p.Action("Normal name", "Put back", () => Say(BlankName.PutBack()));
    });

    private static void Credit(PageBuilder p, string name, string by, string github, string discord)
        => p.Action(name, "GitHub", () => Application.OpenURL(github), by).Also("Discord", () => Application.OpenURL(discord));

    private static void Info(PageBuilder p)
    {
        p.Info($"{HydralumAndroidBrand.Name} v{HydralumAndroidBrand.Version}\nMalum v{MalumRoot.malumVersion} · Hydra v{HydraMenu.MyPluginInfo.PLUGIN_VERSION}");
        p.Info("").GetText = () => $"Players online: {HydraMenu.PresenceTracker.GetOnlineCount()}";
        p.Link("Invisible Name", BlankNamePage);

        p.Heading("Credits & community");
        Credit(p, "Hydralum", "Official Discord and GitHub", "https://github.com/NewTabGames/Hydralum", "https://discord.gg/GBg7hp7qAX");
        Credit(p, "Hydralum Android", "The Android version", "https://github.com/NewTabGames/HydralumAndroid", "https://discord.gg/GBg7hp7qAX");
        Credit(p, "MalumMenu", "by scp222thj & astra1dev", "https://github.com/scp222thj/MalumMenu", "https://discord.gg/MMg8W7T3Cy");
        Credit(p, "Hydra", "by MrDiamond64", "https://github.com/MrDiamond64/Hydra", "https://discord.gg/Yd4WVvxsm6");
        p.Info("Thanks to Seeker for helping me test the menu!").InSearch = true;     // Pill Menu only has search
        p.Info("MalumMenu and Hydra are both licensed under GPL-3.0.\nThese menus were combined using AI. If you don't like it, don't use it.");
    }
}
