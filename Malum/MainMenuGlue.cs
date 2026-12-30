// Main Menu (PC's MainMenuLook.cs) on Android. The touch menu's page and Malum's window (PC Version menu type) both use it.

using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using MalumMenu;
using TMPro;

namespace HydralumAndroid.Malum;

internal static class MainMenuGlue
{
    // Filled in by the touch menu: one of its fonts, as big as the one the game uses there.
    internal static Func<string, TMP_FontAsset, TMP_FontAsset> Font = (_, _) => throw new InvalidOperationException("Fonts aren't ready yet.");

    // A file of its own, so a change stays without a Save, like the Game Button Text.
    internal static void Bind()
    {
        var settings = new ConfigFile(Path.Combine(Paths.ConfigPath, "Hydralum", "MainMenu.cfg"), false) { SaveOnConfigSet = false };
        MainMenuLook.Bind(settings);
        settings.SaveOnConfigSet = true;
    }
}
