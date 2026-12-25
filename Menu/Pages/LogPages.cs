// The live logs: Malum's Console and RPC Console (Settings > Console) and its Chat Log (Looks & Chat > Chat Log).

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Cheats = MalumMenu.CheatToggles;
using EventLog = MalumMenu.ConsoleUI;
using Recorder = MalumMenu.ChatLogRecorder;
using RpcLog = MalumMenu.DebugUI;

namespace HydralumMobile;

internal static class LogPages
{
    private const int Lines = 60;

    internal static Page ConsoleTab() => new("Console", Console);
    internal static Page ChatLogTab() => new("Chat Log", ChatLog, ChatState);

    // ---- Console ----------------------------------------------------------------------------------

    private static readonly Page EventPage = LogPage("Event Log", EventLog._logEntries, EventLog._logLock);
    private static readonly Page RpcPage = LogPage("RPC Log", RpcLog._logEntries, RpcLog._logLock);

    // Newest first. Redrawn at most once a second, since RPCs can arrive by the dozen.
    private static Page LogPage(string title, List<string> entries, object gate)
    {
        bool paused = false;
        string state = "";
        float next = 0;
        return new Page(title, p =>
        {
            string[] shown;
            int count;
            lock (gate)
            {
                count = entries.Count;
                shown = entries.Skip(Math.Max(0, count - Lines)).Reverse().ToArray();
            }

            p.Switch("Pause", () => paused, v => paused = v, "Stops the list from moving while you read. It keeps recording.");
            p.Action("Whole Log", "Clear", () => { lock (gate) entries.Clear(); next = 0; }).Also("Copy", () =>
            {
                string all;
                lock (gate) all = string.Join("\n", entries);
                Copy(all, "Copied.");
            });
            p.Heading(count > Lines ? $"Newest {Lines} of {count}" : $"Newest first ({count})");
            if (count == 0) p.Info("Nothing yet. Choose what gets logged on the page before this one.");
            else p.Info(string.Join("\n", shown)).Rich = true;
        }, () =>
        {
            if (!paused && Time.unscaledTime >= next)
            {
                next = Time.unscaledTime + 1f;
                lock (gate) state = $"{entries.Count} {(entries.Count > 0 ? entries[^1] : "")}";
            }
            return state;
        });
    }

    internal static void Copy(string text, string message)
    {
        GUIUtility.systemCopyBuffer = text;
        MenuPlugin.Window.Say(message);
    }

    private static void Console(PageBuilder p)
    {
        p.Link("Event Log", EventPage, () => $"{EventLog._logEntries.Count}");
        p.Link("RPC Log", RpcPage, () => $"{RpcLog._logEntries.Count}");

        p.Heading("Log players");
        p.Switch("Log Deaths", () => Cheats.logDeaths, v => Cheats.logDeaths = v);
        p.Switch("Log Shapeshifts", () => Cheats.logShapeshifts, v => Cheats.logShapeshifts = v);
        p.Switch("Log Vents", () => Cheats.logVents, v => Cheats.logVents = v);
        p.Switch("Log Tasks", () => Cheats.logTasks, v => Cheats.logTasks = v);
        p.Switch("Log Joins", () => Cheats.logJoins, v => Cheats.logJoins = v);
        p.Switch("Log Disconnects", () => Cheats.logDisconnects, v => Cheats.logDisconnects = v);
        p.Switch("Log Guardian Protect", () => Cheats.logGuardianProtect, v => Cheats.logGuardianProtect = v);

        p.Heading("Log meetings");
        p.Switch("Log Meetings", () => Cheats.logMeetings, v => Cheats.logMeetings = v);
        p.Switch("Log Votes", () => Cheats.logVotes, v => Cheats.logVotes = v);
        p.Switch("Log Votekicks", () => Cheats.logVotekicks, v => Cheats.logVotekicks = v);
        p.Switch("Log Judge Verdict", () => Cheats.logVerdict, v => Cheats.logVerdict = v);

        p.Heading("Log the game");
        p.Switch("Log Game State", () => Cheats.logGameState, v => Cheats.logGameState = v);
        p.Switch("Log Sabotages", () => Cheats.logSabotages, v => Cheats.logSabotages = v);
        p.Switch("Log Chat", () => Cheats.logChat, v => Cheats.logChat = v);

        p.Heading("Log RPCs");
        p.Switch("Log Incoming RPCs", () => Cheats.logIncomingRpcs, v => Cheats.logIncomingRpcs = v);
        p.Switch("Log Outgoing RPCs", () => Cheats.logOutgoingRpcs, v => Cheats.logOutgoingRpcs = v);
    }

    // ---- Chat Log ---------------------------------------------------------------------------------

    private static string ChatState()
        => $"{Recorder.Count} {Cheats.recordChat} {Cheats.logIncludeTimestamp}{Cheats.logIncludeColor}{Cheats.logIncludeDeadTag}{Cheats.logIncludeRole}{Cheats.logIncludeLevel}{Cheats.logIncludePlatform}{Cheats.logIncludeFriendCode}{Cheats.logIncludeTasks}{Cheats.logIncludeVotekick}";

    private static void ChatLog(PageBuilder p)
    {
        p.Switch("Record Chat", () => Cheats.recordChat, v => Cheats.recordChat = v);
        p.Action("Recorded Chat", "Clear", () => { Recorder.Clear(); MenuPlugin.Window.Say("Log cleared."); }).Also("Export", () =>
        {
            string path = Recorder.ExportToFile();
            MenuPlugin.Window.Say(path != null ? $"Saved {Path.GetFileName(path)}" : "Nothing to export.");
        });
        p.Action("Saved Chat Logs", "Open", Recorder.OpenFolder);

        p.Heading("Include in the log");
        p.Switch("Timestamp", () => Cheats.logIncludeTimestamp, v => Cheats.logIncludeTimestamp = v);
        p.Switch("Name Color", () => Cheats.logIncludeColor, v => Cheats.logIncludeColor = v);
        p.Switch("Dead Tag", () => Cheats.logIncludeDeadTag, v => Cheats.logIncludeDeadTag = v);
        p.Switch("Role", () => Cheats.logIncludeRole, v => Cheats.logIncludeRole = v);
        p.Switch("Level", () => Cheats.logIncludeLevel, v => Cheats.logIncludeLevel = v);
        p.Switch("Platform", () => Cheats.logIncludePlatform, v => Cheats.logIncludePlatform = v);
        p.Switch("Friend Code", () => Cheats.logIncludeFriendCode, v => Cheats.logIncludeFriendCode = v);
        p.Switch("Tasks (X/Y)", () => Cheats.logIncludeTasks, v => Cheats.logIncludeTasks = v);
        p.Switch("Votekick Count", () => Cheats.logIncludeVotekick, v => Cheats.logIncludeVotekick = v);

        int count = Recorder.Count;
        p.Heading(count > Lines ? $"Newest {Lines} of {count}" : $"Newest first ({count})");
        if (count == 0) { p.Info(Cheats.recordChat ? "Recording. Messages will appear here." : "Switch on Record Chat to start."); return; }
        p.Info(string.Join("\n", Recorder.Entries.Skip(Math.Max(0, count - Lines)).Reverse().Select(e => Recorder.FormatEntry(e, true)))).Rich = true;
    }
}
