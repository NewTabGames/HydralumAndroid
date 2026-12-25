// Keeps touches on the menu away from the game behind it. MalumMenuPlus already stops the game's buttons from
// seeing clicks that belong to one of its windows (PassiveUiElement_Patches); this adds the new menu and sign-in to that check,
// and stops the on-screen joysticks from picking up a finger that is on the menu.

using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using MalumGuard = MalumMenu.PassiveUiElement_Patches;

namespace HydralumMobile;

internal static class InputGuard
{
    internal static void Install(Harmony harmony)
    {
        Patch(harmony, AccessTools.Method(typeof(MalumGuard), "ComputeOverMenu"), "game buttons", postfix: nameof(OverMenu));
        Patch(harmony, AccessTools.Method(typeof(global::MalumMenu.MalumESP), nameof(global::MalumMenu.MalumESP.IsMouseOverActiveMenuGUI)), "map and vent taps", postfix: nameof(OverMenuNow));
        Patch(harmony, AccessTools.Method(typeof(VirtualJoystick), nameof(VirtualJoystick.FixedUpdate)), "joystick", prefix: nameof(StickPrefix));
        Patch(harmony, AccessTools.Method(typeof(ScreenJoystick), nameof(ScreenJoystick.FixedUpdate)), "touch joystick", prefix: nameof(TouchStickPrefix));
    }

    private static void Patch(Harmony harmony, MethodInfo target, string what, string prefix = null, string postfix = null)
    {
        try
        {
            if (target == null) throw new MissingMethodException("the PC code changed");
            harmony.Patch(target,
                prefix: prefix == null ? null : new HarmonyMethod(typeof(InputGuard), prefix),
                postfix: postfix == null ? null : new HarmonyMethod(typeof(InputGuard), postfix));
        }
        catch (Exception ex)
        {
            Platform.LogError($"Taps on the menu may also reach the game ({what}): {ex.Message}");
        }
    }

    // `mousePosition` counts down from the top of the screen here; the menu counts up from the bottom.
    private static void OverMenu(Vector2 mousePosition, ref bool __result)
    {
        if (!__result) __result = SignIn.IsOpen || OldMenus.ButtonsCover(mousePosition) || MenuPlugin.Window.Covers(new Vector2(mousePosition.x, Screen.height - mousePosition.y));
    }

    private static void OverMenuNow(ref bool __result)
    {
        if (!__result) __result = SignIn.IsOpen || OldMenus.ButtonsCover(new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y)) || MenuPlugin.Window.Covers(Input.mousePosition);
    }

    private static bool Blocked => Input.GetMouseButton(0) && MalumGuard.ShouldBlock();

    private static bool StickPrefix(VirtualJoystick __instance)
    {
        if (!Blocked) return true;
        __instance.DeltaL = Vector2.zero;
        return false;
    }

    private static bool TouchStickPrefix(ScreenJoystick __instance)
    {
        if (!Blocked) return true;
        __instance.DeltaL = Vector2.zero;
        return false;
    }
}
