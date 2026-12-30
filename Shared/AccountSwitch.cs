// Changes the account while the game is open: signing in, another account, or playing as a guest. The game does it itself, the
// same way as its own Sign In button and its own guest login. Only at the main menu, so it never happens in a lobby or match.

using System;
using AmongUs.Data;
using UnityEngine.SceneManagement;

#if HYDRA
namespace HydralumAndroid.Hydra;
#else
namespace HydralumAndroid.Malum;
#endif

internal static class AccountSwitch
{
    private enum To { Nothing, Account, Guest }

    private const long LookEvery = 500, Idle = 2000, Longest = 45_000, TryAgain = 60_000;
    private static To wanted, doing;
    private static long nextLook, ends, nextTry;
    private static IntPtr before;

    internal static bool IsGuest { get; private set; }
    internal static bool Busy => doing != To.Nothing;
    internal static bool SigningIn => doing == To.Account || wanted == To.Account;

    // What to say after asking for it
    internal static string ToAccount() => Ask(To.Account, "Signing in...", "You'll be signed in at the main menu.");
    internal static string ToGuest() => Ask(To.Guest, "Changing to a guest account...", "You'll be a guest at the main menu.");

    private static string Ask(To to, string now, string later)
    {
        wanted = to;
        nextLook = 0;
        return AtMainMenu ? now : later;
    }

    private static bool AtMainMenu => SceneManager.GetActiveScene().name == "MainMenu";

    // Every frame, from the plugin that owns the sign-in.
    internal static void Tick()
    {
        long now = Environment.TickCount64;
        if (now < nextLook) return;
        nextLook = now + LookEvery;

        if (!DestroyableSingleton<EOSManager>.InstanceExists || DataManager.Player?.Account == null) return;
        EOSManager game = DestroyableSingleton<EOSManager>.Instance;
        if (!game.HasFinishedLoginFlow()) return;       // the game's own login when it starts
        EOSManager.AccountLoginStatus status = DataManager.Player.Account.LoginStatus;
        IsGuest = status == EOSManager.AccountLoginStatus.TempAccount;

        if (doing != To.Nothing)
        {
            Follow(game, status, now);
            return;
        }
        if (status is EOSManager.AccountLoginStatus.LoggedIn or EOSManager.AccountLoginStatus.TempAccount) GuestChat.Look(game, IsGuest);
        if (AccountLogin.IsNew && wanted == To.Nothing) wanted = To.Account;
        if (wanted == To.Nothing)
        {
            if (status == EOSManager.AccountLoginStatus.LoggedIn) KeepSignedIn(game, now);
            return;
        }
        if (AtMainMenu) Start(game, now);
    }

    // The game logs in again by itself before its login ends, but with the sign-in it started with, which has ended by then.
    private static void KeepSignedIn(EOSManager game, long now)
    {
        nextLook = now + Idle;
        string newest = AccountLogin.Renewed();
        if (newest == null) return;
        if (game.platformAuthToken != newest)
        {
            game.platformAuthToken = newest;
            AndroidBoot.Log.LogInfo("The game has the renewed sign-in");
        }
        if (!game.silentLoginFailed || now < nextTry) return;
        nextTry = now + TryAgain;
        AndroidBoot.Log.LogInfo("The game couldn't renew its login, trying again with the newest sign-in");
        game.LoginSilentlyImpl();
    }

    private static void Start(EOSManager game, long now)
    {
        To to = wanted;
        wanted = To.Nothing;
        AccountLogin.Taken();
        if (to == To.Account && !AccountLogin.HasUsableToken) return;

        AndroidBoot.Log.LogInfo(to == To.Account ? "Signing in without a restart" : "Changing to a guest account");
        before = game.userId?.Pointer ?? IntPtr.Zero;
        ends = now + Longest;
        doing = to;
        AccountPanel.Visible = false;       // the game may ask something
        game.authExpiredCallbackTriggered = game.silentLoginFailed = false;
        ForgetLobbyPass();
        if (to == To.Account) game.LoginWithCorrectPlatform();
        else
        {
            game.ClearAuthToken();
            if (DestroyableSingleton<FriendsListManager>.InstanceExists) DestroyableSingleton<FriendsListManager>.Instance.OnSignOut();
            game.StartTempAccountFlow();
        }
    }

    private static void Follow(EOSManager game, EOSManager.AccountLoginStatus status, long now)
    {
        bool changed = (game.userId?.Pointer ?? IntPtr.Zero) != before;
        if (!changed && now < ends) return;
        To to = doing;
        doing = To.Nothing;
        ForgetLobbyPass();
        if (changed && IsGuest) game.friendCode = "";       // still the last account's
        nextLook = now + 5000;      // the game loads the account's things now

        bool worked = changed && (to == To.Guest ? IsGuest : status is EOSManager.AccountLoginStatus.LoggedIn or EOSManager.AccountLoginStatus.WaitingForParent);
        AndroidBoot.Log.LogInfo($"Account change: {(worked ? "done" : changed ? "not accepted" : "no answer")}, {status}");
        if (worked && status != EOSManager.AccountLoginStatus.WaitingForParent) GuestChat.Look(game, IsGuest);      // now, or a search right after this uses the last one's
        if (worked) AndroidShared.Toast(to == To.Account ? "Signed in." : "You're playing as a guest.");
        else if (to == To.Account && (changed || !AccountLogin.HasUsableToken)) AccountPanel.Open("The game didn't accept your sign-in. Sign in again.");
        else AccountPanel.Open("The game didn't answer. Check your internet and try again, or tap Close Game and start it again.");
    }

    // The game keeps its pass for finding lobbies, and that one is for the last account.
    private static void ForgetLobbyPass()
    {
        if (DestroyableSingleton<HttpMatchmakerManager>.InstanceExists) DestroyableSingleton<HttpMatchmakerManager>.Instance.token = null;
    }
}
