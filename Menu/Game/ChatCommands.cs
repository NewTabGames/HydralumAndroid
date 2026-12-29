// Catches messages that start with / before the game sends them.

using System;
using System.Reflection;
using HarmonyLib;

namespace HydralumMobile;

internal static class ChatCommands
{
    internal static void Install(Harmony harmony)
    {
        try
        {
            MethodInfo target = AccessTools.Method(typeof(ChatController), nameof(ChatController.SendChat)) ?? throw new MissingMethodException("the game changed");
            harmony.Patch(target, prefix: new HarmonyMethod(typeof(ChatCommands), nameof(Sending)) { priority = Priority.First });
        }
        catch (Exception ex) { Platform.LogError($"Chat commands: {ex.Message}"); }
    }

    // False: the message stops here.
    private static bool Sending(ChatController __instance)
    {
        if (!Platform.CommandsOn) return true;
        bool command = false;
        try
        {
            if (__instance == null || __instance.freeChatField == null) return true;
            if (__instance.quickChatMenu != null && __instance.quickChatMenu.CanSend) return true;      // a quick chat message is being sent, not what's typed
            string text = __instance.freeChatField.Text;
            if (!CommandText.IsCommand(text)) return true;
            command = true;
            if (Platform.SendUnknown && !Commands.Knows(text)) return true;
            Commands.Later(text);
            __instance.freeChatField.Clear();
            return false;
        }
        catch (Exception ex)
        {
            Platform.LogError($"Chat command: {ex}");
            return !command;
        }
    }
}
