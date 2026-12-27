// Keeps touches on the menu away from the game behind it. MalumMenuPlus already stops the game's buttons from
// seeing clicks that belong to one of its windows (PassiveUiElement_Patches); this adds the new menu and sign-in to that check,
// and stops the on-screen joysticks from picking up a finger that is on the menu. A finger that's already walking
// keeps walking while another one taps the menu.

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
        Patch(harmony, AccessTools.Method(typeof(global::MalumMenu.MalumCheats), nameof(global::MalumMenu.MalumCheats.TeleportCursorCheat)), "teleport taps", prefix: nameof(TeleportPrefix));
        Patch(harmony, AccessTools.Method(typeof(VirtualJoystick), nameof(VirtualJoystick.FixedUpdate)), "joystick", prefix: nameof(StickPrefix), postfix: nameof(StickPostfix));
        Patch(harmony, AccessTools.Method(typeof(ScreenJoystick), nameof(ScreenJoystick.FixedUpdate)), "touch joystick", prefix: nameof(TouchStickPrefix), postfix: nameof(TouchStickPostfix));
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

    // Whether a finger that lands here is the menu's (counted from the bottom, like touches are).
    internal static bool OnMenu(Vector2 point)
    {
        exact = true;
        try
        {
            overMenu ??= AccessTools.MethodDelegate<Func<Vector2, bool>>(AccessTools.Method(typeof(MalumGuard), "ComputeOverMenu"));
            return overMenu(new Vector2(point.x, Screen.height - point.y));
        }
        catch { return SignIn.IsOpen || MenuPlugin.Window.Covers(point, exact: true); }
        finally { exact = false; }
    }

    private static Func<Vector2, bool> overMenu;
    private static bool exact;
    private static float menuUntil;

    // The game only knows one mouse position, which can be the finger that walks. While another finger is on the menu,
    // and just after, the buttons behind the menu must not get its tap.
    private static bool FingerOnMenu
    {
        get
        {
            if (Platform.Fingers.OnMenu) menuUntil = Time.unscaledTime + 0.12f;
            return Time.unscaledTime < menuUntil;
        }
    }

    // `mousePosition` counts down from the top of the screen here; the menu counts up from the bottom.
    private static void OverMenu(Vector2 mousePosition, ref bool __result)
    {
        if (!__result) __result = SignIn.IsOpen || OldMenus.ButtonsCover(mousePosition) || MenuPlugin.Window.Covers(new Vector2(mousePosition.x, Screen.height - mousePosition.y), exact) || (!exact && FingerOnMenu);
    }

    private static void OverMenuNow(ref bool __result)
    {
        if (!__result) __result = SignIn.IsOpen || OldMenus.ButtonsCover(new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y)) || MenuPlugin.Window.Covers(Input.mousePosition) || FingerOnMenu;
    }

    // Only for a mouse; TouchExtras does it for fingers.
    private static bool TeleportPrefix() => !Platform.Fingers.Any;

    // Only for a mouse. Fingers are told apart after the joystick has picked one.
    private static bool Blocked => !Platform.Fingers.Any && Input.GetMouseButton(0) && MalumGuard.ShouldBlock();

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

    // It picked a finger that's on the menu: let go of it again, the way the game itself does.
    private static void StickPostfix(VirtualJoystick __instance)
    {
        VirtualJoystickController its = __instance.myController;
        if (its == null || its.fingerId < 0 || !Platform.Fingers.IsMenus(its.fingerId)) return;
        its.amTouching = null;
        its.fingerId = -1;
        its.MyTouch = null;
        __instance.DeltaL = Vector2.zero;
        __instance.IsDragged = false;
        if (__instance.Inner != null) __instance.Inner.transform.localPosition = new Vector3(0, 0, __instance.Inner.transform.localPosition.z);
    }

    // This one's `touchId` is the finger's place in the list, not its number.
    private static void TouchStickPostfix(ScreenJoystick __instance)
    {
        if (TouchExtras.Pinching) __instance.DeltaL = Vector2.zero;       // zooming isn't walking
        if (!Platform.Fingers.IsMenusAt(__instance.touchId)) return;
        __instance.touchId = -1;
        __instance.DeltaL = Vector2.zero;
    }
}
