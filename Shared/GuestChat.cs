// A guest can only use quick chat, so the game changes the chat type and the lobby search's chat filter for one, and never
// changes them back. This remembers what the account had, also when the game is closed, and puts it back after signing in.

using System;
using System.IO;
using AmongUs.Data;
using AmongUs.Matchmaking;
using InnerNet;

#if HYDRA
namespace HydralumAndroid.Hydra;
#else
namespace HydralumAndroid.Malum;
#endif

internal static class GuestChat
{
    private const int Free = (int)QuickChatModes.FreeChatOrQuickChat, NoFilter = 0;
    private static (bool Guest, int Mode, int Classic, int HideAndSeek) kept;
    private static bool loaded;

    private static string StorePath => Path.Combine(Path.GetDirectoryName(AccountLogin.StorePath), "hydralum-chat.txt");

    // While nothing is changing the account.
    internal static void Look(EOSManager game, bool guest)
    {
        var settings = DataManager.Settings?.Multiplayer;
        if (settings == null) return;
        Load();
        if (guest)
        {
            if (kept.Guest) return;
            kept.Guest = true;
            game.IsFreechatAllowed();       // the game sets the chat type itself
            Save();
            return;
        }
        if (kept.Guest)
        {
            settings.ChatMode = (QuickChatModes)kept.Mode;
            game.IsFreechatAllowed();       // back to quick chat when this account can't use anything else
            if ((int)settings.ChatMode == Free)
            {
                Filter(settings.ClassicFilterSet, Math.Max(kept.Classic, Free));
                Filter(settings.HnSFilterSet, Math.Max(kept.HideAndSeek, Free));
            }
            DataManager.Settings.Save();
            AndroidBoot.Log.LogInfo($"Chat type after being a guest: {settings.ChatMode}");
        }
        var now = (false, (int)settings.ChatMode, Filter(settings.ClassicFilterSet), Filter(settings.HnSFilterSet));
        if (now == kept) return;
        kept = now;
        Save();
    }

    // The chat type a search asks for, after changing it when there's one to change to.
    private static int Filter(GameFilterSet set, int to = NoFilter)
    {
        if (set?.Filters == null) return NoFilter;
        for (int i = 0; i < set.Filters.Count; i++)
        {
            var chat = set.Filters[i]?.SubFilter?.TryCast<ChatModeGameFilter>();
            if (chat == null) continue;
            if (to != NoFilter) chat.AcceptedValues = (byte)to;
            return chat.AcceptedValues;
        }
        return NoFilter;
    }

    private static void Load()
    {
        if (loaded) return;
        loaded = true;
        kept = (false, Free, Free, Free);
        try
        {
            if (!File.Exists(StorePath)) return;
            string[] parts = File.ReadAllText(StorePath).Split(' ');
            kept = (parts[0] == "guest", int.Parse(parts[1]), int.Parse(parts[2]), int.Parse(parts[3]));
        }
        catch (Exception ex)
        {
            AndroidBoot.Log.LogWarning($"Reading the chat type: {ex.Message}");
        }
    }

    private static void Save()
    {
        try { File.WriteAllText(StorePath, $"{(kept.Guest ? "guest" : "account")} {kept.Mode} {kept.Classic} {kept.HideAndSeek}"); }
        catch (Exception ex) { AndroidBoot.Log.LogWarning($"Saving the chat type: {ex.Message}"); }
    }
}
