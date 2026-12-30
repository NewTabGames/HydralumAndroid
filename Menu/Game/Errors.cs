// The errors of this session, and the crashes the Hydralum app saved, for Settings > Errors.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Logging;
using UnityEngine;

namespace HydralumMobile;

internal static class Errors
{
    internal sealed class Entry
    {
        internal string Source, Text, First, Place;
        internal int Count;
        internal DateTime Began, Last;
        internal bool Ours;
    }

    internal sealed class Crash
    {
        internal string Path, What, When;
    }

    private const int Most = 60;
    private static readonly List<Entry> entries = new();        // newest last
    private static readonly object gate = new();
    private static List<Crash> crashes;

    // Goes up with every error, so the page knows when to redraw.
    internal static int Version { get; private set; }

    internal static void Start() => BepInEx.Logging.Logger.Listeners.Add(new Listener());

    // Unity logs from any thread, so nothing here touches the game.
    private sealed class Listener : ILogListener
    {
        public LogLevel LogLevelFilter => LogLevel.Error | LogLevel.Fatal;
        public void LogEvent(object sender, LogEventArgs e)
        {
            if ((e.Level & LogLevelFilter) == 0) return;
            string source = e.Source?.SourceName ?? "";
            if (source != "Unity" || !UnityErrors.Installed) Add(source, e.Data?.ToString() ?? "");
            Flush();
        }
        public void Dispose() { }
    }

    // The log is written every 2 seconds, which is too late for what came right before a crash.
    private static long flushed;

    private static void Flush()
    {
        long now = Environment.TickCount64;
        if (now - flushed < 500) return;
        flushed = now;
        try { foreach (ILogListener one in BepInEx.Logging.Logger.Listeners) if (one is DiskLogListener disk) disk.LogWriter?.Flush(); }
        catch { }       // it closes with the game
    }

    internal static void Add(string source, string text)
    {
        if (text.StartsWith("Unable to find method", StringComparison.Ordinal)) return;      // a hundred at every start
        text = text.Trim();
        if (text.Length > 3000) text = text.Substring(0, 3000) + "...";
        lock (gate)
        {
            Version++;
            int at = entries.FindIndex(e => e.Text == text && e.Source == source);
            Entry entry = at >= 0 ? entries[at] : new Entry
            {
                Source = source, Text = text, First = FirstLine(text), Began = DateTime.Now, Place = SessionLog.Place,
                Ours = source != "Unity" || text.Contains("HydralumMobile") || text.Contains("HydraMenu") || text.Contains("MalumMenu"),
            };
            if (at >= 0) entries.RemoveAt(at);
            entry.Count++;
            entry.Last = DateTime.Now;
            entries.Add(entry);
            if (entries.Count <= Most) return;
            int oldest = entries.FindIndex(e => !e.Ours);
            entries.RemoveAt(oldest >= 0 ? oldest : 0);
        }
    }

    private static string FirstLine(string text)
    {
        int end = text.IndexOf('\n');
        string first = (end < 0 ? text : text.Substring(0, end)).Trim();
        return first.Length > 160 ? first.Substring(0, 160) + "..." : first;
    }

    // Newest first
    internal static List<Entry> Of(bool ours)
    {
        lock (gate) return entries.Where(e => e.Ours == ours).Reverse().ToList();
    }

    internal static void Clear()
    {
        lock (gate) { entries.Clear(); Version++; }
    }

    // ---- crashes ---------------------------------------------------------------------------------------------

    // The app saves them next to the game's folder when it's opened again after one, so there are no new ones while playing.
    internal static List<Crash> Crashes
    {
        get
        {
            if (crashes != null) return crashes;
            crashes = new List<Crash>();
            try
            {
                string folder = Path.GetFullPath(Path.Combine(Paths.BepInExRootPath, "..", ".."));
                foreach (string file in Directory.GetFiles(folder, "*.txt"))
                {
                    Match name = Regex.Match(Path.GetFileName(file), @"^(?:exit_info|java_crash)_(\d{10,14})\.txt$");
                    if (!name.Success) continue;
                    DateTime at = DateTimeOffset.FromUnixTimeMilliseconds(long.Parse(name.Groups[1].Value)).LocalDateTime;
                    Match what = Regex.Match(Read(file, 1000), @"^What happened: (.+)$", RegexOptions.Multiline);
                    crashes.Add(new Crash { Path = file, When = at.ToString("MMM d, h:mm tt", CultureInfo.InvariantCulture), What = what.Success ? what.Groups[1].Value.Trim() : "The game crashed." });
                }
                crashes = crashes.OrderByDescending(c => long.Parse(Regex.Match(c.Path, @"_(\d+)\.txt$").Groups[1].Value)).ToList();
            }
            catch (Exception ex) { Platform.LogError($"Saved crashes: {ex.Message}"); }
            return crashes;
        }
    }

    internal static void DeleteCrashes()
    {
        foreach (Crash crash in Crashes)
            try { File.Delete(crash.Path); }
            catch (Exception ex) { Platform.LogError($"Deleting {Path.GetFileName(crash.Path)}: {ex.Message}"); }
        crashes = null;
        Version++;
    }

    // ---- to copy ---------------------------------------------------------------------------------------------

    // The clipboard takes about 1 MB, and what matters is at the start of a crash file.
    private const int MostOfCrash = 60000;

    private static string Read(string file, int most)
    {
        using var reader = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
        var buffer = new char[most];
        return new string(buffer, 0, reader.ReadBlock(buffer, 0, most));
    }

    internal static string ReportOf(Crash crash)
    {
        try { return Hide(Read(crash.Path, MostOfCrash)); }
        catch (Exception ex) { return $"{crash.When}: {crash.What} ({ex.Message})"; }
    }

    internal static string Report()
    {
        var text = new StringBuilder();
        text.Append($"Hydralum Android {HydralumAndroidBrand.Version}, Among Us {Application.version}\n");
        text.Append($"{SystemInfo.deviceModel}, {SystemInfo.operatingSystem}, {SystemInfo.systemMemorySize} MB memory\n");
        text.Append($"Now {SessionLog.Place}\nTurned on:\n{SessionLog.Options()}\n");
        foreach (bool ours in new[] { true, false })
        {
            List<Entry> list = Of(ours);
            text.Append($"\n===== Errors from {(ours ? "Hydralum" : "the game")}: {list.Count} =====\n");
            foreach (Entry e in list) text.Append($"[{e.Began:HH:mm:ss}{(e.Count > 1 ? $" to {e.Last:HH:mm:ss}, {e.Count}x" : "")}, {e.Place}] {e.Source}: {e.Text}\n");
        }
        text.Append($"\n===== Lag =====\n{SessionLog.Lagged()}\n");
        text.Append(SignInLog());
        text.Append($"\n===== Crashes: {Crashes.Count} =====\n");
        foreach (Crash crash in Crashes) text.Append($"{crash.When}: {crash.What}\n");
        if (Crashes.Count > 0) text.Append("\n===== The newest crash =====\n").Append(ReportOf(Crashes[0]));
        return Hide(text.ToString());
    }

    // The app writes it (MicroG.java), next to the sign-in: when it was renewed, or why it wasn't.
    private static string SignInLog()
    {
        try
        {
            string account = Environment.GetEnvironmentVariable("HYDRALUM_ACCOUNT");
            if (string.IsNullOrEmpty(account)) return "";
            string file = Path.Combine(Path.GetDirectoryName(account), "hydralum-sign-in-log.txt");
            return File.Exists(file) ? $"\n===== Sign-in =====\n{Read(file, 20000)}" : "";
        }
        catch (Exception ex) { return $"\n===== Sign-in =====\n{ex.Message}\n"; }
    }

    // A sign-in must never end up in something people send around.
    private static string Hide(string text) => Regex.Replace(text, @"eyJ[A-Za-z0-9_\-]{5,}(?:\.[A-Za-z0-9_\-]*)*", "(sign-in hidden)");
}
