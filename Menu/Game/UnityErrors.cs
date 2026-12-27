// The game's errors, with where in the game they happened: BepInEx leaves that part out. One that comes back every
// frame is counted instead of written out each time.

using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Unity.IL2CPP.Logging;
using HarmonyLib;
using UnityEngine;

namespace HydralumMobile;

internal static class UnityErrors
{
    internal static bool Installed { get; private set; }
    private static readonly Dictionary<string, int> times = new();

    internal static void Install(Harmony harmony)
    {
        try
        {
            harmony.Patch(AccessTools.Method(typeof(IL2CPPUnityLogSource), nameof(IL2CPPUnityLogSource.UnityLogCallback)), prefix: new HarmonyMethod(typeof(UnityErrors), nameof(Before)));
            Installed = true;
        }
        catch (Exception ex) { Platform.LogError($"The game's errors are written without where they happened: {ex.Message}"); }
    }

    // Any thread. Nothing in here may write to the log, or it would come straight back.
    private static bool Before(ref string logLine, string exception, LogType type)
    {
        if (type is LogType.Log or LogType.Warning) return true;
        try
        {
            string text = WithPlace(logLine, exception);
            Errors.Add("Unity", text);
            RoundStart.Seen(text);
            int count;
            lock (times)
            {
                if (times.Count > 300) times.Clear();
                times[text] = count = times.GetValueOrDefault(text) + 1;
            }
            if (count == 1) logLine = text;
            else if (count is 10 or 100 or 1000 || count % 10000 == 0) logLine = $"{FirstLine(text)} ({count} times now)";
            else return count < 5;
        }
        catch { }
        return true;
    }

    internal static string WithPlace(string line, string trace)
    {
        line = (line ?? "").Trim();
        if (string.IsNullOrWhiteSpace(trace)) return line;
        var steps = trace.Split('\n').Select(s => s.Trim()).Where(s => s.Length > 0 && !line.Contains(s)).Take(15).Select(s => $"  at {(s.StartsWith("at ") ? s.Substring(3) : s)}");
        return string.Join("\n", new[] { line }.Concat(steps));
    }

    private static string FirstLine(string text) => text.Split('\n')[0];
}
