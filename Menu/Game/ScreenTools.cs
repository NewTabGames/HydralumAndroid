// The Resolution option. The game draws at about 800 pixels high by itself, however sharp the screen is. One above the phone's own
// goes back by itself after 10 seconds unless it's kept, so a picture that shows nothing can't leave anyone stuck.
// From a HUD button or a chat command it stays until the game is closed, since there's nothing to tap Keep on. Only talks to Platform, so the preview checks this same file.

using System;
using UnityEngine;

namespace HydralumMobile;

internal static class ScreenTools
{
    internal static readonly int[] Percents = { 25, 50, 75, 100, 125, 150, 175, 200 };     // of the phone's own
    internal static Action<string> Say = _ => { };

    internal const int Normal = 0;      // the game's own size
    private const int LowestHeight = 480;

    private const float TryFor = 10f;
    private const int MostAsks = 3;

    private static Vector2 full, normal, display, seen;
    private static int trying = -1;    // the percentage being tried, -1 = none
    private static float left, wait, began;
    private static int asked;          // times in a row the phone was asked for the same size
    private static bool held;          // no countdown
    private static bool picked;        // just picked: say how it went
    private static int before;         // the one to go back to when the phone refuses
    private static bool changed;       // the game's own size is never touched until something else is picked

    internal static bool Trying => trying >= 0;
    internal static bool CountsDown => Trying && !held;
    internal static int SecondsLeft => Mathf.Max(0, Mathf.CeilToInt(left));
    internal static int Now => Trying ? trying : Platform.Resolution;
    internal static float FullHeight => full.y;
    internal static bool Changed => changed;

    internal static Vector2 Size(int percent)
    {
        if (percent == Normal) return normal;
        Vector2 size = full * percent / 100f;
        return new Vector2(Mathf.Round(size.x / 2f) * 2f, Mathf.Round(size.y / 2f) * 2f);
    }

    internal static string Name(int percent) => percent == Normal ? "Normal" : $"{percent}%";

    // Phones can't draw a picture wider than their graphics chip allows, and very low ones can't be read.
    internal static bool Possible(int percent)
        => percent == Normal || (Size(percent).y >= LowestHeight && (percent <= 100 || Size(percent).x <= Platform.WidestPicture));

    internal static void Try(int percent, bool hold = false)
    {
        trying = -1;
        held = hold;
        before = Platform.Resolution;
        if (percent <= 100) Platform.Resolution = percent;        // the phone can always show these
        else if (percent != Platform.Resolution) trying = percent;
        picked = true;
        left = TryFor;
        changed = true;
        AskAgain();
    }

    internal static void Keep()
    {
        if (!Trying) return;
        Platform.Resolution = trying;
        trying = -1;
    }

    internal static void Tick(float seconds)
    {
        Measure();

        if (changed && Platform.ScreenSize != seen)
        {
            seen = Platform.ScreenSize;
            Platform.ScreenChanged(seen.y / began);
        }

        if (CountsDown)
        {
            left -= Mathf.Min(seconds, 0.1f);     // the pause while the screen changes doesn't count
            if (left <= 0f) GoBack($"Went back to {Name(Platform.Resolution).ToLowerInvariant()}.");
        }

        wait -= seconds;
        if (wait > 0f) return;
        wait = 1f;

        if (Now == Normal && !changed) return;
        Vector2 want = Size(Now);
        if (Mathf.Abs(Platform.ScreenSize.y - want.y) <= 2f)
        {
            asked = 0;
            if (Now == Normal) Platform.OtherSize = false;
            if (picked) Say($"The game now draws at {Platform.ScreenSize.x:0} x {Platform.ScreenSize.y:0}.{(CountsDown ? " Tap Keep to keep it." : "")}");
            picked = false;
            return;
        }
        if (asked >= MostAsks)
        {
            if (!Trying && !picked) return;
            if (!Trying) Platform.Resolution = before;
            GoBack("Your phone didn't accept that resolution.");
            return;
        }
        asked++;
        changed = true;
        if (Now != Normal) Platform.OtherSize = true;
        Platform.SetResolution((int)want.x, (int)want.y);
    }

    // For Eject Everything
    internal static void Restore()
    {
        trying = -1;
        if (Platform.ScreenSize != normal) Platform.SetResolution((int)normal.x, (int)normal.y);
    }

    private static void GoBack(string message)
    {
        trying = -1;
        picked = false;
        AskAgain();
        Say(message);
    }

    private static void AskAgain() { asked = 0; wait = 0f; }

    private static void MeasureNormal()
    {
        if (changed) return;
        Vector2 screen = Platform.ScreenSize;
        began = screen.y;
        // The phone may start the game in the size it had last time, so the game's own is remembered.
        if (!Platform.OtherSize || Platform.GameHeight <= 0) Platform.GameHeight = (int)screen.y;
        normal = screen.y == Platform.GameHeight ? screen : new Vector2(Mathf.Round(Platform.GameHeight * screen.x / screen.y), Platform.GameHeight);
        if (Platform.OtherSize && Platform.Resolution == Normal) changed = true;      // closed while trying one out: put it back
    }

    // 100% is the phone's whole screen. The game's shape is kept, since it may leave out the strip beside the camera.
    private static void Measure()
    {
        MeasureNormal();
        Vector2 now = Platform.DisplaySize;
        if (full != Vector2.zero && now == display) return;
        bool first = full == Vector2.zero;
        display = now;
        Vector2 screen = Platform.ScreenSize;
        float height = Mathf.Min(now.x, now.y), width = Mathf.Max(now.x, now.y);
        if (height < 1f) { height = screen.y; width = screen.x; }
        full = new Vector2(first ? Mathf.Round(height * screen.x / screen.y) : width, height);   // later: a folding phone was opened
        seen = screen;
        AskAgain();
    }
}
