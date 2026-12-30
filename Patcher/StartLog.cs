using System;
using System.Globalization;
using System.IO;
using System.Runtime;
using BepInEx.Logging;

// Goes on with the app's log of this start (App/.../tools/StartLog.java) until the main menu is open: what BepInEx and the mods
// say, with the time. BepInEx's own log has no times, and after a crash its last lines are missing.
internal sealed class StartLog : ILogListener
{
    private const int MostLines = 500, MostLetters = 400;
    private readonly StreamWriter file;
    private readonly DateTimeOffset began;
    private int lines;
    private bool done;

    public LogLevel LogLevelFilter => LogLevel.Fatal | LogLevel.Error | LogLevel.Warning | LogLevel.Message | LogLevel.Info;

    private StartLog(string path, long time)
    {
        file = new StreamWriter(new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite)) { AutoFlush = true };
        began = DateTimeOffset.FromUnixTimeMilliseconds(time);
    }

    internal static void Begin(ManualLogSource log)
    {
        try
        {
            string path = Environment.GetEnvironmentVariable("HYDRALUM_START_LOG"), time = Environment.GetEnvironmentVariable("HYDRALUM_START_TIME");
            if (string.IsNullOrEmpty(path) || !long.TryParse(time, NumberStyles.None, CultureInfo.InvariantCulture, out long ms)) return;
            var listener = new StartLog(path, ms);
            listener.Write($"The mod loader is running, .NET {Environment.Version}, code compiled ahead: {(Environment.GetEnvironmentVariable("DOTNET_ReadyToRun") == "0" ? "off" : "on")}");
            Logger.Listeners.Add(listener);
        }
        catch (Exception ex) { log.LogWarning($"The start can't be logged: {ex.Message}"); }
    }

    public void LogEvent(object sender, LogEventArgs e)
    {
        // Hundreds of these, and they are harmless
        if (done || e.Level == LogLevel.Warning && e.Source.SourceName == "Il2CppInterop") return;
        string text = e.Data?.ToString() ?? "";
        Write((e.Level is LogLevel.Info or LogLevel.Message ? "" : e.Level + ": ") + $"[{e.Source.SourceName}] {text}");
        if (text == "The main menu is open") Dispose();
    }

    private void Write(string text)
    {
        lock (file)
        {
            if (done || ++lines > MostLines) return;
            if (text.Length > MostLetters) text = text.Substring(0, MostLetters) + "...";
            string time = (DateTimeOffset.UtcNow - began).TotalSeconds.ToString("0.00", CultureInfo.InvariantCulture).PadLeft(6);
            string compiled = JitInfo.GetCompilationTime().TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture);
            try { file.WriteLine($"{time} s  {text}  ({JitInfo.GetCompiledMethodCount()} methods compiled, {compiled} s)"); }
            catch (IOException) { done = true; }
        }
    }

    public void Dispose()
    {
        lock (file)
        {
            if (done) return;
            done = true;
            file.Dispose();
        }
    }
}
