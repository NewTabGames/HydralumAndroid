// The menu's accent colour: green, or the theme that was picked. Solid colours stay still; gradients and rainbow move
// through everything that's drawn in the accent colour, a little later the further down it is.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace HydralumMobile;

internal static class Theme
{
    private static readonly Color Normal = new Color(0x3F / 255f, 0xA7 / 255f, 0x7A / 255f);
    private const float MoveEvery = 0.04f;

    private sealed class Item { internal Graphic On; internal float Down; internal bool Placed; }

    private static readonly List<Item> items = new();
    private static string read;
    private static bool rainbow;
    private static Color[] colors = { Normal };
    private static float nextMove;
    private static bool repaint;

    internal static int Count => items.Count;

    // A white knob can't be seen on a very light theme. Decided once per theme, so it doesn't flicker on one that moves.
    internal static bool DarkKnobs { get; private set; }

    internal static void Add(Graphic graphic)
    {
        items.Add(new Item { On = graphic });
        graphic.color = At(0);
        repaint = true;
    }

    internal static void Drop(Graphic graphic) => items.RemoveAll(i => ReferenceEquals(i.On, graphic));

    // Paints everything that uses the accent colour. Does nothing while a still theme stays the same.
    internal static void Tick(RectTransform root)
    {
        if (Platform.Theme != read || Platform.Rainbow != rainbow) { Read(); repaint = true; }
        bool moves = rainbow || colors.Length > 1;
        if (!repaint && !(moves && Time.unscaledTime >= nextMove)) return;
        repaint = false;
        nextMove = Time.unscaledTime + MoveEvery;

        items.RemoveAll(i => i.On == null);
        foreach (Item item in items)
        {
            if (moves && !item.Placed) { item.Down = -root.InverseTransformPoint(item.On.transform.position).y; item.Placed = true; }
            item.On.color = At(item.Down);
        }
    }

    // `down`: how far down the screen, in dp
    private static Color At(float down)
    {
        if (rainbow) return Lift(Color.HSVToRGB(Mathf.Repeat(Time.unscaledTime * 0.2f + down * 0.0015f, 1f), 0.75f, 1f));
        if (colors.Length == 1) return colors[0];
        float wave = (Mathf.Sin(Time.unscaledTime * 1.5f + down * 0.012f) + 1f) / 2f * (colors.Length - 1);
        int first = Mathf.Min((int)wave, colors.Length - 2);
        return Color.Lerp(colors[first], colors[first + 1], wave - first);
    }

    private static void Read()
    {
        read = Platform.Theme;
        rainbow = Platform.Rainbow;
        Color[] picked = (read ?? "").Replace("grad:", "").Split(',').Select(s => ReadHex(s, out _, out Color c) ? Lift(c) : (Color?)null).Where(c => c.HasValue).Select(c => c.Value).ToArray();
        colors = picked.Length > 0 ? picked : new[] { Normal };
        DarkKnobs = !rainbow && colors.Average(Light) > 0.72f;
    }

    internal static float Light(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

    // Very dark colours can't be read on the dark page, so those get lighter.
    private static Color Lift(Color c)
    {
        const float least = 0.22f;
        float light = Light(c);
        return light >= least ? c : Color.Lerp(c, Color.white, (least - light) / least * 0.45f);
    }

    // Accepts RGB or RRGGBB, with or without the #.
    internal static bool ReadHex(string typed, out string hex, out Color color)
    {
        hex = "";
        color = Color.white;
        string digits = (typed ?? "").Trim().TrimStart('#');
        if (digits.Length == 3) digits = string.Concat(digits.Select(c => $"{c}{c}"));
        if (digits.Length != 6 || !int.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int rgb)) return false;
        hex = "#" + digits.ToUpperInvariant();
        color = new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);
        return true;
    }
}
