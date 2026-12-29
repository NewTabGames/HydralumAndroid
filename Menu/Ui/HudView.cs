// Draws the HUD buttons of the layout in use, over the game and under the menu. It reads one finger directly, like the
// floating button, so it works while the menu is closed and while another finger walks. Also drawn here: the list of
// players a button asks for, and the bar that shows while the buttons are being moved.

using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HydralumMobile;

internal sealed class HudView
{
    private const float Height = 40f, TextSize = 14f, Edge = 4f, Gap = 6f, Slide = 10f;

    private sealed class Item
    {
        internal HudButton Of;
        internal RectTransform Box;
        internal Image Back, On;
        internal TextMeshProUGUI Label;
        internal Rect At;                   // dp, from the bottom left of the screen
        internal Feature Feature;           // to see whether it's on
        internal bool Looked, Lit, Under;    // Under: the open menu is over it
    }

    // Something else that can be tapped: a player, or a button of the bar.
    private sealed class Spot
    {
        internal Rect At;
        internal Image Back;
        internal Action Do;
    }

    private readonly RectTransform root;
    private readonly float scale, unit;     // unit: what makes 1 dp the same size at every Menu size
    private readonly Rect room;
    private readonly List<Item> items = new();
    private readonly List<Spot> spots = new();
    private RectTransform holder, box;
    private Rect boxAt;
    private int version = -1;
    private float builtSize;

    private Item pressed;
    private Spot pressedSpot;
    private Vector2 pressAt, grab;
    private bool dragged;
    private float nextLook;
    private bool? wasPlaying, wasInGame;

    private bool listing;                   // the box is the list of players
    private string listed = "";
    private int page;

    internal HudView(RectTransform canvas, float scale, Vector2 screen, Rect safe)
    {
        this.scale = scale;
        unit = 0.9f / Platform.SizeFactor;
        room = new Rect(safe.x / scale + Edge, safe.y / scale + Edge, safe.width / scale - Edge * 2, safe.height / scale - Edge * 2);
        root = Kit.Rect("Hud", canvas);
        Kit.Fill(root);
        root.gameObject.SetActive(false);
    }

    internal bool Active => root.gameObject.activeSelf;

    // `hide`: something of ours covers the screen. `taken`: this point belongs to what's drawn over the buttons.
    // `under`: this place (dp, from the bottom left) is behind the open menu, which can be see-through.
    internal void Tick(bool hide, Func<Vector2, bool> taken, Func<Rect, bool> under)
    {
        Hud.Tick();
        bool show = !hide && (Hud.Arranging || (Platform.HudOn && (Hud.Current.Buttons.Count > 0 || Hud.Asking != null)
            && (!Platform.HudOnlyPlaying || Platform.InLobbyOrGame) && (!Platform.HudHideText || !Platform.TextBehind)));
        if (show != Active)
        {
            root.gameObject.SetActive(show);
            Theme.Changed();
        }
        if (!show)
        {
            pressed = null;
            pressedSpot = null;
            Hud.StopAsking();
            return;
        }

        if (version != Hud.Version) Build();
        foreach (Item item in items)
        {
            bool behind = under(item.At);
            if (behind == item.Under) continue;
            item.Under = behind;
            item.Box.gameObject.SetActive(!behind);
            Theme.Changed();
        }
        TickList();
        Touch(taken);
        Look();
    }

    internal bool Covers(Vector2 point)
    {
        if (!Active) return false;
        if (Hud.Arranging) return true;
        Vector2 at = point / scale;
        return (box != null && boxAt.Contains(at)) || items.Any(i => !i.Under && i.At.Contains(at));
    }

    // ---- making it -------------------------------------------------------------------------------------------

    private static Color Faded(Color c, float alpha) => new(c.r, c.g, c.b, alpha);

    private void Build()
    {
        HudButton holding = pressed?.Of;
        version = Hud.Version;
        float size = unit * Platform.HudSize;
        var were = items.ToDictionary(i => i.Of, i => i.At);
        bool sameSize = size == builtSize;
        builtSize = size;
        if (holder != null) UnityEngine.Object.DestroyImmediate(holder.gameObject);
        holder = Kit.Rect("Buttons", root);
        Kit.Fill(holder);
        items.Clear();
        pressed = null;
        CloseBox();

        if (Hud.Arranging) Kit.Fill(Kit.Box("Shade", holder, new Color(0, 0, 0, 0.4f)).rectTransform);
        foreach (HudButton b in Hud.Current.Buttons) items.Add(Make(b));
        bool found = false;
        foreach (Item item in items.Where(i => i.Of.Place.x < 0f)) { FindPlace(item); found = true; }
        found |= KeepApart(were, sameSize);
        if (found) Hud.Changed(drawAgain: false);
        if (Hud.Arranging) MakeBar();
        if (holding != null) pressed = items.Find(i => i.Of == holding);
        nextLook = 0f;
        Theme.Changed();
    }

    private Item Make(HudButton b)
    {
        float size = unit * Platform.HudSize * b.Size, height = Height * size, alpha = Hud.Arranging ? 1f : Platform.HudOpacity;
        float radius = Mathf.Min(Style.ButtonRadius * size, height / 2f);

        var item = new Item { Of = b };
        item.Back = Kit.Box("HudButton", holder, Faded(Style.SolidRail, alpha));
        Kit.Round(item.Back, radius);
        item.Box = item.Back.rectTransform;
        item.Box.anchorMin = item.Box.anchorMax = item.Box.pivot = Vector2.zero;

        item.On = Kit.Box("On", item.Box, Faded(Style.Accent, alpha));
        Kit.Round(item.On, radius);
        Kit.Fill(item.On.rectTransform);
        item.On.gameObject.SetActive(false);

        item.Label = Kit.Label("Text", item.Box, b.Shown, TextSize * size, Style.Text, TextAlignmentOptions.Center);
        Kit.Fill(item.Label.rectTransform);
        float width = Mathf.Clamp(Kit.TextWidth(item.Label) + 24f * size, height * 1.35f, room.width * 0.6f);
        Kit.Fit(item.Label, TextSize * size, width - 12f * size, height);
        if (Hud.Arranging) Kit.Outline(item.Box, radius / 8f, radius);

        item.At = new Rect(0, 0, width, Mathf.Min(height, room.height));
        item.Box.sizeDelta = item.At.size;
        Put(item, new Vector2(room.x + b.Place.x * (room.width - width), room.y + b.Place.y * (room.height - height)));
        return item;
    }

    private void Put(Item item, Vector2 at)
    {
        item.At.x = Mathf.Clamp(at.x, room.x, Mathf.Max(room.x, room.xMax - item.At.width));
        item.At.y = Mathf.Clamp(at.y, room.y, Mathf.Max(room.y, room.yMax - item.At.height));
        item.Box.anchoredPosition = item.At.position;
    }

    private void Keep(Item item)
    {
        float freeX = room.width - item.At.width, freeY = room.height - item.At.height;
        item.Of.Place = new Vector2(freeX > 0 ? Mathf.Clamp01((item.At.x - room.x) / freeX) : 0, freeY > 0 ? Mathf.Clamp01((item.At.y - room.y) / freeY) : 0);
    }

    // A button that got wider, from a longer text, keeps its left side where it was, and the ones it would now be over
    // move along. Without room for that it gets another place. `were`: where each one was before.
    private bool KeepApart(Dictionary<HudButton, Rect> were, bool sameSize)
    {
        bool moved = false;
        foreach (Item item in items.OrderBy(i => i.At.x).ToList())
        {
            if (!were.TryGetValue(item.Of, out Rect old) || old.size == item.At.size) continue;
            if (sameSize)
            {
                Put(item, new Vector2(old.x, old.center.y - item.At.height / 2f));
                Keep(item);
                moved = true;
            }
            // Ones that were on top of each other already were put there.
            bool Hit(Item a, Item b) => a != b && a.At.Overlaps(b.At) && !(were.TryGetValue(a.Of, out Rect x) && were.TryGetValue(b.Of, out Rect y) && x.Overlaps(y));
            var places = items.ToDictionary(i => i, i => i.At);
            var push = new Queue<Item>(new[] { item });
            bool fits = true;
            while (fits && push.Count > 0)
            {
                Item by = push.Dequeue();
                foreach (Item other in items.Where(i => Hit(by, i)).ToList())
                {
                    float x = by.At.xMax + Gap * unit;
                    if (other == item || x + other.At.width > room.xMax) { fits = false; break; }
                    Put(other, new Vector2(x, other.At.y));
                    push.Enqueue(other);
                }
            }
            if (fits) { foreach (Item i in items.Where(i => i.At != places[i])) { Keep(i); moved = true; } continue; }
            foreach (Item i in items) Put(i, places[i].position);
            item.Of.Place = new Vector2(-1f, 0f);
            FindPlace(item);
            moved = true;
        }
        return moved;
    }

    // For a new button: on the left above the game's joystick, next to the ones that are there already. Clear of the
    // Hydralum button.
    private void FindPlace(Item item)
    {
        float step = Height * unit * Platform.HudSize + Gap * unit, wide = item.At.width, high = item.At.height;
        Vector2 logo = Platform.FloatingPlace;
        var taken = items.Where(i => i.Of.Place.x >= 0f).Select(i => i.At).ToList();
        taken.Add(new Rect(logo.x * (room.xMax - 56f) - Gap, logo.y * (room.yMax - 56f) - Gap, 56f + Gap * 2 + Edge * 2, 56f + Gap * 2 + Edge * 2));

        Vector2 best = room.center - item.At.size / 2f;
        foreach (bool anywhere in new[] { false, true })
        for (float top = anywhere ? 1f : 0.62f; top > 0.05f; top -= step / room.height)
        {
            float y = room.y + top * room.height - high;
            if (y < room.y) break;
            for (float x = room.x; x + wide <= room.xMax; x += 8f)
            {
                var at = new Rect(x, y, wide, high);
                Rect hit = taken.FirstOrDefault(t => t.Overlaps(new Rect(at.x - Gap / 2f, at.y - Gap / 2f, at.width + Gap, at.height + Gap)));
                if (hit.width > 0f) { x = Mathf.Max(x, hit.xMax + Gap - 8f); continue; }
                if (!anywhere && x > room.x + room.width * 0.45f) break;       // the next line, before it gets into the middle
                Put(item, at.position);
                Keep(item);
                return;
            }
        }
        Put(item, best);
        Keep(item);
    }

    // ---- touching --------------------------------------------------------------------------------------------

    private void Touch(Func<Vector2, bool> taken)
    {
        Platform.Pointer(out Vector2 point, out bool down, out bool held);
        Vector2 at = point / scale;
        if (down && !taken(point))
        {
            pressAt = at;
            dragged = false;
            pressedSpot = spots.Find(s => s.At.Contains(at));
            pressed = pressedSpot != null || (box != null && boxAt.Contains(at)) ? null : items.FindLast(i => !i.Under && i.At.Contains(at));
            if (pressed != null) grab = pressed.At.position - at;
            Shade(true);
        }
        if (pressed == null && pressedSpot == null) return;

        if (held)
        {
            if ((at - pressAt).magnitude > Slide) dragged = true;
            if (dragged && pressed != null && Hud.Arranging) Move(pressed, at + grab);
            return;
        }

        Shade(false);
        Item item = pressed;
        Spot spot = pressedSpot;
        pressed = null;
        pressedSpot = null;
        if (spot != null) { if (spot.At.Contains(at)) spot.Do(); return; }
        if (Hud.Arranging)
        {
            if (dragged) { Keep(item); Hud.Changed(drawAgain: false); PlaceBar(); }
            else HudPages.Edit(item.Of);
            return;
        }
        if (!item.At.Contains(at)) return;       // slid off it: changed their mind
        Hud.Press(item.Of);
        item.Looked = false;
        nextLook = 0f;
    }

    private void Shade(bool on)
    {
        float alpha = Hud.Arranging ? 1f : Platform.HudOpacity;
        if (pressed != null) pressed.Back.color = on ? Faded(Color.Lerp(Style.SolidRail, Color.white, 0.3f), alpha) : Faded(Style.SolidRail, alpha);
        if (pressed != null) pressed.On.gameObject.SetActive(!on && pressed.Lit);
        if (pressedSpot != null) pressedSpot.Back.color = on ? Color.Lerp(Style.SolidControl, Color.white, 0.18f) : Style.SolidControl;
        Theme.Changed();
    }

    // Lines up with the other buttons when it's close to that.
    private void Move(Item item, Vector2 to)
    {
        const float near = 7f;
        float gap = Gap * unit, x = to.x, y = to.y, bestX = near, bestY = near;
        void TryX(float want) { if (Mathf.Abs(want - to.x) < bestX) { bestX = Mathf.Abs(want - to.x); x = want; } }
        void TryY(float want) { if (Mathf.Abs(want - to.y) < bestY) { bestY = Mathf.Abs(want - to.y); y = want; } }
        foreach (Item other in items)
        {
            if (other == item) continue;
            Rect o = other.At;
            TryX(o.x); TryX(o.xMax - item.At.width); TryX(o.xMax + gap); TryX(o.x - gap - item.At.width);
            TryY(o.y); TryY(o.yMax - item.At.height); TryY(o.yMax + gap); TryY(o.y - gap - item.At.height);
        }
        Put(item, new Vector2(x, y));
    }

    // ---- what's on -------------------------------------------------------------------------------------------

    private void Look()
    {
        // Looking one up reads a page of the menu, so that's one for each frame, and only when it can have changed.
        bool playing = Platform.InLobbyOrGame, inGame = PlayerTools.InGame;
        if (playing != wasPlaying || inGame != wasInGame)
        {
            wasPlaying = playing;
            wasInGame = inGame;
            foreach (Item item in items) item.Looked = false;
        }
        if (!Hud.Arranging)
        {
            Item next = items.Find(i => !i.Looked);
            if (next != null)
            {
                next.Looked = true;
                next.Feature = next.Of.OnPlayer ? null : Commands.Find(next.Of.Key, null);
                nextLook = 0f;
            }
        }

        if (Time.unscaledTime < nextLook) return;
        nextLook = Time.unscaledTime + 0.2f;
        foreach (Item item in items)
        {
            bool lit = !Hud.Arranging && Hud.Lit(item.Of, item.Feature);
            if (lit != item.Lit)
            {
                item.Lit = lit;
                if (item != pressed) item.On.gameObject.SetActive(lit);
                Theme.Changed();
            }
            Color text = lit && Theme.DarkText ? Style.DarkText : Style.Text;
            if (item.Label.color != text) item.Label.color = text;
            Kit.SetText(item.Label, Hud.AsksSure(item.Of) ? "Sure?" : item.Of.Shown);
        }
    }

    // ---- the box: a list of players, or the bar while moving -------------------------------------------------

    private void CloseBox()
    {
        if (box != null) UnityEngine.Object.DestroyImmediate(box.gameObject);
        box = null;
        spots.Clear();
        pressedSpot = null;
        listing = false;
        listed = "";
        Theme.Changed();
    }

    private void OpenBox(string title, float width, float height, float titleHeight)
    {
        CloseBox();
        Image back = Kit.Box("HudBox", root, Style.SolidPage);
        Kit.Round(back, Style.PanelRadius * unit);
        box = back.rectTransform;
        box.anchorMin = box.anchorMax = box.pivot = Vector2.zero;
        box.sizeDelta = new Vector2(width, height);
        PutBox(new Vector2(room.center.x - width / 2f, room.center.y - height / 2f));
        var label = Kit.Label("Text", box, title, TextSize * unit, Style.Text, TextAlignmentOptions.Center);
        Kit.Across(label.rectTransform, 0, titleHeight, Gap * unit, Gap * unit);
        Kit.Fit(label, TextSize * unit, width - Gap * unit * 4, titleHeight);
    }

    private void PutBox(Vector2 at)
    {
        Vector2 moved = at - boxAt.position;
        boxAt = new Rect(at, box.sizeDelta);
        box.anchoredPosition = at;
        foreach (Spot s in spots) s.At.position += moved;
    }

    // `x` and `y` count from the top left of the box.
    private void AddSpot(string text, float x, float y, float width, float height, Color? mark, Action run)
    {
        Image back = Kit.Box("Spot", box, Style.SolidControl);
        Kit.Round(back, Mathf.Min(Style.ButtonRadius * unit, height / 2f));
        Kit.TopLeft(back.rectTransform, x, y, width, height);
        float left = 0f;
        if (mark.HasValue)
        {
            float square = 14f * unit;
            Image color = Kit.Box("Mark", back.transform, mark.Value);
            Kit.Round(color, square / 4f);
            Kit.TopLeft(color.rectTransform, 9f * unit, (height - square) / 2f, square, square);
            left = square + 14f * unit;
        }
        var label = Kit.Label("Text", back.transform, text, TextSize * unit, Style.Text, mark.HasValue ? TextAlignmentOptions.Left : TextAlignmentOptions.Center);
        Kit.Fill(label.rectTransform, left);
        Kit.Fit(label, TextSize * unit, width - left - 8f * unit, height);
        spots.Add(new Spot { At = new Rect(boxAt.x + x, boxAt.yMax - y - height, width, height), Back = back, Do = run });
    }

    private void TickList()
    {
        if (Hud.Asking == null)
        {
            if (listing) CloseBox();
            page = 0;
            return;
        }
        if (pressedSpot != null) return;        // not under the finger
        List<PlayerControl> here = Hud.Others();
        if (here.Count == 0) { Hud.StopAsking(); return; }
        string now = $"{Hud.Asking.Shown} {page} {string.Join(" ", here.Select(p => $"{p.PlayerId}{PlayerTools.Name(p)}{PlayerTools.ColorOf(p)}"))}";
        if (now == listed) return;

        float gap = Gap * unit, wide = 150f * unit, high = 38f * unit, top = 30f * unit;
        int columns = Mathf.Clamp(Mathf.FloorToInt((room.width - gap) / (wide + gap)), 2, 4);
        wide = Mathf.Min(wide, (room.width - gap * (columns + 1)) / columns);
        int lines = Mathf.Max(2, Mathf.FloorToInt((room.height - top - gap) / (high + gap)));
        columns = Mathf.Min(columns, Mathf.Max(2, Mathf.CeilToInt((here.Count + 2) / 5f)));

        // The last places are for Everyone, Cancel and, when they don't all fit, More.
        int places = columns * lines, each = here.Count + 2 <= places ? here.Count : places - 3, pages = Mathf.CeilToInt(here.Count / (float)each);
        page %= pages;
        List<PlayerControl> shown = here.Skip(page * each).Take(each).ToList();
        int count = shown.Count + (pages > 1 ? 3 : 2), used = Mathf.CeilToInt(count / (float)columns);

        OpenBox(Hud.Asking.Shown, columns * (wide + gap) + gap, top + used * (high + gap), top);
        listing = true;
        listed = now;
        int at = 0;
        void Next(string text, Color? mark, Action run)
        {
            AddSpot(text, gap + at % columns * (wide + gap), top + at / columns * (high + gap), wide, high, mark, run);
            at++;
        }
        foreach (PlayerControl p in shown)
        {
            PlayerControl it = p;
            Next(PlayerTools.Name(it), PlayerTools.ColorOf(it), () => Hud.Picked(new List<PlayerControl> { it }));
        }
        if (pages > 1) Next($"More ({page + 1}/{pages})", null, () => page++);
        Next("Everyone", null, () => Hud.Picked(Hud.Others()));
        Next("Cancel", null, Hud.StopAsking);
        Theme.Changed();
    }

    private void MakeBar()
    {
        float gap = Gap * unit, wide = 110f * unit, high = 38f * unit, top = 32f * unit;
        OpenBox("Drag your buttons", wide * 2 + gap * 3, top + high + gap, top);
        AddSpot("New Button", gap, top, wide, high, null, HudPages.New);
        AddSpot("Done", wide + gap * 2, top, wide, high, null, () => Hud.Arrange(false));
        PlaceBar();
    }

    // Out of the way of the buttons, when there's room for that.
    private void PlaceBar()
    {
        if (box == null || listing) return;
        float x = room.center.x - boxAt.width / 2f, right = room.xMax - boxAt.width, low = room.y, middle = room.center.y - boxAt.height / 2f, high = room.yMax - boxAt.height;
        Vector2 now = boxAt.position;
        foreach (Vector2 at in new[] { now, new Vector2(x, high), new Vector2(x, low), new Vector2(x, middle), new Vector2(right, high), new Vector2(room.x, high), new Vector2(right, low), new Vector2(room.x, low), new Vector2(right, middle), new Vector2(room.x, middle) })
        {
            var place = new Rect(at, boxAt.size);
            if (items.Any(i => i.At.Overlaps(place))) continue;
            PutBox(at);
            return;
        }
        PutBox(new Vector2(x, high));
    }
}
