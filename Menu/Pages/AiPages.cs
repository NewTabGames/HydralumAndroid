// Looks & Chat > AI: Hydra's AI tab. You type, it gives a short answer (Hydra's AiChat does the asking).

using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Ai = HydraMenu.AiChat;

namespace HydralumMobile;

internal static class AiPages
{
    private const string AiColor = "#00FFAA";

    private static string input = "";
    private static bool fromHere;       // asked in this menu, not in Hydra's own
    private static readonly Dictionary<Ai.Message, string> shown = new();

    // Answers are only picked up while the page is open, as on PC, and by Tick below.
    internal static readonly Page Tab = new("AI", Build, () => $"{Ai.Waiting} {Ai.Messages.Count} {(Ai.Messages.Count > 0 ? Ai.Messages[^1].Text : "")}")
    {
        Tick = () => { if (Ai.ApplyFinished()) fromHere = false; }
    };

    // A chat command or HUD button can ask without the page being open. The answer comes as a message then.
    internal static void Tick()
    {
        if (Ai.Waiting) GetReady();
        if (!fromHere || MenuPlugin.Window.Showing(Tab)) return;
        bool answered = Ai.ApplyFinished();
        if (!answered && Ai.Waiting) return;
        fromHere = false;
        if (answered) MenuPlugin.Window.Say("AI: " + Text(Ai.Messages[^1]));
        else if (Ai.Error.Length > 0) MenuPlugin.Window.Say(Ai.Error);
    }

    private static void Build(PageBuilder p)
    {
        p.Text("Message", () => input, s => input = s, HydraMenu.HydralumChat.MaxTextLength, null, "Ask it anything");
        p.Action("Send It", "Send", Send).From("message", s => input = s).Also("Clear", Clear);
        p.Info("").GetText = Status;
        p.Switch("Dumb AI", () => Ai.dumb, v => Ai.dumb = v, "Gives dumb answers instead.");

        p.Heading("Messages, newest first");
        if (Ai.Messages.Count == 0) p.Info("Say something.");
        else
        {
            if (Ai.Waiting) p.Info($"<color={AiColor}><b>AI</b></color>\n...").Rich = true;
            string mine = LookTools.Readable(PlayerTools.MyColorHex());
            foreach (Ai.Message m in Enumerable.Reverse(Ai.Messages))
                p.Info($"<color={(m.Mine ? mine : AiColor)}><b>{(m.Mine ? "You" : "AI")}</b></color>\n{Text(m)}").Rich = true;
        }
    }

    private static void Send()
    {
        if (input.Trim().Length == 0) { MenuPlugin.Window.Say("Type a message first."); return; }
        if (!Ai.Send(input))
        {
            MenuPlugin.Window.Say(Ai.SecondsLeft > 0 ? $"You can send again in {Ai.SecondsLeft} s." : "Wait for the answer first.");
            return;
        }
        fromHere = true;
        input = "";
        placesUntil = 0;        // the menu can have other options than for the last question
    }

    private static void Clear()
    {
        Ai.Clear();
        shown.Clear();
    }

    private const string Notes = "Check AI responses, it is not perfect.\nChats last for 12 hours.";

    private static string Status()
    {
        string left = Ai.LimitText();
        string now = Ai.Error.Length > 0 ? Ai.Error : Ai.Waiting ? "Thinking..." : Ai.SecondsLeft > 0 ? $"You can send again in {Ai.SecondsLeft} s." : "";
        string count = input.Length > 0 ? $"{input.Length}/{HydraMenu.HydralumChat.MaxTextLength} characters" : "";
        string line = string.Join("  ", new[] { now, count, left }.Where(t => t.Length > 0));
        return line.Length == 0 ? Notes : line + "\n" + Notes;
    }

    private static string Text(Ai.Message m)
    {
        if (m.Mine) return PlayerTools.Plain(m.Text);
        if (!shown.TryGetValue(m, out string text))
        {
            if (shown.Count > 200) shown.Clear();
            if (looking) return m.Text;
            shown[m] = text = AiPlaces.Here(PlayerTools.Plain(m.Text), Places);
        }
        return text;
    }

    // Going through every page is slow, so it's done a bit at a time while the AI thinks, and kept until the pages can have
    // other options. This page is one of them too.
    private static List<(string, string)> places, found;
    private static IEnumerator<(string, string)> search;
    private static (int, bool, bool, bool) placesAt, searchAt;
    private static float placesUntil;
    private static bool looking;

    private static (int, bool, bool, bool) Now
        => (Commands.TabsShown, ShipStatus.Instance != null, LobbyBehaviour.Instance != null, AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost);

    private static bool Known => places != null && placesAt == Now && Time.unscaledTime < placesUntil;

    private static readonly System.Diagnostics.Stopwatch watch = new();

    internal static double AtOnce = 2.0;       // milliseconds a frame

    private static void GetReady()
    {
        if (Known) return;
        try { Look(AtOnce); }
        catch (System.Exception ex)
        {
            // An answer still finds its places then, by looking again
            search = null;
            Platform.LogInfo($"AI: going through the menu: {ex.Message}");
        }
    }

    // `most`: in milliseconds.
    private static void Look(double most)
    {
        if (search == null || searchAt != Now)
        {
            searchAt = Now;
            found = new List<(string, string)>();
            search = Commands.Everything().Where(f => !f.Other).Select(f => (f.Key, f.Label)).GetEnumerator();
        }
        watch.Restart();
        looking = true;
        try
        {
            while (search.MoveNext())
            {
                found.Add(search.Current);
                if (watch.Elapsed.TotalMilliseconds >= most) return;
            }
        }
        finally { looking = false; }
        (places, placesAt, placesUntil, search) = (found, searchAt, Time.unscaledTime + 300f, null);
    }

    private static List<(string, string)> Places()
    {
        if (Known) return places;
        try { Look(double.MaxValue); }
        catch (System.InvalidOperationException) { search = null; Look(double.MaxValue); }      // something changed since it began
        return places;
    }
}
