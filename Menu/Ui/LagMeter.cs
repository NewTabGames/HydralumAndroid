// Adds up where each frame's time goes and says in plain words what slows the game down. Only the numbers: Lag.cs feeds it.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace HydralumMobile;

internal sealed class LagMeter
{
    internal sealed class Part
    {
        internal string Name;
        internal bool CanTurnOff;
        internal long Now;                  // this frame, without the parts that ran inside it
        internal readonly long[] Each = new long[Seconds];
    }

    internal readonly struct Stutter
    {
        internal readonly float At, Milliseconds;
        internal readonly string Cause;
        internal Stutter(float at, float milliseconds, string cause) { At = at; Milliseconds = milliseconds; Cause = cause; }
    }

    internal const int Seconds = 30, MostStutters = 8;
    private const float LongFrame = 0.1f, Pause = 5f;       // longer than Pause: the phone was doing something else
    internal const string Loading = "the game was loading";
    internal const string Unknown = "Among Us or your phone";

    internal readonly List<Part> Parts = new();
    internal readonly List<Stutter> Stutters = new();       // the newest last

    internal readonly Dictionary<string, int> Causes = new();       // every stutter since it was last emptied

    private readonly int[] frames = new int[Seconds];
    private readonly float[] lengths = new float[Seconds];
    private int second;
    private readonly Stack<(Part part, long from, long inside)> running = new();

    internal Part Add(string name, bool canTurnOff)
    {
        var part = new Part { Name = name, CanTurnOff = canTurnOff };
        Parts.Add(part);
        return part;
    }

    internal void Begin(Part part) => running.Push((part, Stopwatch.GetTimestamp(), 0));

    internal void End()
    {
        if (running.Count == 0) return;
        var (part, from, inside) = running.Pop();
        long took = Stopwatch.GetTimestamp() - from;
        part.Now += took - inside;
        if (running.Count == 0) return;
        var outer = running.Pop();
        running.Push((outer.part, outer.from, outer.inside + took));
    }

    // Closes the frame that just ended.
    internal void Frame(float length, float time, bool loading, double cleaning, double compiling)
    {
        running.Clear();
        if (length is > LongFrame and < Pause)
        {
            if (Stutters.Count == MostStutters) Stutters.RemoveAt(0);
            string cause = Cause(length * 1000f, loading, cleaning, compiling);
            Stutters.Add(new Stutter(time, length * 1000f, cause));
            Causes[cause] = Causes.GetValueOrDefault(cause) + 1;
        }
        if (length < LongFrame)         // stutters have their own list; these numbers are about every other frame
        {
            if (lengths[second] >= 1f)
            {
                second = (second + 1) % Seconds;
                frames[second] = 0;
                lengths[second] = 0;
                foreach (Part part in Parts) part.Each[second] = 0;
            }
            frames[second]++;
            lengths[second] += length;
            foreach (Part part in Parts) part.Each[second] += part.Now;
        }
        foreach (Part part in Parts) part.Now = 0;
    }

    private string Cause(double took, bool loading, double cleaning, double compiling)
    {
        if (loading) return Loading;
        if (cleaning > took * 0.4) return "cleaning up memory";
        if (compiling > took * 0.4) return "something was used for the first time";
        Part most = Parts.OrderByDescending(p => p.Now).FirstOrDefault();
        return most != null && Milliseconds(most.Now) > took * 0.3 ? most.Name : Unknown;
    }

    // The part that took the most of the frame that just ended. Ask before Frame().
    internal string Heaviest()
    {
        Part most = Parts.OrderByDescending(p => p.Now).FirstOrDefault();
        return most == null || Milliseconds(most.Now) < 1 ? "nothing of Hydralum's" : $"{most.Name} {Milliseconds(most.Now):0} ms";
    }

    internal void Clear()
    {
        Array.Clear(frames, 0, Seconds);
        Array.Clear(lengths, 0, Seconds);
        foreach (Part part in Parts) { Array.Clear(part.Each, 0, Seconds); part.Now = 0; }
        Stutters.Clear();
    }

    private static double Milliseconds(double ticks) => ticks * 1000.0 / Stopwatch.Frequency;

    private int Frames => frames.Sum();
    internal float Fps => lengths.Sum() > 0f ? Frames / lengths.Sum() : 0f;
    internal double PerFrame(Part part) => Frames > 0 ? Milliseconds(part.Each.Sum()) / Frames : 0;

    // ---- in words --------------------------------------------------------------------------------------------

    // `possible`: how fast it could go with Unlock FPS, 0 when that's on already.
    internal string Verdict(bool measuring, float limit, int ping, float time, float possible = 0)
    {
        float fps = Fps;
        if (fps <= 0f) return "Nothing to go on yet.";
        var lines = new List<string>();
        double frame = 1000.0 / fps, ours = Parts.Sum(PerFrame);
        bool slow = fps < limit * 0.9f;

        if (!slow && possible > limit + 5f) lines.Add($"Among Us only allows {limit:0} FPS by itself. Turn on Unlock FPS in Settings > Config to get up to {possible:0}.");
        else if (!slow) lines.Add($"The game runs as fast as it's allowed to ({limit:0} FPS).");
        else if (!measuring) lines.Add("The game is slower than it could be. Turn on Find Lag to see why.");

        if (measuring)
        {
            var heavy = Parts.Where(p => p.CanTurnOff && PerFrame(p) >= Math.Max(1.0, frame * 0.06)).OrderByDescending(PerFrame).Take(3).ToList();
            foreach (Part part in heavy) lines.Add($"{part.Name} takes {PerFrame(part):0.0} ms of every {frame:0} ms. Turn it off for more FPS.");
            if (slow && ours < frame * 0.3) lines.Add("Most of it is Among Us itself. Try a lower Resolution in Settings > Config.");
            else if (slow && heavy.Count == 0) lines.Add($"Hydralum takes {ours:0.0} ms of every {frame:0} ms, spread over many small things.");
        }

        var recent = Stutters.Where(s => time - s.At < 60f && s.Cause != Loading).ToList();
        if (recent.Count >= 2)
        {
            var most = recent.GroupBy(s => s.Cause).OrderByDescending(g => g.Count()).First();
            lines.Add($"{recent.Count} stutters in the last minute, mostly from {most.Key}.");
        }
        if (ping >= 200) lines.Add($"Your ping is high ({ping} ms). That makes other players jump around, not your FPS drop.");
        return string.Join("\n", lines);
    }

    internal string Speed(float limit, int ping)
        => $"{Fps:0} FPS (limit {limit:0}){(ping > 0 ? $", ping {ping} ms" : "")}";

    internal string Uses()
    {
        if (Frames == 0) return "Nothing yet.";
        var most = Parts.Select(p => (p.Name, took: PerFrame(p))).Where(p => p.took >= 0.05).OrderByDescending(p => p.took).Take(8).ToList();
        return most.Count == 0 ? "Next to nothing." : string.Join("\n", most.Select(p => $"{p.Name}: {p.took:0.0} ms"));
    }

    internal string StutterList(float time)
        => Stutters.Count == 0 ? "None." : string.Join("\n", Enumerable.Reverse(Stutters).Select(s => $"{s.Milliseconds:0} ms, {Ago(time - s.At)} ago: {s.Cause}"));

    private static string Ago(float seconds) => seconds < 60f ? $"{Math.Max(0, seconds):0} s" : $"{seconds / 60f:0} min";
}
