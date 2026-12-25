// MalumMenu-specific hooks for the Android layer (Shared/AndroidRuntime.cs). These patch classes are
// picked up by MalumMenu's own Harmony.PatchAll(), so nothing in MalumMenuPlus/MalumMenu-main/src changes.

using HarmonyLib;
using MalumMenu;
using UnityEngine;

namespace HydralumAndroid.Malum;

internal static class PluginGlue
{
    // Android game versions this build's interop (refs/interop/VERSION.txt) was generated for. Malum's
    // supportedAU only lists PC versions, so without this it shows an "incompatible" popup on Android.
    private static readonly string[] AndroidSupportedAU = { "2026.12.1" };

    internal static void Register()
    {
        foreach (string v in AndroidSupportedAU)
            if (!global::MalumMenu.MalumMenu.supportedAU.Contains(v))
                global::MalumMenu.MalumMenu.supportedAU.Add(v);

        AndroidShared.RegisterMenu("Malum",
            () => MenuUI.isGUIActive,
            open =>
            {
                MenuUI.isGUIActive = open;
                if (open)
                {
                    MenuUI.lastOpenedWasHydra = false;
                    KeepOnScreen();
                }
            });
    }

    // MalumMenu draws its window scaled around its top-left corner, so the visible size is size * uiScale.
    private static void KeepOnScreen()
    {
        Rect r = MenuUI._windowRect;
        float w = r.width * MenuUI.uiScale, h = r.height * MenuUI.uiScale;
        float right = Mathf.Max(0, Screen.width - w);
        r.x = Mathf.Clamp(r.x, Mathf.Min(TouchOverlay.LeftRoom, right), right);      // beside the buttons when there's room
        r.y = Mathf.Clamp(r.y, 0, Mathf.Max(0, Screen.height - h));
        MenuUI._windowRect = r;
    }

    // Phones have far more pixels per inch than a monitor: start MalumMenu larger so it fills most of the
    // screen height. Runs once and only raises the scale (your own Menu Scale setting above that is kept).
    private static bool scaled, wasOpen;

    // Hydra's Switch button puts it where Hydra was, which can be partly off the screen.
    internal static void Tick()
    {
        if (MenuUI.isGUIActive && !wasOpen) KeepOnScreen();
        wasOpen = MenuUI.isGUIActive;
    }

    internal static void AutoScaleOnce()
    {
        if (scaled) return;
        scaled = true;
        float auto = Mathf.Clamp(Screen.height * 0.92f / Mathf.Max(1, MenuUI.windowHeight), 1f, 2f);
        if (MenuUI.uiScale < auto) MenuUI.uiScale = auto;
        KeepOnScreen();
    }
}

[HarmonyPatch(typeof(MenuUI), "Update")]
internal static class MalumAndroid_Update
{
    private static void Postfix()
    {
        AndroidPatching.Tick();
        TouchOverlay.Tick();
        PluginGlue.Tick();
    }
}

[HarmonyPatch(typeof(MenuUI), nameof(MenuUI.OnGUI))]
internal static class MalumAndroid_OnGUI
{
    private static void Prefix() => PluginGlue.AutoScaleOnce();
    private static void Postfix() => TouchOverlay.OnGUI();
}
