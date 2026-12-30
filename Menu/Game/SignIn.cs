// The Innersloth sign-in window. Opens by itself once per start when the game ends up on a guest account.

using AmongUs.Data;
using UnityEngine;
using HydraOverlay = HydralumAndroid.Hydra;
using MalumOverlay = HydralumAndroid.Malum;

namespace HydralumMobile;

internal static class SignIn
{
    private static bool asked;
    private static float nextCheck;

    // Hydra and Malum both carry the window; only the one that loaded first uses it.
    private static bool Hydras => HydraOverlay.AndroidShared.IsOwner;

    internal static bool IsOpen => Hydras ? HydraOverlay.AccountPanel.Visible : MalumOverlay.AccountPanel.Visible;
    internal static string Note => Hydras ? HydraOverlay.AccountLogin.Note : MalumOverlay.AccountLogin.Note;
    private static bool Refused => Hydras ? HydraOverlay.AccountLogin.Used : MalumOverlay.AccountLogin.Used;

    private static bool Switching => Hydras ? HydraOverlay.AccountSwitch.Busy : MalumOverlay.AccountSwitch.Busy;

    internal static void Open(string message = "")
    {
        if (Hydras) HydraOverlay.AccountPanel.Open(message);
        else MalumOverlay.AccountPanel.Open(message);
    }

    internal static void Tick()
    {
        if (Hydras) HydraOverlay.AccountSwitch.Tick();
        else MalumOverlay.AccountSwitch.Tick();
        if (asked || Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + 0.5f;

        // Only on the main menu, and only after the game has finished logging in by itself
        if (MenuPlugin.Window.ShowsUpdate || !DestroyableSingleton<EOSManager>.InstanceExists || !DestroyableSingleton<EOSManager>.Instance.HasFinishedLoginFlow()) return;
        if (DataManager.Player?.Account == null || Object.FindObjectOfType<MainMenuManager>() == null) return;
        asked = true;

        EOSManager.AccountLoginStatus status = DataManager.Player.Account.LoginStatus;
        bool online = Application.internetReachability != NetworkReachability.NotReachable;
        bool open = online && !Switching && (status is EOSManager.AccountLoginStatus.TempAccount or EOSManager.AccountLoginStatus.Offline);
        Platform.Log.LogInfo($"Account: {status}{(open ? ", opening the sign-in window" : "")}");
        if (!open) return;
        MenuPlugin.Window.Close();
        OldMenus.Close();
        Open(Refused ? "The game didn't accept your last sign-in. Sign in again." : "");
    }
}
