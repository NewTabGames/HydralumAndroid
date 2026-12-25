// Settings > Errors: what went wrong, to copy in one tap.

using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HydralumMobile;

internal static class ErrorPages
{
    private const int Lines = 15, MostCrashes = 5;
    private static float next;
    private static string state = "";

    internal static Page ErrorsTab() => new("Errors", ErrorList, () =>
    {
        // Redrawn at most once a second, since some errors come back every frame
        if (Time.unscaledTime < next) return state;
        next = Time.unscaledTime + 1f;
        return state = $"{Errors.Version}";
    });

    private static void ErrorList(PageBuilder p)
    {
        p.Action("Report", "Copy", () => LogPages.Copy(Errors.Report(), "Copied. It can contain player names."), "Everything on this page.").Also("Clear", () => { Errors.Clear(); next = 0; });

        p.Heading("Crashes");
        List<Errors.Crash> crashes = Errors.Crashes;
        if (crashes.Count == 0) p.Info("None.");
        foreach (Errors.Crash one in crashes.Take(MostCrashes))
        {
            Errors.Crash crash = one;
            p.Action(crash.When, "Copy", () => LogPages.Copy(Errors.ReportOf(crash), "Copied. It can contain player names."), crash.What);
        }
        if (crashes.Count > 0) p.Action("Saved crashes", "Delete", () => { Errors.DeleteCrashes(); next = 0; }).Sure();

        p.Heading("Errors from Hydralum");
        p.Info(List(true));

        p.Heading("Errors from the game");
        p.Info("Among Us makes a few in every game. They're usually harmless.");
        p.Info(List(false));
    }

    private static string List(bool ours)
    {
        List<Errors.Entry> list = Errors.Of(ours);
        if (list.Count == 0) return "None.";
        string shown = string.Join("\n", list.Take(Lines).Select(e => $"{(e.Count > 1 ? $"{e.Count}x " : "")}{e.First}"));
        return list.Count > Lines ? $"{shown}\nand {list.Count - Lines} more" : shown;
    }
}
