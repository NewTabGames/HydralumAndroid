// The "update required" screen. It covers everything and can't be closed: the only ways on are getting the new
// version or leaving the game, same as on PC. (The PC one is drawn with IMGUI, whose window doesn't show up here.)

using System;
using TMPro;
using UnityEngine;

namespace HydralumMobile;

internal static class UpdateScreen
{
    private static readonly Color Back = new Color(0.063f, 0.071f, 0.078f, 0.97f), Red = new Color(1f, 0.36f, 0.4f);
    private const float LogoSize = 56f, ButtonHeight = 46f;

    internal static RectTransform Build(RectTransform root, float screenWidth, float screenHeight, string needs, Action download, Action exit)
    {
        RectTransform back = Kit.Box("UpdateScreen", root, Back, true).rectTransform;
        Kit.Fill(back);
        float width = Mathf.Min(420f, screenWidth - 48f);
        RectTransform column = Kit.Rect("Column", back);

        TextMeshProUGUI title = Line(column, "Update Required", Style.TextSize * 1.5f, Red);
        TextMeshProUGUI versions = Line(column, $"You have {HydralumAndroidBrand.Version}. You need {needs}.", Style.TextSize, Style.Text);
        TextMeshProUGUI words = Line(column, "This version of Hydralum is outdated. Get the new one to keep playing.", Style.SmallSize, new Color(0.79f, 0.8f, 0.82f));

        float y = 0f;
        float text = Height(title, width) + 6f + Height(versions, width) + 6f + Height(words, width);
        float all = text + 20f + ButtonHeight + 10f + ButtonHeight;
        if (Kit.Logo() != null && all + LogoSize + 12f <= screenHeight - 24f)
        {
            var logo = Kit.Box("Logo", column, Color.white);
            logo.sprite = Kit.Logo();
            Kit.TopLeft(logo.rectTransform, (width - LogoSize) / 2f, 0, LogoSize, LogoSize);
            y = LogoSize + 12f;
        }
        y = Place(title, y, width) + 6f;
        y = Place(versions, y, width) + 6f;
        y = Place(words, y, width) + 20f;
        y = PlaceButton(column, "Download Update", new Color(0.12f, 0.5f, 0.34f), download, y, width) + 10f;
        y = PlaceButton(column, "Exit Game", Style.SolidControl, exit, y, width);

        column.anchorMin = column.anchorMax = column.pivot = new Vector2(0.5f, 0.5f);
        column.anchoredPosition = Vector2.zero;
        column.sizeDelta = new Vector2(width, y);
        return back;
    }

    private static TextMeshProUGUI Line(Transform into, string text, float size, Color color)
        => Kit.Label("Text", into, text, size, color, TextAlignmentOptions.Center, wrap: true);

    private static float Height(TextMeshProUGUI label, float width) => Mathf.Ceil(Kit.TextHeight(label, width)) + 2f;

    private static float Place(TextMeshProUGUI label, float y, float width)
    {
        float height = Height(label, width);
        Kit.TopLeft(label.rectTransform, 0, y, width, height);
        return y + height;
    }

    private static float PlaceButton(Transform into, string text, Color color, Action click, float y, float width)
    {
        var button = Kit.Button(text, into, color, click);
        Kit.TopLeft(button.rectTransform, 0, y, width, ButtonHeight);
        TextMeshProUGUI label = Kit.Label("Text", button.transform, text, Style.TextSize, Style.Text, TextAlignmentOptions.Center);
        Kit.Fill(label.rectTransform);
        Kit.Fit(label, Style.TextSize, width - 16f, ButtonHeight - 4f);
        return y + ButtonHeight;
    }
}
