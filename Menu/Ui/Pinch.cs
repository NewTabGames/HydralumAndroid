// Two fingers moving apart or together, like zooming a photo. Fingers on the menu, a button or the joystick don't count,
// and neither do two that came down at different times, so walking and tapping never zooms. A short tap with both is told
// apart from that.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace HydralumMobile;

internal sealed class Pinch
{
    private const float Together = 0.6f;       // seconds between the two fingers

    private readonly Dictionary<int, float> free = new();       // when each one came down
    private readonly HashSet<int> seen = new(), now = new(), used = new();
    private readonly List<int> gone = new();
    private (int, int) pair = (-1, -1);
    private float start, last;
    private Vector2 startA, startB, lastA, lastB;

    // From the moment the fingers have clearly moved until one is lifted.
    internal bool Active { get; private set; }

    // Halfway between the two.
    internal Vector2 Middle => (lastA + lastB) / 2f;

    // The middle of a tap with two fingers at once, in the frame the first of them is lifted.
    internal Vector2? Tapped { get; private set; }

    // How much bigger the view gets this frame: 1 is no change. `walking` is the joystick's finger, `least` how far (in
    // pixels) the fingers have to move first.
    internal float Look(List<Fingers.Touch> touches, Func<Fingers.Touch, bool> isFree, int walking, float time, float least)
    {
        now.Clear();
        foreach (Fingers.Touch t in touches) if (!t.Lifted) now.Add(t.Id);
        seen.IntersectWith(now);
        used.IntersectWith(now);
        gone.Clear();
        foreach (int id in free.Keys) if (!now.Contains(id) || id == walking) gone.Add(id);
        Tapped = WasTap(walking, time, least) ? (lastA + lastB) / 2f : null;
        foreach (int id in gone) free.Remove(id);
        foreach (Fingers.Touch t in touches)
            if (!t.Lifted && seen.Add(t.Id) && t.Id != walking && isFree(t)) free[t.Id] = time;

        if (free.Count != 2) { Stop(); return 1f; }

        Fingers.Touch a = default, b = default;
        bool first = true;
        foreach (Fingers.Touch t in touches)
        {
            if (!free.ContainsKey(t.Id)) continue;
            if (first) a = t; else b = t;
            first = false;
        }
        float apart = Mathf.Max((a.At - b.At).magnitude, 1f);

        if (pair != (a.Id, b.Id))
        {
            Stop();
            pair = (a.Id, b.Id);
            start = apart;
            startA = a.At;
            startB = b.At;
        }
        lastA = a.At;
        lastB = b.At;
        if (!Active)
        {
            // One finger may stay down while the other takes a new grip.
            if (Mathf.Abs(free[a.Id] - free[b.Id]) > Together && !used.Contains(a.Id) && !used.Contains(b.Id)) return 1f;
            if (Mathf.Abs(apart - start) < least) return 1f;
            Active = true;
            used.Add(a.Id);
            used.Add(b.Id);
            last = apart;       // from here, so it doesn't jump
            return 1f;
        }
        float change = last / apart;
        last = apart;
        return change;
    }

    private bool WasTap(int walking, float time, float least)
    {
        (int a, int b) = pair;
        if (a < 0 || Active || free.Count != 2 || a == walking || b == walking || (now.Contains(a) && now.Contains(b)) || used.Contains(a) || used.Contains(b)) return false;
        return Mathf.Abs(free[a] - free[b]) < 0.25f && time - Mathf.Min(free[a], free[b]) < 0.5f
            && (lastA - startA).magnitude < least && (lastB - startB).magnitude < least;
    }

    private void Stop()
    {
        Active = false;
        pair = (-1, -1);
    }
}
