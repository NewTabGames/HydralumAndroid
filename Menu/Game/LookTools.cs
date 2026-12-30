// This menu's theme, and the theme of the parts Hydra and Malum draw themselves (radar, replay, wardrobe).

using System;
using System.Globalization;
using System.Linq;
using UnityEngine;
using Cheats = MalumMenu.CheatToggles;
using HydraMain = HydraMenu.Hydra;
using HydraShared = HydralumAndroid.Hydra.AndroidShared;
using MalumShared = HydralumAndroid.Malum.AndroidShared;
using MalumRoot = MalumMenu.MalumMenu;

namespace HydralumMobile;

internal static class LookTools
{
    // This menu's theme: "#RRGGBB", "grad:#RRGGBB,#RRGGBB,...", or "" for the normal green.
    internal static string Theme => Platform.Theme ?? "";

    internal static bool Rainbow { get => Platform.Rainbow; set => Platform.Rainbow = value; }

    internal static void Apply(string theme)
    {
        Platform.Rainbow = false;
        Platform.Theme = theme;
    }

    // Hydra and Malum each have their own theme, stored the same way. Only changed when asked to.
    internal static void CopyToOverlays()
    {
        Cheats.rgbMode = HydraMain.mainUI.RgbMode = Rainbow;
        MalumRoot.menuHtmlColor.Value = HydraMain.mainUI.ThemeColor = Theme;
        HydraMain.config.SaveConfig(HydraMain.config.currentConfig);   // Hydra keeps a picked theme right away, like on PC
    }

    internal static bool ReadHex(string typed, out string hex, out Color color) => HydralumMobile.Theme.ReadHex(typed, out hex, out color);

    // Among Us has some very dark colours; lift those so a name stays readable on the dark page.
    internal static string Readable(string hex)
    {
        if (!ReadHex(hex, out _, out Color c)) return "#00FFAA";
        float light = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
        if (light < 0.45f) c = Color.Lerp(c, Color.white, (0.45f - light) / 0.45f * 0.6f);
        return $"#{Mathf.RoundToInt(c.r * 255):X2}{Mathf.RoundToInt(c.g * 255):X2}{Mathf.RoundToInt(c.b * 255):X2}";
    }

    // The first colour of a theme, for the small square beside its name.
    internal static Color? FirstColor(string theme)
        => ReadHex((theme ?? "").Replace("grad:", "").Split(',')[0], out _, out Color color) ? color : null;

    internal static void Tick()
    {
        HydraShared.ChatPageOpen = MenuPlugin.Window.Showing(LooksChatPages.ChatTab);
        AiPages.Tick();
        MainMenuPages.Tick();

        // Malum's Ping / FPS line: in the middle, just above the bottom edge
        float size = Mathf.Max(1f, Screen.height / 1080f);
        MalumShared.MessageOnPing = MenuPlugin.Window.MessageOn(new Rect(Screen.width / 2f - 300f * size, 14f * size, 600f * size, 38f * size));
    }
}
