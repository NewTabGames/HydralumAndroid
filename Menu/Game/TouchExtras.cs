// Things PC does with the scroll wheel or the movement keys, made to work with a finger.

using UnityEngine;
using Cheats = MalumMenu.CheatToggles;

namespace HydralumMobile;

internal static class TouchExtras
{
    internal const float NormalZoom = 3f, FarthestZoom = 15f;

    private static bool CanZoom => Camera.main != null && HudManager.InstanceExists && HudManager.Instance.UICamera != null;

    internal static float Zoom
    {
        get => CanZoom ? Camera.main.orthographicSize : NormalZoom;
        set
        {
            if (!CanZoom) return;
            // Malum puts the zoom back to normal every frame unless its Zoom Out is on.
            Cheats.zoomOut = value > NormalZoom;
            Camera.main.orthographicSize = value;
            HudManager.Instance.UICamera.orthographicSize = value;
            global::MalumMenu.Utils.AdjustResolution();
        }
    }

    // Freecam on PC reads the movement keys; here the on-screen joystick moves it, at the same speed.
    internal static void Tick()
    {
        if (!Cheats.freecam || PlayerControl.LocalPlayer == null || Camera.main == null || !HudManager.InstanceExists) return;
        IVirtualJoystick stick = HudManager.Instance.joystick;
        if (stick == null || stick.TryCast<KeyboardJoystick>() != null) return;   // a keyboard already moves it
        Vector2 move = stick.DeltaL;
        if (move.sqrMagnitude > 0.0001f) Camera.main.transform.position += new Vector3(move.x, move.y, 0) * (10f * Time.deltaTime);
    }
}
