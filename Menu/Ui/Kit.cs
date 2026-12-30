// Small helpers that make Unity UI objects: flat boxes, text and buttons, placed by hand (no layout groups, so
// nothing recalculates while you scroll).

using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HydralumMobile;

[Flags]
internal enum Corners { TopLeft = 1, TopRight = 2, BottomLeft = 4, BottomRight = 8, Top = 3, Left = 5, All = 15 }

internal static class Kit
{
    internal static TMP_FontAsset Font;

    internal static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name);
        go.layer = 5; // UI
        var rt = go.AddComponent<RectTransform>();
        rt.SetParent(parent, false);
        return rt;
    }

    internal static Image Box(string name, Transform parent, Color color, bool takesTouch = false)
    {
        var image = Rect(name, parent).gameObject.AddComponent<Image>();
        Paint(image, color, isNew: true);
        image.raycastTarget = takesTouch;
        return image;
    }

    internal static TextMeshProUGUI Label(string name, Transform parent, string text, float size, Color color,
        TextAlignmentOptions align = TextAlignmentOptions.Left, bool wrap = false, bool rich = false)
    {
        var label = Rect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        if (Font != null) label.font = Font;
        label.raycastTarget = false;
        label.richText = rich;
        SetWrap(label, wrap);
        label.overflowMode = TextOverflowModes.Overflow;   // text is never cut off: it wraps, or Fit makes it smaller
        label.fontSize = size;
        Paint(label, color, isNew: true);
        label.alignment = align;
        label.text = text ?? "";
        return label;
    }

    internal static void Paint(Graphic graphic, Color color, bool isNew = false)
    {
        if (!isNew) Theme.Drop(graphic);
        if (color.r < 0f) Theme.Add(graphic, color.a, dark: color.r < -1.5f);
        else graphic.color = color;
    }

    // A flat button: `rest` normally, lighter while it's pressed.
    internal static Image Button(string name, Transform parent, Color rest, Action click)
    {
        var image = Box(name, parent, Color.white, true);
        Round(image, Style.ButtonRadius);
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        SetRest(button, rest);
        Platform.OnClick(button, click);
        return image;
    }

    internal static void SetRest(Button button, Color rest)
    {
        ColorBlock colors = button.colors;
        colors.normalColor = rest;
        colors.highlightedColor = rest;
        colors.selectedColor = rest;
        colors.disabledColor = rest;
        colors.pressedColor = Lighter(rest);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0f;   // a new button starts out white, and fading from that flashes the whole page
        button.colors = colors;
    }

    private static Color Lighter(Color c) => c.a <= 0f || c == Style.Page || c == Style.Rail ? Style.Pressed : Color.Lerp(c, Color.white, 0.18f);

    // ---- placing (parent-relative, y goes down from the top edge) --------------------------------------------

    // Fills the parent, minus these margins.
    internal static void Fill(RectTransform rt, float left = 0, float top = 0, float right = 0, float bottom = 0)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
    }

    // Full width, `height` tall, `y` below the parent's top edge.
    internal static void Across(RectTransform rt, float y, float height, float left = 0, float right = 0)
    {
        rt.anchorMin = new Vector2(0, 1);
        rt.anchorMax = new Vector2(1, 1);
        rt.pivot = new Vector2(0.5f, 1);
        rt.offsetMin = new Vector2(left, -y - height);
        rt.offsetMax = new Vector2(-right, -y);
    }

    // Fixed size, measured from the parent's top-left corner.
    internal static void TopLeft(RectTransform rt, float x, float y, float width, float height)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(width, height);
    }

    // Fixed size, halfway down the parent's left edge.
    internal static void MiddleLeft(RectTransform rt, float x, float width, float height)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 0.5f);
        rt.anchoredPosition = new Vector2(x, 0);
        rt.sizeDelta = new Vector2(width, height);
    }

    // Fixed size, halfway down the parent's right edge.
    internal static void MiddleRight(RectTransform rt, float x, float width, float height)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 0.5f);
        rt.anchoredPosition = new Vector2(-x, 0);
        rt.sizeDelta = new Vector2(width, height);
    }

    // Fixed size, measured from the parent's top-right corner.
    internal static void TopRight(RectTransform rt, float x, float y, float width, float height)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 1);
        rt.anchoredPosition = new Vector2(-x, -y);
        rt.sizeDelta = new Vector2(width, height);
    }

    // Round ends, for a box this tall. One circle is drawn once and stretched in the middle.
    internal static void MakeRound(Image image, float height)
    {
        SetRound(image, height / 2f, Corners.All);
    }

    // The Rounded setting: round corners of this size, or nothing while it's off.
    internal static void Round(Image image, float radius, Corners corners = Corners.All)
    {
        if (Style.Rounded) SetRound(image, radius, corners);
    }

    private static void SetRound(Image image, float radius, Corners corners)
    {
        ref Sprite sprite = ref circles[(int)corners];
        if (sprite == null) sprite = MakeCircle(corners);
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = CircleSize / 2f / radius;
    }

    // A thin line around the inside of a box, in the accent colour.
    internal static void Outline(RectTransform around, float width, float radius, bool round = false)
    {
        if (!Style.Rounded && !round)
        {
            RectTransform lines = Rect("Border", around);
            Fill(lines);
            Across(Box("Top", lines, Style.Accent).rectTransform, 0, width);
            RectTransform bottom = Box("Bottom", lines, Style.Accent).rectTransform;
            bottom.anchorMin = Vector2.zero;
            bottom.anchorMax = new Vector2(1, 0);
            bottom.offsetMin = Vector2.zero;
            bottom.offsetMax = new Vector2(0, width);
            foreach (int x in new[] { 0, 1 })
            {
                RectTransform side = Box(x == 0 ? "Left" : "Right", lines, Style.Accent).rectTransform;
                side.anchorMin = new Vector2(x, 0);
                side.anchorMax = new Vector2(x, 1);
                side.offsetMin = new Vector2(-width * x, width);
                side.offsetMax = new Vector2(width * (1 - x), -width);
            }
            return;
        }
        Image ring = Box("Border", around, Style.Accent);
        Fill(ring.rectTransform);
        if (ringSprite == null) ringSprite = MakeCircle(Corners.All, CircleSize / 2f * (1f - width / radius));
        ring.sprite = ringSprite;
        ring.type = Image.Type.Sliced;
        ring.fillCenter = false;
        ring.pixelsPerUnitMultiplier = CircleSize / 2f / radius;
    }

    private static Sprite ringSprite;
    private static Sprite logo;
    private static bool logoFailed;

    // In its own shape, Rounded or not. Null when the picture can't be loaded.
    internal static Sprite Logo()
    {
        if (logo != null || logoFailed) return logo;
        try
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true);       // with smaller copies, so it stays smooth when it's drawn small
            if (!ImageConversion.LoadImage(texture, Platform.LogoFile(), false)) throw new Exception("not a picture");
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Trilinear;
            texture.hideFlags |= HideFlags.HideAndDontSave;
            logo = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            logo.hideFlags |= HideFlags.HideAndDontSave;
        }
        catch (Exception ex)
        {
            logoFailed = true;
            Platform.LogError($"Logo: {ex}");
        }
        return logo;
    }

    private const int CircleSize = 128;
    private static readonly Sprite[] circles = new Sprite[16];

    // A circle, or one with some of its quarters filled out to a square corner. Empty up to `hole` from the middle.
    private static Sprite MakeCircle(Corners corners, float hole = 0)
    {
        var texture = new Texture2D(CircleSize, CircleSize, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;      // or the far side shows as a faint line along square corners
        float middle = CircleSize / 2f;
        for (int y = 0; y < CircleSize; y++)
        for (int x = 0; x < CircleSize; x++)
        {
            float away = Mathf.Sqrt((x + 0.5f - middle) * (x + 0.5f - middle) + (y + 0.5f - middle) * (y + 0.5f - middle));
            Corners here = y >= middle ? x < middle ? Corners.TopLeft : Corners.TopRight : x < middle ? Corners.BottomLeft : Corners.BottomRight;
            texture.SetPixel(x, y, new Color(1f, 1f, 1f, ((corners & here) != 0 ? Mathf.Clamp01(middle - away) : 1f) * (hole > 0 ? Mathf.Clamp01(away - hole) : 1f)));
        }
        texture.Apply();
        var sprite = Sprite.Create(texture, new Rect(0, 0, CircleSize, CircleSize), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(middle, middle, middle, middle));
        texture.hideFlags |= HideFlags.HideAndDontSave;    // changing scenes would throw them away
        sprite.hideFlags |= HideFlags.HideAndDontSave;
        return sprite;
    }

    private static void SetWrap(TextMeshProUGUI label, bool wrap)
    {
        label.enableWordWrapping = wrap;
    }

    private static bool Wraps(TextMeshProUGUI label) => label.enableWordWrapping;

    // For text in a box that can't grow: a little smaller if that's enough, otherwise on more lines.
    internal static void Fit(TextMeshProUGUI label, float size, float width, float height)
    {
        SetWrap(label, false);
        label.fontSize = size;
        float needs = TextWidth(label);
        if (needs <= width) return;
        float smaller = size * width / needs * 0.99f;
        if (smaller >= size * 0.8f) { label.fontSize = smaller; return; }
        SetWrap(label, true);
        for (float at = size; at >= 7f; at -= 0.5f)
        {
            label.fontSize = at;
            if (TextHeight(label, width) <= height && WordWidth(label) <= width) return;
        }
    }

    // The widest single word: any narrower than this and it would be split in the middle.
    internal static float WordWidth(TextMeshProUGUI label)
    {
        float widest = 0;
        foreach (string word in label.text.Split(' ', '\n')) widest = Mathf.Max(widest, Measure(label, word, 10000f, 100f).x);
        return widest;
    }

    internal static float TextWidth(TextMeshProUGUI label) => Measure(label, label.text, 10000f, 100f).x;
    internal static float TextHeight(TextMeshProUGUI label, float width) => Measure(label, label.text, width, 10000f).y;

    // Measuring is the slowest part of making a row, and pages keep showing the same words, so each is measured once.
    private const int MostMeasured = 4000;
    private static readonly Dictionary<(string text, float size, float width, float height, bool wrap, bool rich), Vector2> measured = new();

    internal static void ForgetSizes() => measured.Clear();      // for when the font itself changes

    private static Vector2 Measure(TextMeshProUGUI label, string text, float width, float height)
    {
        if (!label.isActiveAndEnabled) return label.GetPreferredValues(text, width, height);     // may be wrong, so not kept
        var key = (text ?? "", label.fontSize, width, height, Wraps(label), label.richText);
        if (measured.TryGetValue(key, out Vector2 size)) return size;
        if (measured.Count >= MostMeasured) measured.Clear();
        return measured[key] = label.GetPreferredValues(text, width, height);
    }

    internal static void SetText(TextMeshProUGUI label, string text)
    {
        text ??= "";
        if (label.text != text) label.text = text;
    }
}
