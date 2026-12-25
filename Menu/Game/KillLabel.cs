// Visuals > Screen > Kill Button Text: your own word on the game's KILL button. Only you see it.

using UnityEngine;

namespace HydralumMobile;

internal static class KillLabel
{
    private static readonly LabelWord label = new();
    private static float next;

    internal static void Tick()
    {
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + 0.2f;
        Write(Platform.KillText.Trim());
    }

    internal static void Restore() => Write("");

    private static void Write(string word)
    {
        KillButton button = HudManager.InstanceExists ? HudManager.Instance.KillButton : null;
        label.Update(button != null ? button.buttonLabelText : null, word);
    }
}
