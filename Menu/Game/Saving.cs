// Cheats are only saved with the Save buttons, like on the PC. What's here makes sure they're back after a restart, and
// saves what Settings > Menu and two fingers change in Hydra and Malum right away, like the rest of the menu's looks.

using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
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
    // Auto Load switch turned itself off again.
    internal static void Remember() => Keep(MalumRoot.autoLoadProfile, MalumRoot.currentProfile);

    // Only these lines change in Malum's settings file, not what else was switched on.
    internal static void Keep(params ConfigEntryBase[] entries)
    {
        try
        {
            ConfigFile config = MalumRoot.Plugin.Config;
            string path = config.ConfigFilePath;
            if (!File.Exists(path)) { config.Save(); return; }
            Finish();
            string[] lines = WithValues(File.ReadAllLines(path), entries);
            if (lines == null) { config.Save(); return; }
            File.WriteAllLines(path + ".new", lines);
            File.Move(path + ".new", path, true);
        }
        catch (Exception ex) { Platform.LogError($"Saving Malum's settings: {ex.Message}"); }
    }

    // The same for one of Hydra's own settings, in the config that's in use.
    internal static void KeepInHydra(string key, bool on) => KeepInHydra(key, on ? "true" : "false");
    internal static void KeepInHydra(string key, float number) => KeepInHydra(key, number.ToString("0.###", CultureInfo.InvariantCulture));

    private static void KeepInHydra(string key, string value)
    {
        try
        {
            var config = global::HydraMenu.Hydra.config;
            string path = Path.Combine(config.CONFIG_PATH, config.currentConfig + ".json");
            Finish();
            if (!File.Exists(path)) { config.SaveConfig(config.currentConfig); return; }
            string text = WithValue(File.ReadAllText(path), key, value);
            if (text == null) { Platform.LogError($"{key} has no place in {config.currentConfig}.json"); return; }
            File.WriteAllText(path + ".new", text);
            File.Move(path + ".new", path, true);
        }
        catch (Exception ex) { Platform.LogError($"Saving Hydra's settings: {ex.Message}"); }
    }

    // null when it isn't a config of Hydra's
    internal static string WithValue(string json, string key, string value)
    {
        var there = new Regex($"(\"{key}\"\\s*:\\s*)(true|false|-?[0-9.]+(?:[eE][-+]?[0-9]+)?)");
        if (there.IsMatch(json)) return there.Replace(json, m => m.Groups[1].Value + value, 1);
        var menu = new Regex("(\"Menu\"\\s*:\\s*\\{)(\\s*)(\\}?)");       // saved before there was one
        return menu.IsMatch(json) ? menu.Replace(json, m => $"{m.Groups[1].Value}{m.Groups[2].Value}\"{key}\": {value}{(m.Groups[3].Length > 0 ? "" : ",")}{m.Groups[2].Value}{m.Groups[3].Value}", 1) : null;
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
