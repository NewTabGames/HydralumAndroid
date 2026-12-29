// No Zipline Cooldown on Android. Hydra's own part hooks ZiplineBehaviour.ResetTarget, which the Android game calls with junk
// for `this`, because that function never uses it. That can close the game, so the hook is blocked (Shared/AndroidRuntime.cs)
// and the cooldown is taken off here.

using HydraMenu.modules;
using UnityEngine;

namespace HydralumAndroid.Hydra;

internal static class Ziplines
{
    private static float next;
    private static string lastError;

    internal static void Tick()
    {
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + 0.25f;
        if (!ModuleManager.noZiplineCooldown.Enabled || ShipStatus.Instance == null) return;
        try
        {
            ZiplineBehaviour zipline = ShipStatus.Instance.TryCast<FungleShipStatus>()?.Zipline;
            ZiplineConsole used = zipline == null ? null : zipline.lastUsedConsole;
            if (used == null) return;
            if (used.CoolDown > 0f) used.CoolDown = 0f;
            if (used.destination != null && used.destination.CoolDown > 0f) used.destination.CoolDown = 0f;
        }
        catch (System.Exception ex)
        {
            if (ex.Message == lastError) return;
            lastError = ex.Message;
            AndroidBoot.Log.LogError($"No Zipline Cooldown: {ex}");
        }
    }
}
