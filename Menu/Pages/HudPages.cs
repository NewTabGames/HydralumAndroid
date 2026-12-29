// Visuals > HUD: put options on the game's screen as buttons, and keep different sets of them as layouts.

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HydralumMobile;

internal static class HudPages
{
    internal static Page Tab() => new("HUD", List, () => $"{HudText.Save(Hud.Layouts, Hud.Current).GetHashCode()} {Platform.HudOn}");

    private static void List(PageBuilder p)
    {
        p.Switch("HUD Buttons", () => Platform.HudOn, v => Platform.HudOn = v);
        p.Link("Layout", LayoutsPage, () => Hud.Current.Name);
        p.Action("Next Layout", "Next", Hud.Next);

        p.Heading("Buttons");
        foreach (HudButton b in Hud.Current.Buttons.ToList()) p.Link(b.Shown, ButtonPage(b), null, About(b)).Passes();
        if (Hud.Current.Buttons.Count == 0) p.Action("Starter Buttons", "Add", Hud.AddStarter, "NoClip, Tasks, Teleport and Kill Nearest.").Passes();
        p.Action("New Button", "Add", New);
        p.Action("Move Buttons", "Move", Arrange);

        p.Heading("Look");
        p.Slider("Button Size", () => Platform.HudSize * 100f, v => { Platform.HudSize = v / 100f; Hud.Changed(); }, 60f, 200f, 5f, Percent);
        p.Slider("Button Opacity", () => Platform.HudOpacity * 100f, v => { Platform.HudOpacity = v / 100f; Hud.Changed(); }, 20f, 100f, 5f, Percent);

        p.Heading("When they show");
        p.Switch("Only in Lobbies and Games", () => Platform.HudOnlyPlaying, v => Platform.HudOnlyPlaying = v);
        p.Switch("Hide in Meetings and Chat", () => Platform.HudHideText, v => Platform.HudHideText = v);
    }

    private static string Percent(float v) => $"{v:F0}%";

    private static string PlayerName(HudButton b) => HudText.Players.First(p => p.id == b.Who).name;

    private static string About(HudButton b)
        => b.Key + (b.OnPlayer ? $"\n{PlayerName(b)}" : "") + (b.Value.Length > 0 ? $"\nSet to: {b.Value}" : "");

    // ---- layouts ---------------------------------------------------------------------------------------------

    private static readonly Page LayoutsPage = new("Layouts", p =>
    {
        foreach (HudLayout layout in Hud.Layouts.ToList())
        {
            HudLayout it = layout;
            p.Option(it.Name, () => Hud.Current == it, () => Hud.Use(it));
        }
        HudLayout now = Hud.Current;
        string before = now.Name;
        p.Heading("This layout");
        p.Text("Name", () => now.Name, v => Rename(now, v, before), HudText.LongestName).Passes();
        p.Action("Copy This Layout", "Copy", () => Hud.NewLayout(copy: true)).Passes();
        p.Action("Remove This Layout", "Remove", Hud.RemoveLayout).Sure().Passes();
        p.Heading("More");
        p.Action("New Layout", "Add", () => Hud.NewLayout(copy: false)).Passes();
    }, () => $"{Hud.Layouts.Count} {Hud.Layouts.IndexOf(Hud.Current)}");

    // Comes with every letter that is typed.
    private static void Rename(HudLayout layout, string to, string before)
    {
        to = HudText.Clean(to, HudText.LongestName).Trim();
        if (to == layout.Name) return;
        bool taken = Hud.Layouts.Any(l => l != layout && string.Equals(l.Name, to, StringComparison.OrdinalIgnoreCase));
        if (taken) MenuPlugin.Window.Say($"There's already a layout called {to}.");
        Hud.Rename(layout, taken || to.Length == 0 ? before : to);
    }

    // ---- one button ------------------------------------------------------------------------------------------

    private static Page ButtonPage(HudButton it) => new("HUD Button", p => One(p, it), () => $"{it.Key} {it.Who} {it.Value}");

    private static void One(PageBuilder p, HudButton it)
    {
        if (!Hud.Current.Buttons.Contains(it)) return;
        p.Text("Text", () => it.Text, v => { it.Text = HudText.Clean(v, HudText.LongestText); Hud.Changed(); }, HudText.LongestText, null, it.Copy().Shown);
        p.Info(it.Key);
        p.Action("Feature", "Change", () => CommandPages.Pick(f => Hud.Point(it, f)));
        if (it.OnPlayer) p.Link("Player", WhoPage(it), () => PlayerName(it));
        Value(p, it);
        p.Slider("Size", () => it.Size * 100f, v => { it.Size = v / 100f; Hud.Changed(); }, HudButton.Smallest * 100f, HudButton.Biggest * 100f, 5f, Percent);
        p.Action("Move Buttons", "Move", Arrange);
        p.Action("Remove This Button", "Remove", () => { Hud.Remove(it); MenuPlugin.Window.Back(); }).Sure();
    }

    private static Page WhoPage(HudButton it) => new("Player", p =>
    {
        foreach (var (id, name) in HudText.Players)
        {
            string who = id;
            p.Option(name, () => it.Who == who, () => { it.Who = who; Hud.Changed(); });
        }
    });

    // What a tap sets the option to, when it can be set to more than one thing.
    private static void Value(PageBuilder p, HudButton it)
    {
        switch (it.Hint)
        {
            case "": return;
            case "on/off":
                p.Link("A Tap", new Page("A Tap", q =>
                {
                    foreach (var (value, name) in Taps) q.Option(name, () => it.Value == value, () => { it.Value = value; Hud.Changed(); });
                }), () => Taps.FirstOrDefault(t => t.value == it.Value).name ?? it.Value);
                return;
        }

        Feature f = Commands.Sample(it.Key);
        Page choices = f == null || f.Other ? null : f.Row.TakesFrom ?? (f.Row.Kind == RowKind.Link ? f.Row.Target : null);
        if (choices != null)
        {
            p.Link("Set To", new Page("Set To", q =>
            {
                q.Option(f.Row.Kind == RowKind.Link ? "Nothing, open its page" : "What the menu has picked", () => it.Value == "", () => Set(it, ""));
                List<Row> all = Commands.Choices(choices);
                foreach (Row row in all)
                {
                    string value = row.Label;
                    q.Option(value, () => it.Value == value, () => Set(it, value));
                }
                if (all.Count == 0) q.Info("Nothing to choose right now. Some options need a lobby or a game.");
            }), () => it.Value.Length > 0 ? it.Value : "Not picked");
            return;
        }
        bool number = f != null && (f.Row.Kind is RowKind.Slider or RowKind.Number || (f.Row.Kind == RowKind.Text && f.Row.Typing != Typing.Anything)) || it.Hint is "number" or "level" or "seconds" or "amount";
        p.Text("Set To", () => it.Value, v => { it.Value = HudText.Clean(v, 100); Hud.Changed(); }, number ? 12 : 100,
            f != null && f.Row.Kind is RowKind.Slider or RowKind.Number ? "Tap the button again to go back." : null, "Tap to type", number ? Typing.Decimals : Typing.Anything);
    }

    private static readonly (string value, string name)[] Taps = { ("", "Turns it on or off"), ("on", "Only turns it on"), ("off", "Only turns it off") };

    private static void Set(HudButton it, string value)
    {
        it.Value = value;
        Hud.Changed();
    }

    // ---- also used by the bar while moving -------------------------------------------------------------------

    internal static void New() => OnTab(() => CommandPages.Pick(f => MenuPlugin.Window.Push(ButtonPage(Hud.Add(f)))));

    internal static void Edit(HudButton b) => OnTab(() => MenuPlugin.Window.Push(ButtonPage(b)));

    private static void OnTab(Action then)
    {
        MenuWindow window = MenuPlugin.Window;
        if (Platform.Pc) { Commands.Guarded("HUD", () => "Pick another Menu Type to change the buttons."); return; }
        Hud.Arrange(false);
        if (!window.IsOpen) window.OpenAt(null, "Visuals", "HUD");
        then();
    }

    private static void Arrange()
    {
        Platform.HudOn = true;
        MenuPlugin.Window.Close();
        Hud.Arrange(true);
    }
}
