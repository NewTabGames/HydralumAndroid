// An on-screen joystick for driving a dummy in Dummies > Control. It shows, near the bottom left, only while the menu is
// closed and Control is active (so you can watch the dummy). It reads one finger directly, like the floating button,
// and writes the direction to DummyTools.Drive each frame.

using UnityEngine;
using UnityEngine.UI;

namespace HydralumMobile;

internal sealed class ControlStick
{
    private readonly RectTransform root, knob;
    private readonly float scale;
    private readonly float radius;      // how far the knob can travel (dp, like every size here)
    private bool holding;

    internal ControlStick(RectTransform parent, float scale)
    {
        this.scale = scale;
        const float size = 140f;
        radius = size * 0.32f;

        Image ring = Kit.Box("ControlStick", parent, new Color(Style.SolidRail.r, Style.SolidRail.g, Style.SolidRail.b, 0.72f));
        Kit.Round(ring, 28f);
        root = ring.rectTransform;
        root.anchorMin = root.anchorMax = root.pivot = Vector2.zero;
        root.sizeDelta = new Vector2(size, size);
        root.anchoredPosition = new Vector2(190f, 24f);   // right of the game's own joystick, clear of the Hydralum button

        var label = Kit.Label("Hint", root, "move dummy", Style.NoteSize, Style.Muted, TMPro.TextAlignmentOptions.Center);
        Kit.TopLeft(label.rectTransform, 0, size - 18f, size, 16f);
        Kit.Fit(label, Style.NoteSize, size - 8f, 16f);

        Image face = Kit.Box("Knob", root, Style.Knob);
        Kit.Round(face, size * 0.21f);
        knob = face.rectTransform;
        knob.anchorMin = knob.anchorMax = knob.pivot = new Vector2(0.5f, 0.5f);   // so a position of zero is the middle
        knob.sizeDelta = new Vector2(size * 0.42f, size * 0.42f);
        Center();
    }

    private Vector2 CenterPixels()
    {
        Vector2 at = root.anchoredPosition;
        return new Vector2(at.x + root.sizeDelta.x / 2f, at.y + root.sizeDelta.y / 2f) * scale;
    }

    private void Center() => knob.anchoredPosition = Vector2.zero;

    internal void SetActive(bool on)
    {
        if (root.gameObject.activeSelf == on) return;
        root.gameObject.SetActive(on);
        if (!on) { holding = false; Center(); DummyTools.Drive(Vector2.zero); }
    }

    internal bool Active => root.gameObject.activeSelf;

    internal void Tick()
    {
        Platform.Pointer(out Vector2 point, out bool down, out bool held);
        Vector2 center = CenterPixels();
        if (down && (point - center).magnitude <= root.sizeDelta.x / 2f * scale) holding = true;
        if (!holding) return;

        if (!held) { holding = false; Center(); DummyTools.Drive(Vector2.zero); return; }

        Vector2 offset = Vector2.ClampMagnitude((point - center) / scale, radius);
        knob.anchoredPosition = offset;
        DummyTools.Drive(offset / radius);
    }

    // The finger is on the stick, so the game must ignore it.
    internal bool Covers(Vector2 point) => Active && (point - CenterPixels()).magnitude <= root.sizeDelta.x / 2f * scale;
}
