// HUD buttons: options of the menu as buttons on the game's own screen, in layouts that can be switched. A button finds
// its option by where it is in the menu, the way a chat command does. HudView draws them.

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HydralumMobile;

internal static class Hud
{
    internal const string LayoutKey = "Visuals > HUD > Layout";

    private const string Starter =
        "layout\tStarter\nbutton\tNoClip\tSelf > Movement > Moving > NoClip\task\t\ton/off\t1\t-1\t-1\n" +
        "button\tTasks\tSelf > Tasks > Complete All Tasks\task\t\t\t1\t-1\t-1\n" +
        "button\tTeleport\tPlayer > Actions > Teleport to Them\task\t\t\t1\t-1\t-1\n" +
        "button\tKill Nearest\tPlayer > Actions > Murder\tnear\t\t\t1\t-1\t-1";

    private static List<HudLayout> layouts;
    private static HudLayout current;

    internal static List<HudLayout> Layouts { get { Load(); return layouts; } }
    internal static HudLayout Current { get { Load(); return current; } }

    // Goes up when what's on the screen has to be made again.
    internal static int Version { get; private set; }

    internal static bool Arranging { get; private set; }
    internal static HudButton Asking { get; private set; }      // it was tapped, and waits for a player to be picked

    private static void Load()
    {
        if (layouts == null) layouts = HudText.Load(Platform.HudLayouts, out current);
    }

    // ---- changing them ---------------------------------------------------------------------------------------

    private static float saveAt;

    // Saved a moment later, so dragging or typing doesn't write the file over and over.
    internal static void Changed(bool drawAgain = true)
    {
        saveAt = Time.unscaledTime + 0.5f;
        if (drawAgain) Version++;
    }

    internal static void SaveNow()
    {
        if (saveAt == 0f || layouts == null) return;
        saveAt = 0f;
        Platform.HudLayouts = HudText.Save(layouts, current);
    }

    internal static void Tick()
    {
        if (saveAt > 0f && Time.unscaledTime >= saveAt) SaveNow();
    }

    // The settings file was changed by hand.
    internal static void ReadAgain()
    {
        layouts = null;
        saveAt = 0f;
        Asking = null;
        Version++;
    }

    internal static void Use(HudLayout layout)
    {
        if (!Layouts.Contains(layout) || layout == current) return;
        current = layout;
        Asking = null;
        Changed();
    }

    internal static void Next()
    {
        Use(Layouts[(Layouts.IndexOf(Current) + 1) % Layouts.Count]);
        MenuPlugin.Window.Say($"Layout: {current.Name}");
    }

    internal static void NewLayout(bool copy)
    {
        HudLayout from = Current;
        var made = new HudLayout { Name = HudText.FreeName(copy ? from.Name : "Layout 1", Layouts) };
        if (copy) made.Buttons.AddRange(from.Buttons.Select(b => b.Copy()));
        layouts.Add(made);
        Use(made);
    }

    internal static void RemoveLayout()
    {
        int at = Layouts.IndexOf(Current);
        layouts.RemoveAt(at);
        if (layouts.Count == 0) layouts.Add(new HudLayout { Name = "Layout 1" });
        current = layouts[Math.Min(at, layouts.Count - 1)];
        Asking = null;
        Changed();
    }

    // Buttons that switch to it follow its new name.
    internal static void Rename(HudLayout layout, string to)
    {
        foreach (HudButton b in Layouts.SelectMany(l => l.Buttons))
            if (b.Key == LayoutKey && b.Value == layout.Name) b.Value = to;
        layout.Name = to;
        Changed();
    }

    internal static HudButton Add(Feature f)
    {
        var made = new HudButton { Text = HudText.Short(f.Label) };
        Point(made, f);
        Current.Buttons.Add(made);
        Changed();
        return made;
    }

    // Gives a button another option.
    internal static void Point(HudButton b, Feature f)
    {
        b.Key = f.Key;
        b.Value = "";
        string hint = Commands.HintOf(f);
        b.Hint = f.OnPlayer ? hint.Substring("player".Length).Trim() : hint;     // who it's for is picked by itself
        before.Remove(b);
        chosen.Remove(b);
        Changed();
    }

    internal static void Remove(HudButton b)
    {
        Current.Buttons.Remove(b);
        before.Remove(b);
        chosen.Remove(b);
        if (Asking == b) Asking = null;
        Changed();
    }

    internal static void AddStarter()
    {
        Current.Buttons.AddRange(HudText.Load(Starter, out _)[0].Buttons);
        Changed();
    }

    internal static void Arrange(bool on)
    {
        if (Arranging == on) return;
        Arranging = on;
        Asking = null;
        sure = null;
        Version++;
    }

    // ---- tapping one -----------------------------------------------------------------------------------------

    private static HudButton sure;
    private static float sureUntil;

    // For numbers: what it was before the button changed it, and what the button made it.
    private static readonly Dictionary<HudButton, (float was, float made)> before = new();

    private static readonly Dictionary<HudButton, string> chosen = new();      // the same for choices: what was picked before

    internal static bool AsksSure(HudButton b) => sure == b && Time.unscaledTime < sureUntil;

    internal static void Press(HudButton b)
    {
        if (b.OnPlayer && b.Who == HudText.Ask)
        {
            Asking = Asking == b ? null : b;
            if (Asking != null && Others().Count == 0) { Asking = null; Tell("No one else is here."); }
            return;
        }
        Asking = null;
        Run(b, () => b.OnPlayer ? OnPlayers(b, Who(b), false) : Do(b));
    }

    internal static void StopAsking() => Asking = null;

    // From the list of players.
    internal static void Picked(List<PlayerControl> who)
    {
        HudButton b = Asking;
        Asking = null;
        if (b != null) Run(b, () => OnPlayers(b, who.Where(PlayerTools.Here).ToList(), true));
    }

    // You come last: hardly anything is for yourself.
    internal static List<PlayerControl> Others() => PlayerTools.All().Where(p => !p.AmOwner).ToList();

    private static void Tell(string message) => Commands.Guarded("HUD", () => message);

    private static void Run(HudButton b, Func<string> what) => Commands.Guarded($"HUD button {b.Shown}", what);

    private static string Gone(HudButton b) => $"{b.Shown} isn't available right now. Some options need a lobby, a game or a certain map.";
    private static string Usage(HudButton b) => $"Pick what it's set to in Visuals > HUD > {b.Shown}.";

    private static bool Again(HudButton b, Feature f)
    {
        if (!f.Row.Confirm || f.Other || AsksSure(b)) { sure = null; return false; }
        sure = b;
        sureUntil = Time.unscaledTime + 3f;
        return true;
    }

    private static List<PlayerControl> Who(HudButton b)
    {
        switch (b.Who)
        {
            case HudText.Near:
                PlayerControl near = PlayerTools.Nearest();
                return near == null ? new List<PlayerControl>() : new List<PlayerControl> { near };
            case HudText.Everyone: return Others();
            case HudText.Host: return PlayerTools.All().Where(PlayerTools.IsHost).ToList();
            default: return PlayerTools.All().Where(p => p.AmOwner).ToList();
        }
    }

    private static string OnPlayers(HudButton b, List<PlayerControl> who, bool wasPicked)
    {
        if (who.Count == 0) return wasPicked ? "They left." : b.Who == HudText.Me || !Platform.InLobbyOrGame ? "Join a lobby first." : b.Who == HudText.Host ? "The host isn't here." : "No one else is here.";
        Feature f = Commands.Find(b.Key, who[0]);
        if (f == null) return Gone(b);
        if (!wasPicked && Again(b, f)) return null;
        return Commands.OnThese(b.Key, Usage(b), who, b.Value, Gone(b));
    }

    private static string Do(HudButton b)
    {
        Feature f = Commands.Find(b.Key, null);
        if (f == null) return Gone(b);
        if (Again(b, f)) return null;
        Row row = f.Row;

        // A second tap puts a number back to what it was.
        if (row.Kind is RowKind.Slider or RowKind.Number)
        {
            if (b.Value.Length == 0) return Usage(b);
            float now = row.GetNumber();
            if (before.TryGetValue(b, out var old) && Same(now, old.made))
            {
                before.Remove(b);
                row.SetNumber(old.was);
                row.After?.Invoke();
                return null;
            }
            string said = Commands.Use(f, Usage(b), b.Value, null, "");
            if (!Commands.Worked) return said;
            if (!Same(now, row.GetNumber())) before[b] = (now, row.GetNumber());
            return NeedsHost(row) ? said : null;
        }

        // And a choice to the one before it. A layout has its own buttons, so that one has nothing to go back to.
        bool choice = row.Kind == RowKind.Link && b.Key != LayoutKey && b.Value.Length > 0 && row.GetText != null;
        string isNow = choice ? row.GetText() : null, pick = b.Value;
        bool back = choice && Lit(b, f);
        if (back)
        {
            if (!chosen.Remove(b, out string was) && Commands.Choices(row.Target).FirstOrDefault()?.Label == "Normal") was = "Normal";
            if (was != null) pick = was;
        }

        string answer = Commands.Use(f, Usage(b), pick, null, "");
        if (choice && !back && Commands.Worked) chosen[b] = isNow;
        // What it did shows: the button lights up, or something happens in the game.
        return Commands.Worked && !NeedsHost(row) && row.Kind != RowKind.Text ? null : answer;
    }

    private static bool NeedsHost(Row row) => row.NeedsHost && !PlayerTools.AmHost;
    private static bool Same(float a, float b) => Mathf.Abs(a - b) < 0.001f;

    // Whether what it does is on right now.
    internal static bool Lit(HudButton b, Feature f)
    {
        if (f == null || f.Other) return false;
        try
        {
            return f.Row.Kind switch
            {
                RowKind.Switch => f.Row.GetBool(),
                RowKind.Slider or RowKind.Number => before.TryGetValue(b, out var old) && Same(f.Row.GetNumber(), old.made),
                RowKind.Link => b.Value.Length > 0 && f.Row.GetText != null && string.Equals(f.Row.GetText(), b.Value, StringComparison.OrdinalIgnoreCase),
                _ => false,
            };
        }
        catch { return false; }
    }
}
