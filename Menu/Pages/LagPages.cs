// Settings > Lag: what slows the game down.

using UnityEngine;

namespace HydralumMobile;

internal static class LagPages
{
    internal static Page Tab() => new("Lag", Finder, () => $"{Lag.On} {Lag.GettingReady}");

    private static void Finder(PageBuilder p)
    {
        p.Switch("Find Lag", () => Lag.On, v => Lag.On = Platform.FindLag = v, "Play for a bit, then come back here.");

        p.Heading("What's slow");
        Live(p, () => Lag.GettingReady ? "Getting ready..." : Lag.Verdict);

        p.Heading("Last 30 seconds");
        Live(p, () => Lag.Meter.Speed(Lag.Limit, Lag.Ping));

        if (Lag.On)
        {
            p.Heading("What Hydralum uses per frame");
            Live(p, Lag.Meter.Uses);
        }

        p.Heading("Stutters");
        Live(p, () => Lag.Meter.StutterList(Time.unscaledTime));
        p.Action("Results", "Copy", () => LogPages.Copy(Lag.Report(), "Copied.")).Also("Clear", Lag.Meter.Clear);
    }

    // A line that changes, at most once a second so it can be read.
    private static void Live(PageBuilder p, System.Func<string> text)
    {
        string shown = null;
        float next = 0;
        p.Info("").GetText = () =>
        {
            if (shown == null || Time.unscaledTime >= next)
            {
                next = Time.unscaledTime + 1f;
                shown = text();
            }
            return shown;
        };
    }
}
