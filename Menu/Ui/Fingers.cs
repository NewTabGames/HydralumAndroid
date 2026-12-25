// Which finger is whose. One that lands on the menu belongs to the menu until it's lifted, the others to the game, so
// you can keep walking with one finger while another taps the menu.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace HydralumMobile;

internal sealed class Fingers
{
    internal readonly struct Touch
    {
        internal readonly int Id;
        internal readonly Vector2 At;
        internal readonly bool Lifted;
        internal Touch(int id, Vector2 at, bool lifted) { Id = id; At = at; Lifted = lifted; }
    }

    private const int None = -1;
    private readonly HashSet<int> onMenu = new(), seen = new(), now = new();
    private readonly List<int> order = new();
    private int followed = None;

    internal bool Any { get; private set; }

    // The one finger the menu listens to: the first, until another lands on the menu.
    internal Vector2 Point { get; private set; }
    internal bool Down { get; private set; }
    internal bool Held { get; private set; }

    internal bool OnMenu => onMenu.Count > 0;
    internal bool IsMenus(int finger) => onMenu.Contains(finger);

    // The same by its place in Unity's list, which changes when an earlier finger is lifted.
    internal bool IsMenusAt(int place) => place >= 0 && place < order.Count && onMenu.Contains(order[place]);

    // Once every frame, with all fingers that are on the screen or were just lifted.
    internal void Look(List<Touch> touches, Func<Vector2, bool> covers)
    {
        now.Clear();
        order.Clear();
        foreach (Touch t in touches) { now.Add(t.Id); order.Add(t.Id); }
        seen.IntersectWith(now);
        onMenu.IntersectWith(seen);
        if (!seen.Contains(followed)) followed = None;

        Any = touches.Count > 0;
        Down = Held = false;
        foreach (Touch t in touches)
        {
            if (seen.Contains(t.Id)) continue;
            bool menus = covers(t.At);
            if (menus) onMenu.Add(t.Id);
            if (followed != None && (!menus || onMenu.Contains(followed))) continue;
            followed = t.Id;
            Down = true;
        }

        foreach (Touch t in touches)
        {
            if (t.Id == followed) { Point = t.At; Held = !t.Lifted; }
            if (t.Lifted) seen.Remove(t.Id); else seen.Add(t.Id);      // its number is used again for the next finger
        }
    }
}
