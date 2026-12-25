// Settings are only saved with the Save buttons, like on the PC. What's here makes sure they're back after a restart.

using System;
using System.IO;
using BepInEx.Configuration;
using MalumRoot = MalumMenu.MalumMenu;
using Profiles = MalumMenu.ProfileManager;

namespace HydralumMobile;

internal static class Saving
{
    // With Malum's Auto Load on Startup off, what you saved doesn't come back by itself, so it's turned on once.
    internal static void Start()
    {
        if (Platform.AutoLoadDone) return;
        Platform.AutoLoadDone = true;
        if (MalumRoot.autoLoadProfile.Value) return;
        MalumRoot.autoLoadProfile.Value = true;
        Profiles.LoadCurrent();
        Remember();
    }

    // Which profile to start with, and if. Malum only writes those along with everything else, so without a Save the
    // Auto Load switch turned itself off again. Only these two lines change here, the rest still waits for a Save.
    internal static void Remember()
    {
        try
        {
            ConfigFile config = MalumRoot.Plugin.Config;
            string path = config.ConfigFilePath;
            if (!File.Exists(path)) { config.Save(); return; }
            Finish();
            string[] lines = WithValues(File.ReadAllLines(path), MalumRoot.autoLoadProfile, MalumRoot.currentProfile);
            if (lines == null) { config.Save(); return; }
            File.WriteAllLines(path + ".new", lines);
            File.Move(path + ".new", path, true);
        }
        catch (Exception ex) { Platform.LogError($"Remembering the profile: {ex.Message}"); }
    }

    // null when one of them isn't in the file yet
    private static string[] WithValues(string[] lines, params ConfigEntryBase[] entries)
    {
        foreach (ConfigEntryBase entry in entries)
        {
            int section = Array.FindIndex(lines, l => l.Trim() == $"[{entry.Definition.Section}]");
            int at = section < 0 ? -1 : Array.FindIndex(lines, section + 1, l => l.StartsWith("[") || l.Split('=')[0].Trim() == entry.Definition.Key);
            if (at < 0 || lines[at].StartsWith("[")) return null;
            lines[at] = $"{entry.Definition.Key} = {entry.GetSerializedValue()}";
        }
        return lines;
    }

    // Saves are written in the background: wait for that before a file is read, renamed or deleted.
    internal static void Finish()
    {
        HydralumAndroid.Hydra.BackgroundFile.Finish();
        HydralumAndroid.Malum.BackgroundFile.Finish();
    }
}
