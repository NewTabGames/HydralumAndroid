// Hydra-specific hooks for the Android layer (Shared/AndroidRuntime.cs). These patch classes are picked
// up by Hydra's own harmony.PatchAll(), so nothing in Hydra-main/src needs to change.

using HarmonyLib;
using HydraMenu;
using HydraMenu.ui;
using UnityEngine;

namespace HydralumAndroid.Hydra;

internal static class PluginGlue
{
    internal static void Register()
    {
        AndroidShared.RegisterMenu("Hydra",
            () => global::HydraMenu.Hydra.mainUI != null && global::HydraMenu.Hydra.mainUI.visible,
            open =>
            {
                if (global::HydraMenu.Hydra.mainUI == null) return;
                global::HydraMenu.Hydra.mainUI.visible = open;
                if (open) MainUI.windowPosition = ClampOnScreen(MainUI.windowPosition, MainUI.WindowSize);
            });
    }

    private static Vector2 ClampOnScreen(Vector2 pos, Vector2 size)
    {
        float right = Mathf.Max(0, Screen.width - size.x);
        return new Vector2(
            Mathf.Clamp(pos.x, Mathf.Min(TouchOverlay.LeftRoom, right), right),      // beside the buttons when there's room
            Mathf.Clamp(pos.y, 0, Mathf.Max(0, Screen.height - size.y)));
    }

    // Phones have far more pixels per inch than a monitor: start Hydra larger. Runs once, and only raises
    // the scale (a scale you set yourself in Menu > UI Scale, up to Hydra's 2.0 limit, is kept).
    private static bool scaled;
    private static int openFor;

    // Malum's Switch button puts it where Malum was, which can be partly off the screen.
    internal static void Tick()
    {
        bool open = AndroidShared.IsOpen("Hydra");
        openFor = open ? Mathf.Min(openFor + 1, 3) : 0;
        // Twice: Hydra makes the window wider for the font when it's first drawn
        if (openFor is 1 or 2) MainUI.windowPosition = ClampOnScreen(MainUI.windowPosition, MainUI.WindowSize);
    }

    internal static void AutoScaleOnce()
    {
        if (scaled) return;
        scaled = true;
        float auto = Mathf.Clamp(Screen.height / 560f, 1f, 2f);
        if (MainUI.scale < auto) MainUI.scale = auto;
        MainUI.windowPosition = ClampOnScreen(MainUI.windowPosition, MainUI.WindowSize);
    }
}

[HarmonyPatch(typeof(MainUI), nameof(MainUI.Update))]
internal static class HydraAndroid_Update
{
    private static void Postfix()
    {
        AndroidPatching.Tick();
        LowLevels.Tick();
        Ziplines.Tick();
        TouchOverlay.Tick();
        PluginGlue.Tick();
    }
}

[HarmonyPatch(typeof(MainUI), nameof(MainUI.OnGUI))]
internal static class HydraAndroid_OnGUI
{
    private static void Prefix() => PluginGlue.AutoScaleOnce();
    private static void Postfix() => TouchOverlay.OnGUI();
}
