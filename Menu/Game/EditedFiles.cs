// The file editor (App/.../setup/FilesDialog.java) can be used while the game runs. It names every file it saved in one
// small text file; this reads that and loads those files again, so the game doesn't write its old copy over them.

using System;
using System.Collections;
using System.IO;
using HarmonyLib;
using Hydra = HydraMenu.Hydra;
using Profiles = MalumMenu.ProfileManager;

namespace HydralumMobile;

internal static class EditedFiles
{
    private static readonly string List = Path.Combine(BepInEx.Paths.ConfigPath, "Hydralum", "edited-files.tmp");
    private static float nextLook;
    private static bool started;

    internal static void Tick()
    {
        if (UnityEngine.Time.unscaledTime < nextLook) return;
        nextLook = UnityEngine.Time.unscaledTime + 1f;
        bool first = !started;
        started = true;
        if (!File.Exists(List)) return;
        string[] files = File.ReadAllLines(List);
        File.Delete(List);
        if (first) return;          // from before this start, so it's all loaded already
        foreach (string file in new System.Collections.Generic.HashSet<string>(files))
        {
            try { Load(file); Platform.Log.LogInfo($"Loaded again after an edit: {file}"); }
            catch (Exception ex) { Platform.LogError($"Loading {file} after an edit: {ex}"); }
        }
    }

    // `file` counts from the BepInEx/config folder.
    private static void Load(string file)
    {
        string folder = (Path.GetDirectoryName(file) ?? "").Replace('\\', '/'), name = Path.GetFileNameWithoutExtension(file);
        switch (folder)
        {
            case "Hydra/Shapes": global::HydraMenu.modules.host.DummyCustomShapes.Reload(); break;
            case "Hydra/AntiBot": global::HydraMenu.modules.ModuleManager.antiBot.LoadBotListFromDisk(); break;
            case "Hydra/Blacklist" when name == "whitelist":
                global::HydraMenu.anticheat.Whitelist.Load();
                global::HydraMenu.anticheat.BlacklistEsp.Refresh();
                break;
            case "Hydra/Blacklist": AccessTools.Method(typeof(global::HydraMenu.anticheat.Blacklist), "Load").Invoke(null, null); break;
            case "Hydra": if (name == Hydra.config.currentConfig) Hydra.config.LoadConfig(name); break;
            case "Malum/Outfits": LooksChatPages.Reload(); break;
            case "Malum/Profiles": if (name == Profiles.CurrentProfile) Profiles.Load(name); break;
            case "Malum" when name == "PlayerHistory": Forget(typeof(global::MalumMenu.PlayerHistory)); break;
            case "Malum" when name == "LobbyHistory": Forget(typeof(global::MalumMenu.LobbyHistory)); break;
            case "Hydralum" when name == "ChatTranslations":
                AccessTools.Field(typeof(global::HydraMenu.ChatTranslator), "saved").SetValue(null, null);
                ((IDictionary)AccessTools.Field(typeof(global::HydraMenu.ChatTranslator), "entries").GetValue(null)).Clear();
                break;
            case "" when name == "MalumMenuPlus": global::MalumMenu.CheatToggles.reloadConfig = true; break;
            case "" when name == "com.newtabgames.hydralum.androidmenu": Platform.ReadAgain(); break;
        }
    }

    // It reads its file the next time it's asked for something.
    private static void Forget(Type history)
    {
        ((IList)AccessTools.Field(history, "_entries").GetValue(null)).Clear();
        AccessTools.Field(history, "_loaded").SetValue(null, false);
    }
}
