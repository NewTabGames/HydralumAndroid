// The menu's accent colour: green (purple in Neon Menu, pink in the compact one), or the theme that was picked. Solid colours stay still;
// gradients and rainbow move through everything that's drawn in the accent colour, a little later the further down it is.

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
    private static readonly Color Purple = new Color(0xA5 / 255f, 0x4B / 255f, 1f);
    private static readonly Color Pink = new Color(1f, 0f, 0.424f);
    private const float MoveEvery = 0.04f;

    private sealed class Item { internal Graphic On; internal float Down, Alpha; internal bool Placed, Hidden, Dark; }

    private static readonly List<Item> items = new();
    private static string read;
    private static bool rainbow, neon, compact, onColor;
    private static Color[] colors = { Normal };
    private static float nextMove;
    private static bool repaint, look;
    private static int cleanAt = 500;       // painting removes what's gone, but a still theme hardly ever paints

    internal static int Count => items.Count;

    // A white knob can't be seen on a very light theme. Decided once per theme, so it doesn't flicker on one that moves.
    internal static bool DarkKnobs { get; private set; }

    // White text can't be read on a light one either (Neon Menu and the compact one write on the accent colour).
    internal static bool DarkText { get; private set; }

    internal static void Add(Graphic graphic, float alpha = 1f, bool dark = false)
    {
        items.Add(new Item { On = graphic, Hidden = Unseen, Alpha = alpha, Dark = dark });
        graphic.color = Seen(At(0), alpha, dark);
        if (!Unseen) nextMove = 0;
    }

    // What's added while this is on isn't on the screen yet.
    internal static bool Unseen;

    // Reads the theme before anything is made with it, so not everything has to be painted again when the menu opens.
    internal static void Prepare()
    {
        if (Platform.Theme == read && Platform.Rainbow == rainbow && Platform.Neon == neon && Platform.Compact == compact && Platform.BackColor != "" == onColor) return;
        Read();
        repaint = true;
    }

    // Things were shown, hidden or removed: a moving theme only paints what's showing.
    internal static void Changed() => look = true;

    internal static void Drop(Graphic graphic) => items.RemoveAll(i => ReferenceEquals(i.On, graphic));

    // Paints everything that uses the accent colour. Does nothing while a still theme stays the same.
    internal static void Tick(RectTransform root)
    {
        Prepare();
        bool moves = rainbow || colors.Length > 1;
        if (look && items.Count > cleanAt)
        {
            items.RemoveAll(i => i.On == null);
            cleanAt = items.Count + 500;
        }
        if (!repaint && !(moves && Time.unscaledTime >= nextMove)) return;
        nextMove = Time.unscaledTime + MoveEvery;

        if (repaint || look)
        {
            items.RemoveAll(i => i.On == null);
            foreach (Item item in items) item.Hidden = moves && !item.On.gameObject.activeInHierarchy;
        }
        repaint = look = false;
        foreach (Item item in items)
        {
            if (item.Hidden) continue;
            if (moves && !item.Placed) { item.Down = -root.InverseTransformPoint(item.On.transform.position).y; item.Placed = true; }
            item.On.color = Seen(At(item.Down), item.Alpha, item.Dark);
        }
    }

    private static Color Seen(Color c, float alpha, bool dark) => dark ? new(c.r * 0.72f, c.g * 0.72f, c.b * 0.72f, alpha) : new(c.r, c.g, c.b, alpha);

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
        neon = Platform.Neon;
        compact = Platform.Compact;
        Color usual = neon ? Purple : compact ? Pink : Normal;
        onColor = Platform.BackColor != "";
        First = (read ?? "").Replace("grad:", "").Split(',').Select(s => ReadHex(s, out _, out Color c) ? c : (Color?)null).FirstOrDefault(c => c.HasValue) ?? usual;
        Color[] picked = (read ?? "").Replace("grad:", "").Split(',').Select(s => ReadHex(s, out _, out Color c) ? Lift(c) : (Color?)null).Where(c => c.HasValue).Select(c => c.Value).ToArray();
        colors = picked.Length > 0 ? picked : new[] { usual };
        DarkKnobs = !rainbow && colors.Average(Light) > 0.72f;
        DarkText = rainbow || colors.Average(Light) > 0.45f;
    }

    // The colour as it was picked, for a background like the theme.
    internal static Color First { get; private set; } = Normal;

    internal static float Light(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

    // Very dark colours can't be read on the dark page, so those get lighter. More on a page with a colour of its own.
    private static Color Lift(Color c)
    {
        float least = onColor ? 0.42f : 0.22f, light = Light(c);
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
