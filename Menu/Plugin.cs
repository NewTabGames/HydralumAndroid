// Hydralum's touch menu for Android: one menu over both Hydra and MalumMenuPlus. It has no cheats of its own; it
// switches the settings those two already have. Without this DLL they fall back to their own windows.

using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using UnityEngine;
using HydraShared = HydralumAndroid.Hydra.AndroidShared;
using MalumShared = HydralumAndroid.Malum.AndroidShared;
using ButtonStore = HydralumAndroid.Malum.GameButtonStore;

namespace HydralumMobile;

[BepInPlugin("com.newtabgames.hydralum.androidmenu", "Hydralum Menu", HydralumAndroidBrand.Version)]
[BepInDependency("com.mrd.hydramenu")]
[BepInDependency(global::MalumMenu.MalumMenu.Id)]
public class MenuPlugin : BasePlugin
{
    internal static MenuWindow Window;

    public override void Load()
    {
        Platform.Log = Log;
        Errors.Start();
        Platform.Bind(Config);

        Window = new MenuWindow(MenuPages.All());
        Window.HideFloating = () => !Platform.GameLoaded || OldMenus.AnyOpen || SignIn.IsOpen;
        Window.OpenPc = OldMenus.Open;
        Window.Disable = SettingsPages.Eject;
        HydraShared.PickMenuType = MalumShared.PickMenuType = OldMenus.PickType;
        ScreenTools.Say = message => Window.Say(message);
        ButtonStore.Word = GameButtons.Word;
        ButtonStore.SetWord = GameButtons.SetWord;
        ButtonStore.Font = () => Platform.ButtonFont;
        ButtonStore.ChooseFont = Fonts.ChooseForButtons;
        HydralumAndroid.Malum.MainMenuGlue.Font = Fonts.ForMainMenu;
        var harmony = new Harmony("com.newtabgames.hydralum.androidmenu");
        InputGuard.Install(harmony);
        UnityErrors.Install(harmony);
        RoundStart.Install(harmony);
        ChatCommands.Install(harmony);
        PlayersPages.Extras = HostPages.ForPlayer;
        AddComponent<MenuDriver>();

        // Both menus carry a copy of the old floating button; this one replaces it.
        HydraShared.HasNewMenu = MalumShared.HasNewMenu = true;
        Log.LogInfo("Hydralum Menu ready");
    }
}

public class MenuDriver : MonoBehaviour
{
    private string lastError, lastButtonError;
    private bool removed, started, updateShown;
    private float tabTime = Smooth.LeastTime;

    public MenuDriver(IntPtr ptr) : base(ptr) { }

    // Force DTLS is on by default now. Settings saved before that say off, so those are changed once.
    private static void DtlsOnce()
    {
        if (Platform.DtlsDone) return;
        Platform.DtlsDone = true;
        if (global::HydraMenu.modules.ModuleManager.forceDtls.Enabled) return;
        global::HydraMenu.modules.ModuleManager.forceDtls.Enabled = true;
        global::HydraMenu.Hydra.config.SaveConfig(global::HydraMenu.Hydra.config.currentConfig);
    }

    // The same for two that are off by default now.
    private static void OffOnce()
    {
        if (Platform.OffDone) return;
        Platform.OffDone = true;
        global::MalumMenu.CheatToggles.replayRecording = false;
        if (System.IO.Directory.Exists(global::MalumMenu.ProfileManager.ProfilesDir))
            foreach (string profile in System.IO.Directory.GetFiles(global::MalumMenu.ProfileManager.ProfilesDir, "*.txt"))
            {
                string text = System.IO.File.ReadAllText(profile), off = text.Replace("replayRecording = True", "replayRecording = False");
                if (off != text) System.IO.File.WriteAllText(profile, off);
            }
        if (!global::HydraMenu.modules.ModuleManager.moveInVents.Enabled) return;
        global::HydraMenu.modules.ModuleManager.moveInVents.Enabled = false;
        global::HydraMenu.Hydra.config.SaveConfig(global::HydraMenu.Hydra.config.currentConfig);
    }

    // Hydra and Malum ask the backend; this only reads their answer.
    private static string NeedsUpdate()
        => AppDomain.CurrentDomain.GetData("HydralumOutdated") is true
            ? (AppDomain.CurrentDomain.GetData("HydralumRequiredVersion") as string ?? "a newer one").TrimStart('v', 'V')
            : null;

    private static void Log(string message) => Platform.Log.LogInfo(message);

    // Swiping the game away comes after this, and would stop a save that is still being written.
    private void OnApplicationPause(bool away)
    {
        if (!away || !started || removed) return;
        SessionLog.Paused();
        try { Hud.SaveNow(); Saving.Finish(); }
        catch (Exception ex) { Platform.LogError($"Saving: {ex}"); }
    }

    private void Update()
    {
        try
        {
            if (removed) return;
            Smooth.FrameStart();
            SessionLog.Tick();
            if (global::MalumMenu.MalumMenu.isPanicked) { removed = true; GameButtons.Restore(); MenuPlugin.Window.Remove(); if (Platform.HighRefresh) RefreshRate.Ask(false); ScreenTools.Restore(); return; }
            if (!started)
            {
                started = true;
                Platform.StartTheme();
                if (!Platform.Pc) OldMenus.CloseSmall();
                Saving.Start();
                DtlsOnce();
                OffOnce();
                Lag.Start();
                Log($"Screen: {Screen.width}x{Screen.height}, phone {Platform.DisplaySize.x}x{Platform.DisplaySize.y}, density {Platform.Dpi}");
                if (Platform.HighRefresh && RefreshRate.Ask(true)) global::MalumMenu.CheatToggles.unlockFps = true;
            }
            if (MenuPlugin.Window.UpdateTo == null) MenuPlugin.Window.UpdateTo = NeedsUpdate();
            ScreenTools.Tick(Time.unscaledDeltaTime);
            Platform.TickText();
            Commands.Tick();
            if (MenuPlugin.Window.IsOpen && HydraShared.Toasts.TryDequeue(out string said)) MenuPlugin.Window.Say(said);
            MenuPlugin.Window.Tick();
            if (!updateShown && MenuPlugin.Window.ShowsUpdate)
            {
                updateShown = true;
                AppDomain.CurrentDomain.SetData(HydralumAndroidBrand.UpdateShownKey, true);   // Hydra and Malum stop drawing theirs over it
                Log($"Update required: {MenuPlugin.Window.UpdateTo}");
            }
            RoundStart.Tick();
            TouchExtras.Tick();
            HostTools.Tick();
            LookTools.Tick();
            OldMenus.Resize();
            SignIn.Tick();
            EditedFiles.Tick();
            Smooth.Tick(MenuPlugin.Window.UpdateTo != null);
            if (Smooth.Preparing && !MenuPlugin.Window.IsOpen && LobbyBehaviour.Instance == null && ShipStatus.Instance == null) Smooth.Prepare();
            else if (!MenuPlugin.Window.AllAhead && Platform.GameLoaded && ShipStatus.Instance == null && (MenuPlugin.Window.IsOpen || LobbyBehaviour.Instance == null)) MenuPlugin.Window.MakeAhead(tabTime = Smooth.TabTime(tabTime, Time.unscaledDeltaTime, Lag.Limit));
            Smooth.FrameEnd();
        }
        catch (Exception ex)
        {
            string error = ex.ToString();
            if (error == lastError) return;   // log a repeating error once
            lastError = error;
            Platform.LogError($"Menu: {error}");
        }
    }

    private void LateUpdate()
    {
        if (removed) return;
        try
        {
            GameButtons.Tick();
            MainMenuFix.Tick();
        }
        catch (Exception ex)
        {
            string error = ex.ToString();
            if (error == lastButtonError) return;
            lastButtonError = error;
            Platform.LogError($"After the game's frame: {error}");
        }
    }
}

// The original Hydra and Malum windows: PC Version in Menu Type. Their keys also open them on an emulator.
internal static class OldMenus
{
    internal static bool AnyOpen => HydraShared.IsOpen("Hydra") || HydraShared.IsOpen("Malum");

    // The one that was used last. Their own Switch buttons go to the other.
    internal static void Open() => HydraShared.SetOpen(global::MalumMenu.MenuUI.lastOpenedWasHydra ? "Hydra" : "Malum", true);

    internal static void Close()
    {
        HydraShared.SetOpen("Hydra", false);
        HydraShared.SetOpen("Malum", false);
    }

    // Malum can keep its small windows on the screen, but only the PC Version has the switch for that.
    internal static void CloseSmall() => global::MalumMenu.MalumMenu.menuKeepSubwindowsOpen.Value = false;

    // Their Menu Type button: back to the touch menu, on the page to pick another one.
    internal static void PickType()
    {
        Close();
        CloseSmall();
        if (Platform.Pc) Platform.Type = Platform.TouchType;
        MenuPlugin.Window.OpenAt(SettingsPages.TypePage);
    }

    // `point` counts down from the top of the screen.
    internal static bool ButtonsCover(Vector2 point) => HydralumAndroid.Hydra.TouchOverlay.Covers(point) || HydralumAndroid.Malum.TouchOverlay.Covers(point);

    // Two fingers on one of their windows, like on the touch menus that can be moved.
    private static readonly Pinch pinch = new();
    private static readonly Func<Fingers.Touch, bool> onWindow = touch => AnyOpen && Platform.Fingers.IsMenus(touch.Id) && !ButtonsCover(new Vector2(touch.At.x, Screen.height - touch.At.y));
    private static bool resizing, resizingHydra;

    internal static void Resize()
    {
        float change = pinch.Look(Platform.Touches, onWindow, -1, Time.unscaledTime, Screen.height * 0.03f);
        bool hydra = HydraShared.IsOpen("Hydra");
        if (pinch.Active && AnyOpen)
        {
            resizing = true;
            resizingHydra = hydra;
            GUIUtility.hotControl = 0;      // what the fingers landed on isn't tapped or dragged any more
            if (hydra) global::HydraMenu.ui.MainUI.scale = Mathf.Clamp(global::HydraMenu.ui.MainUI.scale / change, 0.5f, 2f);
            else global::MalumMenu.MenuUI.uiScale = Mathf.Clamp(global::MalumMenu.MenuUI.uiScale / change, 0.5f, 2f);
        }
        else if (resizing)
        {
            resizing = false;
            // Saved right away, as the size without what a changed Resolution adds to it
            if (resizingHydra) Saving.KeepInHydra("UiScale", global::HydraMenu.ui.MainUI.scale / lastFactor);
            else if (global::MalumMenu.MalumMenu.menuScale != null)
            {
                global::MalumMenu.MalumMenu.menuScale.Value = global::MalumMenu.MenuUI.uiScale / lastFactor;
                Saving.Keep(global::MalumMenu.MalumMenu.menuScale);
            }
        }
    }

    // Their size at the resolution the game started with
    private static float hydraSize, malumSize, hydraSet, malumSet, lastFactor = 1f;

    internal static void Rescale(float factor)
    {
        if (global::HydraMenu.ui.MainUI.scale != hydraSet) hydraSize = global::HydraMenu.ui.MainUI.scale / lastFactor;       // changed by hand since
        if (global::MalumMenu.MenuUI.uiScale != malumSet) malumSize = global::MalumMenu.MenuUI.uiScale / lastFactor;
        global::HydraMenu.ui.MainUI.scale = hydraSet = Mathf.Clamp(hydraSize * factor, 0.5f, 2f);
        global::MalumMenu.MenuUI.uiScale = malumSet = Mathf.Clamp(malumSize * factor, 0.5f, 2f);
        lastFactor = factor;
    }
}
