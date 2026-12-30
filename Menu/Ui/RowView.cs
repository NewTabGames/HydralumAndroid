// Draws one row and keeps it in step with the setting behind it. The settings can change from anywhere (the old
// menus, a profile being loaded, a cheat switching itself off), so the open page is re-read a few times a second.

using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HydralumMobile;

internal sealed class RowView
{
    internal Row Row { get; private set; }
    internal float Top { get; private set; }
    internal readonly float Height;
    internal bool IsSlider => slider != null;

    private readonly MenuWindow window;
    private TextMeshProUGUI value, name, verb;
    private float sureUntil;
    private Image track, fill;
    private RectTransform knob;
    private Slider slider;
    private float sliderShown;
    private bool failed, dropped, darkKnob;
    private bool? shownOn, shownEmpty;       // what the switch and the typed value are painted for
    private Image knobFace;
    private bool? shownTick;
    private string shownValue, shownName;
    private RectTransform whole;             // everything this row drew
    private float inset;                     // from the row's top to `whole`
    private bool on = true, outgrown;        // outgrown: its text needs another layout, so it's made again

    internal RowView(MenuWindow window, Row row, RectTransform parent, float y, float width)
    {
        this.window = window;
        Row = row;
        Top = y;
        Height = row.Kind switch
        {
            RowKind.Heading => BuildHeading(parent, y, width),
            RowKind.Info => BuildInfo(parent, y, width),
            RowKind.Slider => BuildSlider(parent, y, width),
            _ => BuildLine(parent, y, width),
        };
        Refresh();
    }

    // Whether this row can show that one as well: the same look, only what's behind it may differ.
    internal bool Fits(Row other)
        => !outgrown && Row.Kind == other.Kind && Row.Label == other.Label && Row.Note == other.Note && Row.Mark == other.Mark && Row.NeedsHost == other.NeedsHost && Row.Rich == other.Rich
        && Row.Verb == other.Verb && Row.OtherVerb == other.OtherVerb && Row.Min == other.Min && Row.Max == other.Max
        && Row.GetText == null == (other.GetText == null) && Row.LiveLabel == null == (other.LiveLabel == null);

    internal bool IsOn => on;

    // Puts it to use for a row it fits, at this height. False when the text turns out to need another layout.
    internal bool Use(Row row, float y, bool refresh)
    {
        Row = row;
        dropped = failed = false;
        if (sureUntil > 0) { sureUntil = 0; Kit.SetText(verb, Row.Verb); }
        if (Top != y)
        {
            Top = y;
            whole.anchoredPosition = new Vector2(0, -y - inset);
        }
        else if (Short) whole.anchoredPosition = new Vector2(0, -y - inset);
        Show(true);
        if (refresh) Refresh();
        return !outgrown;
    }

    // Only as wide as its text, so others can go beside it (compact window).
    internal bool Short { get; private set; }
    internal float Width { get; private set; }

    internal void MoveTo(float x, float y)
    {
        Top = y;
        whole.anchoredPosition = new Vector2(x, -y - inset);
    }

    internal void Show(bool show)
    {
        if (on == show) return;
        on = show;
        whole.gameObject.SetActive(show);
    }

    internal void Destroy()
    {
        Drop();
        Show(false);
        UnityEngine.Object.Destroy(whole.gameObject);
    }

    private void Outgrown()
    {
        outgrown = true;
        window.LayOutAgain();
    }

    private float BuildHeading(RectTransform parent, float y, float width)
    {
        var label = Kit.Label("Heading", parent, Row.Label, Style.SmallSize, Style.Accent, TextAlignmentOptions.BottomLeft, wrap: true);
        float text = Mathf.Max(20f, Kit.TextHeight(label, width - Style.Pad * 2));
        whole = label.rectTransform;
        inset = 12f;
        Kit.Across(whole, y + inset, text, Style.Pad, Style.Pad);
        return text + 18f;
    }

    private float BuildInfo(RectTransform parent, float y, float width)
    {
        string text = Row.Label;
        if (Row.GetText != null) Guard(() => text = Row.GetText());   // measure the real text
        shownValue = text;
        value = Kit.Label("Info", parent, text, Style.SmallSize, Style.Muted, TextAlignmentOptions.TopLeft, wrap: true, rich: Row.Rich);
        valueWidth = width - Style.Pad * 2;
        valueHeight = Kit.TextHeight(value, valueWidth);
        whole = value.rectTransform;
        inset = 10f;
        Kit.Across(whole, y + inset, valueHeight, Style.Pad, Style.Pad);
        return valueHeight + 20f;
    }

    // Name (and note) on the left, the control on the right. When there isn't room for both side by side, the
    // buttons or the value go on their own line underneath.
    private float BuildLine(RectTransform parent, float y, float width)
    {
        // Rows that go somewhere or flip something can be tapped anywhere; Action rows only on their button, so a
        // stray tap while scrolling doesn't run anything.
        bool wholeRow = Row.Kind is not (RowKind.Action or RowKind.Number);
        Image back = wholeRow ? Kit.Button("Row", parent, Style.Over(Style.Page), Tap) : Kit.Box("Row", parent, Style.Over(Style.Page));
        RectTransform root = whole = back.rectTransform;

        float controls = 0, lead = 0;             // how much the controls take on the right, and on the left
        var buttons = new List<RectTransform>();  // the ones that can move underneath
        switch (Row.Kind)
        {
            case RowKind.Switch:
                track = Kit.Box("Track", root, Style.Control);
                if (Style.Compact)
                {
                    Kit.MiddleLeft(track.rectTransform, Style.Pad, 34f, 20f);
                    knobFace = Kit.Box("Knob", track.transform, Style.Accent);
                    knob = knobFace.rectTransform;
                    Kit.Round(track, 10f);
                    Kit.Round(knobFace, 8f);
                    Kit.TopLeft(knob, 2f, 2f, 16f, 16f);
                    lead = 34f + 7f;
                    break;
                }
                Kit.MiddleRight(track.rectTransform, Style.Pad, 46f, 24f);
                knobFace = Kit.Box("Knob", track.transform, Style.Knob);
                knob = knobFace.rectTransform;
                Kit.Round(track, 12f);
                Kit.Round(knobFace, 9f);
                Kit.TopLeft(knob, 3f, 3f, 18f, 18f);
                controls = 46f + 14f;
                break;

            case RowKind.Option:
            case RowKind.Check:
                track = Kit.Box("Tick", root, Style.Control);
                if (Style.Compact) Kit.MiddleLeft(track.rectTransform, Style.Pad, 20f, 20f);
                else Kit.MiddleRight(track.rectTransform, Style.Pad, 20f, 20f);
                var hole = Kit.Box("Hole", track.transform, Style.SolidPage);
                Kit.Fill(hole.rectTransform, 2f, 2f, 2f, 2f);
                fill = Kit.Box("Chosen", track.transform, Style.Accent);
                Kit.Fill(fill.rectTransform, 5f, 5f, 5f, 5f);
                bool one = Row.Kind == RowKind.Option;        // a circle where you pick one, a rounded square where you tick several
                Kit.Round(track, one ? 10f : 6f);
                Kit.Round(hole, one ? 8f : 4.5f);
                Kit.Round(fill, one ? 5f : 2.5f);
                if (Style.Compact) lead = 20f + 8f; else controls = 20f + 14f;
                break;

            case RowKind.Link when Style.Compact:
                Image stripe = Kit.Box("Fill", root, Style.DarkAccent);
                Kit.Round(stripe, 5f);
                Kit.Fill(stripe.rectTransform, 6f, 2f, 12f, 2f);        // clear of the scroll bar
                var point = Kit.Label("Arrow", root, ">", Style.TextSize, Style.OnAccent);
                Kit.MiddleLeft(point.rectTransform, Style.Pad + 4f, 12f, Style.OneLine + 4f);
                lead = 20f;
                controls = 16f;
                break;

            case RowKind.Link:
                var arrow = Kit.Label("Arrow", root, ">", Style.TextSize, Style.Muted, TextAlignmentOptions.Right);
                Kit.MiddleRight(arrow.rectTransform, Style.Pad, 14f, Style.OneLine + 4f);
                controls = 14f + 12f;
                break;

            case RowKind.Action:
                verb = AddButton(root, Row.Verb, Style.Pad, 0, Tap, buttons);
                controls = buttons[0].sizeDelta.x + 14f;
                if (Row.OtherVerb == null) break;
                AddButton(root, Row.OtherVerb, Style.Pad + buttons[0].sizeDelta.x + 8f, 0, () => { Press(Row.OtherRun); window.RefreshSoon(); }, buttons);
                controls += buttons[1].sizeDelta.x + 8f;
                break;

            case RowKind.Number:
                AddButton(root, "+", Style.Pad, StepWidth, () => Nudge(1), buttons).fontSize = 20f;
                AddButton(root, "-", Style.Pad + NumberWidth - StepWidth, StepWidth, () => Nudge(-1), buttons).fontSize = 20f;
                value = AddButton(root, "", Style.Pad + StepWidth + 4f, NumberWidth - StepWidth * 2 - 8f, TypeNumber, buttons);
                Kit.Paint(value, Style.Accent);
                controls = NumberWidth + 10f;
                break;
        }

        bool onBar = Style.Compact && Row.Kind == RowKind.Link;
        float left = Style.Pad + lead + (Row.Mark.HasValue ? 22f : 0f);
        float wide = width - left - Style.Pad;
        name = Kit.Label("Name", root, Row.Label, Style.TextSize, onBar ? Style.OnAccent : Style.Text, wrap: true, rich: Row.Rich);
        if (Row.LiveLabel != null) Guard(() => name.text = shownName = Row.LiveLabel() ?? "");
        if (Row.NeedsHost)
        {
            var mark = Kit.Label("Host", root, "HOST", Style.MarkSize, Style.Host);
            host = mark.rectTransform;
            hostWidth = Kit.TextWidth(mark) + 1f;
        }
        float hostRoom = Row.NeedsHost ? hostWidth + 8f : 0f;

        bool hasValue = Row.Kind is RowKind.Link or RowKind.Text && Row.GetText != null;
        if (hasValue)
        {
            value = Kit.Label("Value", root, "", Style.SmallSize, Row.Kind == RowKind.Text ? Style.Accent : onBar ? Style.OnAccent : Style.Muted, TextAlignmentOptions.Right, wrap: true, rich: Row.Rich);
            Guard(() => value.text = shownValue = ValueText(out _));
            valueColumn = width * (Row.Kind == RowKind.Text ? 0.5f : 0.42f) - controls;
        }

        // Too narrow for its longest word, or for the value: use the line underneath.
        float beside = wide - controls - (hasValue ? valueColumn + 6f : 0f);
        nameTooWide = (buttons.Count > 0 || hasValue) && Kit.WordWidth(name) > beside - hostRoom;
        bool below = nameTooWide || (hasValue && Kit.TextWidth(value) > valueColumn);
        valueBelow = hasValue && below;
        float textWidth = !below ? beside : hasValue ? wide - controls : wide;

        nameWidth = textWidth - hostRoom;
        nameHeight = Mathf.Max(20f, Kit.TextHeight(name, nameWidth));
        float text = nameHeight;
        TextMeshProUGUI note = null;
        float noteHeight = 0;
        if (!string.IsNullOrEmpty(Row.Note))
        {
            note = Kit.Label("Note", root, Row.Note, Style.NoteSize, onBar ? Style.OnAccent : Style.Muted, wrap: true);
            noteHeight = Kit.TextHeight(note, textWidth);
            text += noteHeight + 2f;
        }
        float under = 0;
        if (valueBelow)
        {
            valueWidth = wide - controls;
            valueHeight = Kit.TextHeight(value, valueWidth);
            under = valueHeight + 4f;
        }
        else if (below) under = Style.ButtonHeight + 8f;

        float height = Mathf.Max(Style.Row, text + under + (Style.Compact ? onBar ? 14f : 8f : 18f));
        float top = (height - text - under) / 2f;
        Kit.Across(root, y, height);
        Kit.TopLeft(name.rectTransform, left, top, nameWidth, nameHeight);
        if (host != null)
        {
            Kit.TopLeft(host, left, top + 1f, hostWidth, Style.OneLine);
            PlaceHost();
        }
        if (note != null) Kit.TopLeft(note.rectTransform, left, top + nameHeight + 2f, textWidth, noteHeight);
        if (Row.Mark.HasValue)
        {
            Image mark = Kit.Box("Mark", root, Row.Mark.Value);
            Kit.Round(mark, 6f);
            Kit.TopLeft(mark.rectTransform, Style.Pad + lead, (height - 12f) / 2f, 12f, 12f);
        }

        if (valueBelow)
        {
            value.alignment = TextAlignmentOptions.TopLeft;
            Kit.TopLeft(value.rectTransform, left, top + text + 4f, valueWidth, valueHeight);
        }
        else if (hasValue) Kit.TopRight(value.rectTransform, Style.Pad + controls - (Row.Kind == RowKind.Link ? 6f : 0f), 0, valueColumn, height);
        else if (below)
            foreach (RectTransform button in buttons)
                button.anchoredPosition = new Vector2(button.anchoredPosition.x, -(top + text + 8f + Style.ButtonHeight / 2f - height / 2f));

        if (Style.Compact && Row.Kind == RowKind.Switch && note == null && Row.LiveLabel == null)
        {
            float needs = left + Kit.TextWidth(name) + 1f + hostRoom;
            if (needs + 6f <= width)
            {
                Short = true;
                Width = needs + 6f;
                nameWidth = Kit.TextWidth(name) + 1f;
                Kit.TopLeft(root, 0, y, Width, height);
                Kit.TopLeft(name.rectTransform, left, top, nameWidth, nameHeight);
                PlaceHost();
            }
        }
        AddLine(root);
        return height;
    }

    private RectTransform host;
    private float nameWidth, nameHeight, hostWidth, valueColumn, valueWidth, valueHeight;
    private bool nameTooWide, valueBelow;

    // Right after the name, also when the name changes while the page is open.
    private void PlaceHost()
    {
        if (host == null) return;
        var place = new Vector2(name.rectTransform.anchoredPosition.x + Mathf.Min(Kit.TextWidth(name), nameWidth) + 8f, host.anchoredPosition.y);
        if (host.anchoredPosition != place) host.anchoredPosition = place;
    }

    // What a Link or Text row shows as its value.
    private string ValueText(out bool empty)
    {
        string text = Row.GetText() ?? "";
        empty = Row.Kind == RowKind.Text && text.Length == 0;
        return empty ? Row.Placeholder ?? "" : text;
    }

    // The value changed. If it no longer fits the way this row was laid out, the page is laid out again.
    private void CheckValue()
    {
        bool same = Row.Kind == RowKind.Info || valueBelow == (nameTooWide || Kit.TextWidth(value) > valueColumn);
        if (same && (Row.Kind == RowKind.Info || valueBelow)) same = Mathf.Abs(Kit.TextHeight(value, valueWidth) - valueHeight) < 1f;
        if (!same) Outgrown();
    }

    private const float StepWidth = 40f, NumberWidth = 172f;

    // Width 0: as wide as its text needs.
    private static TextMeshProUGUI AddButton(RectTransform root, string text, float fromRight, float width, Action click, List<RectTransform> into)
    {
        Image button = Kit.Button("Run", root, Style.Control, click);
        var label = Kit.Label("Verb", button.transform, text, Style.SmallSize, Style.Text, TextAlignmentOptions.Center);
        if (width <= 0) width = Mathf.Max(72f, Kit.TextWidth(label) + 26f);
        Kit.MiddleRight(button.rectTransform, fromRight, width, Style.ButtonHeight);
        Kit.Fill(label.rectTransform, 4f, 0, 4f, 0);
        into.Add(button.rectTransform);
        return label;
    }

    private static void AddLine(RectTransform root)
    {
        if (Style.Compact) return;
        var line = Kit.Box("Line", root, Style.Line).rectTransform;
        line.anchorMin = Vector2.zero;
        line.anchorMax = new Vector2(1, 0);
        line.pivot = new Vector2(0.5f, 0);
        line.offsetMin = new Vector2(Style.Pad, 0);
        line.offsetMax = new Vector2(Style.Rounded ? -Style.Pad : 0, 1f);
    }

    // Name and value on top, then  -  ----|------  +  : the bar for big changes, the buttons for exact ones.
    private float BuildSlider(RectTransform parent, float y, float width)
    {
        if (Style.Compact) return BuildThickSlider(parent, y, width);
        const float barHeight = 42f;
        RectTransform root = whole = Kit.Box("Slider", parent, Style.Over(Style.Page)).rectTransform;

        valueWidth = width * 0.3f;
        float room = width - Style.Pad * 2 - valueWidth - 8f;
        var label = Kit.Label("Name", root, Row.Label, Style.TextSize, Style.Text, TextAlignmentOptions.TopLeft, wrap: true);
        float labelHeight = Mathf.Max(Style.OneLine, Kit.TextHeight(label, room));
        Kit.TopLeft(label.rectTransform, Style.Pad, 10f, room, labelHeight);
        float barTop = labelHeight + 14f;
        value = Kit.Label("Value", root, "", Style.SmallSize, Style.Accent, TextAlignmentOptions.Right);
        Kit.TopRight(value.rectTransform, Style.Pad, 10f, valueWidth, Style.OneLine);

        AddStep(root, "-", Style.Pad, barTop, false);
        AddStep(root, "+", Style.Pad, barTop, true);

        // The touch area is taller than the thin bar you see.
        Image area = Kit.Box("Bar", root, new Color(0, 0, 0, 0), true);
        float side = Style.Pad + 40f + 14f;
        Kit.Across(area.rectTransform, barTop, barHeight, side, side);
        Image back = Kit.Box("Back", area.transform, Style.Control);
        Kit.Round(back, 2f);
        MiddleStrip(back.rectTransform);
        RectTransform fillArea = Kit.Rect("FillArea", area.transform);
        MiddleStrip(fillArea);
        fill = Kit.Box("Fill", fillArea, Style.Accent);
        Kit.Round(fill, 2f);
        fill.rectTransform.sizeDelta = Vector2.zero;
        RectTransform handleArea = Kit.Rect("HandleArea", area.transform);
        Kit.Fill(handleArea);
        Image handle = Kit.Box("Handle", handleArea, Style.Knob);
        Kit.Round(handle, 7f);
        handle.rectTransform.sizeDelta = new Vector2(14f, -18f);

        slider = area.gameObject.AddComponent<Slider>();
        slider.transition = Selectable.Transition.None;
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.minValue = Row.Min;
        slider.maxValue = Row.Max;

        float height = barTop + barHeight + 6f;
        if (!string.IsNullOrEmpty(Row.Note))
        {
            var note = Kit.Label("Note", root, Row.Note, Style.NoteSize, Style.Muted, wrap: true);
            float noteHeight = Kit.TextHeight(note, width - Style.Pad * 2);
            Kit.TopLeft(note.rectTransform, Style.Pad, height, width - Style.Pad * 2, noteHeight);
            height += noteHeight + 8f;
        }

        Kit.Across(root, y, height);
        AddLine(root);
        return height;
    }

    //  -  [====O  3.00x    ]  +   Name : one line, with the value on the bar.
    private float BuildThickSlider(RectTransform parent, float y, float width)
    {
        const float step = 28f, thick = 20f, between = 6f;
        RectTransform root = whole = Kit.Box("Slider", parent, Style.Over(Style.Page)).rectTransform;
        float bar = (width - Style.Pad * 2) * 0.6f, room = width - Style.Pad * 2 - bar - 10f;
        var label = Kit.Label("Name", root, Row.Label, Style.TextSize, Style.Text, wrap: true);
        float labelHeight = Kit.TextHeight(label, room), height = Mathf.Max(40f, labelHeight + 8f);
        Kit.TopRight(label.rectTransform, Style.Pad, (height - labelHeight) / 2f, room, labelHeight);

        foreach (bool up in new[] { false, true })
        {
            Image button = Kit.Button(up ? "More" : "Less", root, Style.Control, () => Nudge(up ? 1 : -1));
            Kit.TopLeft(button.rectTransform, Style.Pad + (up ? bar - step : 0), (height - step) / 2f, step, step);
            var sign = Kit.Label("Sign", button.transform, up ? "+" : "-", 17f, Style.Text, TextAlignmentOptions.Center);
            Kit.Fill(sign.rectTransform);
        }

        // The touch area is taller than the bar you see.
        Image area = Kit.Box("Bar", root, new Color(0, 0, 0, 0), true);
        valueWidth = bar - (step + between) * 2;
        Kit.TopLeft(area.rectTransform, Style.Pad + step + between, 0, valueWidth, height);
        Image back = Kit.Box("Back", area.transform, Style.Control);
        Kit.Round(back, thick / 2f);
        MiddleStrip(back.rectTransform, thick);
        // The knob stays inside the bar, and the filled part ends under it
        RectTransform fillArea = Kit.Rect("FillArea", area.transform);
        MiddleStrip(fillArea, thick);
        fillArea.offsetMin = new Vector2(thick / 2f, fillArea.offsetMin.y);
        fillArea.offsetMax = new Vector2(-thick / 2f, fillArea.offsetMax.y);
        fill = Kit.Box("Fill", fillArea, Style.DarkAccent);
        Kit.Round(fill, thick / 2f);
        fill.rectTransform.sizeDelta = new Vector2(thick, 0);
        RectTransform handleArea = Kit.Rect("HandleArea", area.transform);
        Kit.Fill(handleArea, thick / 2f, 0, thick / 2f, 0);
        Image handle = Kit.Box("Handle", handleArea, Style.Accent);
        Kit.Round(handle, thick / 2f);
        handle.rectTransform.sizeDelta = new Vector2(thick, thick - height);
        value = Kit.Label("Value", area.transform, "", Style.SmallSize, Style.Text, TextAlignmentOptions.Center);
        Kit.Fill(value.rectTransform);

        slider = area.gameObject.AddComponent<Slider>();
        slider.transition = Selectable.Transition.None;
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.minValue = Row.Min;
        slider.maxValue = Row.Max;

        if (!string.IsNullOrEmpty(Row.Note))
        {
            var note = Kit.Label("Note", root, Row.Note, Style.NoteSize, Style.Muted, wrap: true);
            float noteHeight = Kit.TextHeight(note, width - Style.Pad * 2);
            Kit.TopLeft(note.rectTransform, Style.Pad, height, width - Style.Pad * 2, noteHeight);
            height += noteHeight + 6f;
        }
        Kit.Across(root, y, height);
        return height;
    }

    private static void MiddleStrip(RectTransform rt, float height = 4f)
    {
        rt.anchorMin = new Vector2(0, 0.5f);
        rt.anchorMax = new Vector2(1, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(0, height);
    }

    private void AddStep(RectTransform root, string sign, float edge, float top, bool up)
    {
        Image button = Kit.Button(up ? "More" : "Less", root, Style.Control, () => Nudge(up ? 1 : -1));
        if (up) Kit.TopRight(button.rectTransform, edge, top + 2f, 40f, Style.ButtonHeight);
        else Kit.TopLeft(button.rectTransform, edge, top + 2f, 40f, Style.ButtonHeight);
        var label = Kit.Label("Sign", button.transform, sign, 20f, Style.Text, TextAlignmentOptions.Center);
        Kit.Fill(label.rectTransform);
    }

    // ---- behaviour -------------------------------------------------------------------------------------------

    private void Nudge(int direction)
    {
        Guard(() =>
        {
            float step = Row.Step > 0 ? Row.Step : (Row.Max - Row.Min) / 20f;
            SetNumber(Row.GetNumber() + step * direction);
        });
        Refresh();
    }

    private void SetNumber(float number)
    {
        if (Row.Step > 0 && Row.Kind == RowKind.Slider) number = Row.Min + Mathf.Round((number - Row.Min) / Row.Step) * Row.Step;
        Row.SetNumber(Mathf.Clamp(number, Row.Min, Row.Max));
    }

    private void TypeNumber()
    {
        if (failed) return;
        Row asked = Row;
        Platform.AskText("", 12, Row.Label, text => Guard(() =>
        {
            if (Row != asked && !Fits(asked)) return;
            if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float number)) SetNumber(number);
            Refresh();
        }), Typing.Decimals);
    }

    // Every frame while the page is open: the slider follows your finger without waiting for the next refresh.
    internal void PollSlider()
    {
        if (slider == null || failed || waits || slider.value == sliderShown) return;
        float moved = slider.value;
        sliderShown = moved;
        Guard(() => SetNumber(moved));
        ShowNumber(keepHandle: true);
    }

    // A finger is on it, but it may still turn out to be scrolling the page: nothing changes until that's known.
    private bool waits;

    internal RectTransform Bar => slider != null ? (RectTransform)slider.transform : null;

    internal void Wait() => waits = true;

    // The finger is scrolling: this one stays as it was, and doesn't follow it until it's lifted.
    internal void StayPut()
    {
        waits = false;
        if (slider == null) return;
        slider.interactable = false;
        slider.SetValueWithoutNotify(sliderShown);
    }

    internal void Free()
    {
        waits = false;
        if (slider != null) slider.interactable = true;
    }

    private void ShowNumber(bool keepHandle)
    {
        Guard(() =>
        {
            float number = Row.GetNumber();
            ShowFitted(Row.Format != null ? Row.Format(number) : number.ToString("0.#"), valueWidth, Style.OneLine);
            if (keepHandle) return;
            number = Mathf.Clamp(number, Row.Min, Row.Max);
            if (Mathf.Abs(slider.value - number) > 0.0001f) slider.SetValueWithoutNotify(number);
            sliderShown = slider.value;
        });
    }

    private void ShowFitted(string text, float width, float height)
    {
        text ??= "";
        if (shownValue == text) return;
        value.text = shownValue = text;
        Kit.Fit(value, Style.SmallSize, width, height);
    }

    private void Tap()
    {
        if (failed) return;
        switch (Row.Kind)
        {
            case RowKind.Switch:
            case RowKind.Check:
                Guard(() =>
                {
                    bool on = !Row.GetBool();
                    Row.SetBool(on);
                    if (on && Row.CloseAfter) window.Close();
                });
                break;
            case RowKind.Option:
                Press(Row.Run);
                window.Back();
                return;
            case RowKind.Action:
                if (Row.Confirm && Time.unscaledTime > sureUntil)
                {
                    sureUntil = Time.unscaledTime + 3f;
                    Kit.SetText(verb, "Sure?");
                    return;
                }
                sureUntil = 0;
                Press(Row.Run);
                if (Row.CloseAfter) window.Close();
                break;
            case RowKind.Link:
                window.Push(Row.Target);
                return;
            case RowKind.Text:
                Row asked = Row;
                Platform.AskText(Row.GetText() ?? "", Row.MaxLength, Row.Label, text => Guard(() => asked.SetText(text)), Row.Typing);
                break;
        }
        window.RefreshSoon();
    }

    // The page was replaced; a keyboard that is still open may call this row once more.
    internal void Drop() => dropped = true;

    internal void Refresh()
    {
        if (failed || dropped) return;
        if (slider != null) { if (!waits) ShowNumber(keepHandle: false); return; }

        if (Row.GetBool != null)
        {
            Guard(() =>
            {
                bool on = Row.GetBool();
                if (fill != null)
                {
                    if (shownTick != on) { shownTick = on; fill.enabled = on; }
                    return;
                }
                if (shownOn != on)
                {
                    shownOn = on;
                    if (Style.Compact)
                    {
                        Kit.Paint(track, on ? Style.DarkAccent : Style.Control);
                        knob.anchoredPosition = new Vector2(on ? 16f : 2f, -2f);
                        return;
                    }
                    Kit.Paint(track, on ? Style.Accent : Style.Control);
                    knob.anchoredPosition = new Vector2(on ? 25f : 3f, -3f);
                }
                if (Style.Compact) return;
                bool dark = on && Theme.DarkKnobs;
                if (dark != darkKnob) { darkKnob = dark; knobFace.color = dark ? Style.SolidRail : Style.Knob; }
            });
        }

        if (name != null && Row.LiveLabel != null) Guard(() =>
        {
            string text = Row.LiveLabel() ?? "";
            if (shownName == text) return;
            name.text = shownName = text;
            PlaceHost();
            if (Mathf.Abs(Mathf.Max(20f, Kit.TextHeight(name, nameWidth)) - nameHeight) > 1f) Outgrown();
        });
        if (Row.Confirm && sureUntil > 0 && Time.unscaledTime > sureUntil) { sureUntil = 0; Kit.SetText(verb, Row.Verb); }
        if (Row.Kind == RowKind.Number) Guard(() => ShowFitted(Row.Format(Row.GetNumber()), NumberWidth - StepWidth * 2 - 16f, Style.ButtonHeight));
        if (value == null || Row.GetText == null) return;
        Guard(() =>
        {
            bool empty = false;
            string text = Row.Kind == RowKind.Info ? Row.GetText() ?? "" : ValueText(out empty);
            if (shownValue != text) { value.text = shownValue = text; CheckValue(); }
            if (Row.Kind != RowKind.Text) return;
            if (shownEmpty == empty) return;
            shownEmpty = empty;
            Kit.Paint(value, empty ? Style.Muted : Style.Accent);
        });
    }

    // A button only runs when it's tapped, so one that failed can be tried again. Most fail because they need a game.
    private void Press(Action action)
    {
        try { action(); }
        catch (Exception ex)
        {
            Platform.LogError($"{Row.Label}: {ex}");
            window.Say(Platform.InLobbyOrGame ? $"{Row.Label} didn't work this time." : "Join a game first.");
        }
    }

    // A row that fails is switched off until the page is opened again, instead of failing several times a second
    // (every caught null reference is very slow on ARM-translating emulators).
    private void Guard(Action action)
    {
        try { action(); }
        catch (Exception ex)
        {
            failed = true;
            Platform.LogError($"{Row.Label}: {ex}");
            window.Say($"{Row.Label} isn't available right now.");
        }
    }
}
