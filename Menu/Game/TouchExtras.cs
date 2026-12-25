// Things PC does with the scroll wheel or the movement keys, made to work with a finger.

using System;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using Cheats = MalumMenu.CheatToggles;

namespace HydralumMobile;

internal static class TouchExtras
{
    private const float NormalZoom = 3f, FarthestZoom = 15f;

    internal static void Tick()
    {
        if (!noZoom)
        {
            try { Zoom(); }
            catch (Exception ex)
            {
                noZoom = true;
                Platform.LogError($"Zooming with two fingers doesn't work: {ex}");
            }
        }
        Freecam();
    }

    // ---- Zoom Out: two fingers instead of the scroll wheel. Malum puts it back to normal when it's switched off. ----

    private static bool noZoom;
    private static readonly Pinch pinch = new();
    private static readonly Func<Fingers.Touch, bool> free = IsFree;

    internal static bool Pinching => pinch.Active;

    private static void Zoom()
    {
        // Looked at all the time, so fingers that were already down when it's switched on aren't taken for new ones.
        float change = pinch.Look(Platform.Touches, free, WalkingFinger(), Time.unscaledTime, Screen.height * 0.03f);
        if (change == 1f || !Cheats.zoomOut || Camera.main == null || !HudManager.InstanceExists || HudManager.Instance.UICamera == null || SomethingOpen()) return;
        float now = Camera.main.orthographicSize, next = Mathf.Clamp(now * change, NormalZoom, FarthestZoom);
        if (Mathf.Abs(next - now) < 0.001f) return;
        Camera.main.orthographicSize = next;
        HudManager.Instance.UICamera.orthographicSize = next;
        global::MalumMenu.Utils.AdjustResolution();
    }

    private static Il2CppReferenceArray<Collider2D> under;

    // Not on the menu or one of the game's buttons. Found the way the game's own joystick does it.
    private static bool IsFree(Fingers.Touch touch)
    {
        if (!Cheats.zoomOut || Platform.Fingers.IsMenus(touch.Id)) return false;
        Camera camera = Camera.main;
        if (camera == null) return false;
        under ??= new Il2CppReferenceArray<Collider2D>(20);
        int found = Physics2D.OverlapPointNonAlloc(camera.ScreenToWorldPoint(touch.At), under, ~0);
        for (int i = 0; i < found; i++)
            if (under[i].GetComponent<PassiveButton>() != null || under[i].GetComponent<ButtonBehavior>() != null) return false;
        return true;
    }

    private static int WalkingFinger()
    {
        if (!Cheats.zoomOut || !HudManager.InstanceExists) return -1;
        VirtualJoystick stick = HudManager.Instance.joystick?.TryCast<VirtualJoystick>();
        return stick != null && stick.myController != null ? stick.myController.fingerId : -1;
    }

    // Two fingers mean something else there, or the game's own screens would shrink. The same ones Malum leaves alone, plus tasks and the map.
    private static bool SomethingOpen()
        => (HudManager.Instance.Chat != null && HudManager.Instance.Chat.IsOpenOrOpening)
        || Minigame.Instance != null
        || (MapBehaviour.Instance != null && MapBehaviour.Instance.IsOpen)
        || PlayerCustomizationMenu.Instance != null
        || (FriendsListUI.Instance != null && FriendsListUI.Instance.IsOpen)
        || (GameStartManager.InstanceExists && GameStartManager.Instance.RulesEditPanel != null && GameStartManager.Instance.RulesEditPanel.gameObject.activeSelf);

    // Freecam on PC reads the movement keys; here the on-screen joystick moves it, at the same speed.
    private static void Freecam()
    {
        if (!Cheats.freecam || PlayerControl.LocalPlayer == null || Camera.main == null || !HudManager.InstanceExists) return;
        IVirtualJoystick stick = HudManager.Instance.joystick;
        if (stick == null || stick.TryCast<KeyboardJoystick>() != null) return;   // a keyboard already moves it
        Vector2 move = stick.DeltaL;
        if (move.sqrMagnitude > 0.0001f) Camera.main.transform.position += new Vector3(move.x, move.y, 0) * (10f * Time.deltaTime);
    }
}
