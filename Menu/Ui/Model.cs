// What the menu shows, without any drawing: categories hold tabs (pages), a page lists its rows. Rows only point at
// settings that Hydra and Malum already have; nothing is stored here.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace HydralumMobile;

internal enum RowKind { Heading, Info, Switch, Slider, Number, Action, Link, Option, Check, Text }

internal sealed class Row
{
    internal RowKind Kind;
    internal string Label = "";
    internal Func<string> LiveLabel;    // a name that changes while the page is open
    internal string Note;
    internal string Section = "";
    internal Color? Mark;               // small colour square before the name (a player's colour)
    internal bool NeedsHost;            // shows HOST after the name
    internal bool Rich;                 // label/value may contain text tags (never set for text other players control)

    internal Func<bool> GetBool;        // Switch, Option, Check
    internal Action<bool> SetBool;
    internal bool CloseAfter;           // closes the menu once switched on / run (the game shows its own picker)

    internal Func<float> GetNumber;     // Slider, Number
    internal Action<float> SetNumber;
    internal float Min, Max, Step;
    internal Func<float, string> Format;

    internal Func<string> GetText;      // Text, Link (current value), Info (changing text)
    internal Action<string> SetText;
    internal int MaxLength;
    internal Typing Typing;             // Text: which characters, and which keyboard
    internal string Placeholder;        // Text: shown (greyed) while nothing is typed

    internal string Verb;               // Action: what the button says
    internal Action Run;                // Action, Option
    internal string OtherVerb;          // Action: a second button, left of the first
    internal Action OtherRun;
    internal bool InSearch;             // Info: search finds it too (it skips the other text lines)
    internal bool Confirm;              // Action: asks for a second tap first (the last button)
    internal Page Target;               // Link

    // For chat commands (Commands.cs)
    internal string Id;                 // what a command knows this row by, when its label changes
    internal bool Passing;              // an entry of a list that changes by itself, so no command is made for it
    internal string Takes;              // what can be typed after the command, e.g. "color"
    internal Action<string> Take;       // uses that before the action runs (or sets a slider with it)
    internal Page TakesFrom;            // or it's one of this page's options
    internal Action After;              // runs once a command has changed the row

    internal Row Also(string verb, Action run) { OtherVerb = verb; OtherRun = run; return this; }
    internal Row Sure() { Confirm = true; return this; }
    internal Row Host() { NeedsHost = true; return this; }
    internal Row From(string what, Action<string> take) { Takes = what; Take = take; return this; }
    internal Row From(string what, Page options) { Takes = what; TakesFrom = options; return this; }
    internal Row Passes() { Passing = true; return this; }
}

internal enum Typing { Anything, Digits, Decimals }

// A page is rebuilt from scratch every time it opens, and whenever Changes() returns something new (the player
// list, the map, being in a game or not).
internal sealed class Page
{
    internal readonly string Title;
    internal readonly Action<PageBuilder> Build;
    internal Func<string> Changes;
    internal Func<bool> Visible;
    internal Action Tick;               // runs a few times a second while the page is open
    internal bool Searchable;           // a page behind a row whose own rows should be found by search too
    internal bool Passing;              // a list that changes by itself, so no commands are made for what's on it

    internal Page(string title, Action<PageBuilder> build, Func<string> changes = null, Func<bool> visible = null)
    {
        Title = title;
        Build = build;
        Changes = changes;
        Visible = visible;
    }

    internal bool Shown
    {
        get { try { return Visible == null || Visible(); } catch { return false; } }
    }
}

internal sealed class Category
{
    internal readonly string Name;
    internal readonly List<Page> Tabs = new();

    internal Category(string name, params Page[] tabs)
    {
        Name = name;
        Tabs.AddRange(tabs);
    }
}

internal sealed class PageBuilder
{
    internal readonly List<Row> Rows = new();
    private string section = "";

    // While this is on, every option added is marked as needing host (sliders and typed values belong to one that is).
    internal bool HostOnly;

    // For a page where nothing works without host.
    internal void HostPage()
    {
        HostOnly = true;
        Info("You need to be the host for everything here. If you're not, these do nothing or get you kicked.");
    }

    private Row Add(Row row)
    {
        row.Section = section;
        if (HostOnly && row.Kind is (RowKind.Switch or RowKind.Action or RowKind.Link or RowKind.Number)) row.NeedsHost = true;
        Rows.Add(row);
        return row;
    }

    internal void Heading(string title)
    {
        section = title;
        Add(new Row { Kind = RowKind.Heading, Label = title });
    }

    internal Row Info(string text) => Add(new Row { Kind = RowKind.Info, Label = text });

    internal Row Switch(string label, Func<bool> get, Action<bool> set, string note = null, bool closeAfter = false)
        => Add(new Row { Kind = RowKind.Switch, Label = label, GetBool = get, SetBool = set, Note = note, CloseAfter = closeAfter });

    internal Row Slider(string label, Func<float> get, Action<float> set, float min, float max, float step, Func<float, string> format, string note = null)
        => Add(new Row { Kind = RowKind.Slider, Label = label, GetNumber = get, SetNumber = set, Min = min, Max = max, Step = step, Format = format, Note = note });

    // -  value  +  for numbers without a useful range: the buttons step it, tapping the value types it.
    internal Row Number(string label, Func<float> get, Action<float> set, float step, Func<float, string> format, float min = float.MinValue, float max = float.MaxValue, string note = null)
        => Add(new Row { Kind = RowKind.Number, Label = label, GetNumber = get, SetNumber = set, Min = min, Max = max, Step = step, Format = format, Note = note });

    internal Row Action(string label, string verb, Action run, string note = null, bool closeAfter = false)
        => Add(new Row { Kind = RowKind.Action, Label = label, Verb = verb, Run = run, Note = note, CloseAfter = closeAfter });

    internal Row Link(string label, Page target, Func<string> value = null, string note = null)
        => Add(new Row { Kind = RowKind.Link, Label = label, Target = target, GetText = value, Note = note });

    internal Row Option(string label, Func<bool> chosen, Action choose, string note = null)
        => Add(new Row { Kind = RowKind.Option, Label = label, GetBool = chosen, Run = choose, Note = note });

    // One of several that can be ticked together (Option picks exactly one and goes back).
    internal Row Check(string label, Func<bool> get, Action<bool> set, string note = null)
        => Add(new Row { Kind = RowKind.Check, Label = label, GetBool = get, SetBool = set, Note = note });

    internal Row Text(string label, Func<string> get, Action<string> set, int maxLength, string note = null, string placeholder = "Tap to type", Typing typing = Typing.Anything)
        => Add(new Row { Kind = RowKind.Text, Label = label, GetText = get, SetText = set, MaxLength = maxLength, Note = note, Placeholder = placeholder, Typing = typing });
}
