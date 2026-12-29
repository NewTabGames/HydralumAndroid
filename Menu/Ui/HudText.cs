// What a HUD button and a layout are, and how they're saved. Nothing in here touches the game.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace HydralumMobile;

internal sealed class HudButton
{
    internal const float Smallest = 0.6f, Biggest = 2f;

    internal string Text = "", Key = "", Value = "";
    internal string Hint = "";                      // what it can be given, like a command's
    internal string Who = HudText.Ask;              // for something that's done to a player
    internal float Size = 1f;
    internal Vector2 Place = HudText.Nowhere;       // 0..1 of the free space, from the bottom left

    internal bool OnPlayer => Key.StartsWith(Commands.Player + Commands.Then, StringComparison.Ordinal);
    internal string Shown => Text.Length > 0 ? Text : HudText.Short(Key.Split(new[] { Commands.Then }, StringSplitOptions.None)[^1]);

    internal HudButton Copy() => (HudButton)MemberwiseClone();
}

internal sealed class HudLayout
{
    internal string Name;
    internal readonly List<HudButton> Buttons = new();
}

internal static class HudText
{
    internal const string Ask = "ask", Near = "near", Everyone = "all", Me = "me", Host = "host";
    internal const int LongestText = 24, LongestName = 24;
    internal static readonly Vector2 Nowhere = new(-1f, -1f);       // the screen finds it a free spot

    internal static readonly (string id, string name)[] Players =
    {
        (Ask, "Ask who"), (Near, "Nearest player"), (Everyone, "Everyone else"), (Host, "The host"), (Me, "Me"),
    };

    // Tabs and line ends are what the saved list is made of.
    internal static string Clean(string text, int longest)
    {
        text = new string((text ?? "").Select(c => char.IsControl(c) ? ' ' : c).ToArray());
        return text.Length > longest ? text.Substring(0, longest) : text;
    }

    // A long name, down to its first words that fit.
    internal static string Short(string label)
    {
        label = Clean((label ?? "").Trim(), 200);
        while (label.Length > LongestText)
        {
            int space = label.LastIndexOf(' ');
            if (space <= 0) return label.Substring(0, LongestText);
            label = label.Substring(0, space).TrimEnd(':', ',', ' ');
        }
        return label;
    }

    internal static string FreeName(string name, IEnumerable<HudLayout> all)
    {
        string free = Clean(name, LongestName - 3);
        for (int i = 2; all.Any(l => string.Equals(l.Name, free, StringComparison.OrdinalIgnoreCase)); i++) free = $"{Clean(name, LongestName - 3)} {i}";
        return free;
    }

    private static string Number(float n) => n.ToString("0.####", CultureInfo.InvariantCulture);
    private static float Number(string text, float otherwise)
        => float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float n) && !float.IsNaN(n) && !float.IsInfinity(n) ? n : otherwise;

    // One line for each layout, with a line for each of its buttons under it. The one in use has a * at its end.
    internal static string Save(IEnumerable<HudLayout> layouts, HudLayout current)
    {
        var lines = new List<string>();
        foreach (HudLayout layout in layouts)
        {
            lines.Add($"layout\t{layout.Name}\t{(layout == current ? "*" : "")}");
            foreach (HudButton b in layout.Buttons)
                lines.Add(string.Join("\t", "button", b.Text, b.Key, b.Who, b.Value, b.Hint, Number(b.Size), Number(b.Place.x), Number(b.Place.y)));
        }
        return string.Join("\n", lines);
    }

    // There's always at least one layout.
    internal static List<HudLayout> Load(string saved, out HudLayout current)
    {
        var layouts = new List<HudLayout>();
        current = null;
        foreach (string line in (saved ?? "").Split('\n'))
        {
            string[] parts = line.Trim('\r').Split('\t');
            if (parts[0] == "layout" && parts.Length >= 2 && parts[1].Trim().Length > 0)
            {
                var layout = new HudLayout { Name = FreeName(parts[1].Trim(), layouts) };
                layouts.Add(layout);
                if (parts.Length > 2 && parts[2] == "*") current = layout;
            }
            else if (parts[0] == "button" && parts.Length >= 9 && parts[2].Length > 0 && layouts.Count > 0)
            {
                float x = Number(parts[7], -1f), y = Number(parts[8], -1f);
                layouts[^1].Buttons.Add(new HudButton
                {
                    Text = Clean(parts[1], LongestText), Key = parts[2], Value = parts[4], Hint = parts[5],
                    Who = Players.Any(p => p.id == parts[3]) ? parts[3] : Ask,
                    Size = Mathf.Clamp(Number(parts[6], 1f), HudButton.Smallest, HudButton.Biggest),
                    Place = x < 0f || y < 0f ? Nowhere : new Vector2(Mathf.Clamp01(x), Mathf.Clamp01(y)),
                });
            }
        }
        if (layouts.Count == 0) layouts.Add(new HudLayout { Name = "Layout 1" });
        current ??= layouts[0];
        return layouts;
    }
}
