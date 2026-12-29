// The words of a chat command: "/lv red 90" is the command lv, for the player who is red, with 90. Nothing in here
// touches the game.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace HydralumMobile;

// A command somebody made: its name without the slash, what to type after it, and where its feature is in the menu.
internal sealed class Command
{
    internal string Name, Hint, Key;

    internal string Usage => string.IsNullOrEmpty(Hint) ? "/" + Name : $"/{Name} {Hint}";
}

internal sealed class Person
{
    internal string Name;
    internal string[] Colors = Array.Empty<string>();
    internal bool Me, Host;
}

internal static class CommandText
{
    internal const int LongestName = 20;

    internal static bool IsCommand(string text) => text != null && text.TrimStart().StartsWith("/", StringComparison.Ordinal);

    internal static (string name, string[] words) Read(string text)
    {
        string[] all = (text ?? "").Trim().TrimStart('/').Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
        // "/ lv red" is the same as "/lv red": phone keyboards like to add spaces.
        return all.Length == 0 ? ("", all) : (CleanName(all[0]), all.Skip(1).ToArray());
    }

    // Without what can't be typed in one word, or would break the saved list.
    internal static string CleanName(string name)
    {
        var clean = new StringBuilder();
        foreach (char c in name ?? "")
            if (!char.IsWhiteSpace(c) && !char.IsControl(c) && c is not ('/' or '=' or '<' or '>' or '[' or '\\')) clean.Append(char.ToLowerInvariant(c));
        return clean.Length > LongestName ? clean.ToString(0, LongestName) : clean.ToString();
    }

    // A name to start with, made from the feature's own.
    internal static string Suggest(string label, Func<string, bool> taken)
    {
        string name = new((label ?? "").Where(c => char.IsLetterOrDigit(c) && c < 128).Select(char.ToLowerInvariant).Take(LongestName - 2).ToArray());
        if (name.Length == 0) name = "command";
        string free = name;
        for (int i = 2; taken(free); i++) free = name + i;
        return free;
    }

    // ---- saved list ------------------------------------------------------------------------------------------

    // One per line: name=what to type=where the feature is.
    internal static string Save(IEnumerable<Command> commands) => string.Join("\n", commands.Select(c => $"{c.Name}={c.Hint}={c.Key}"));

    internal static List<Command> Load(string saved)
    {
        var commands = new List<Command>();
        foreach (string line in (saved ?? "").Split('\n'))
        {
            string[] parts = line.Trim('\r').Split(new[] { '=' }, 3);
            if (parts.Length < 3 || parts[2].Length == 0) continue;
            string name = CleanName(parts[0]);
            if (name.Length > 0 && commands.All(c => c.Name != name)) commands.Add(new Command { Name = name, Hint = parts[1].Trim(), Key = parts[2] });
        }
        return commands;
    }

    // ---- values ----------------------------------------------------------------------------------------------

    internal static bool? OnOff(string word) => (word ?? "").Trim().ToLowerInvariant() switch
    {
        "on" or "true" or "yes" or "1" => true,
        "off" or "false" or "no" or "0" => false,
        _ => null,
    };

    internal static bool Number(string text, out float number)
    {
        text = (text ?? "").Trim().TrimEnd('%', 's', 'x', 'S', 'X').TrimEnd().Replace(',', '.');
        return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && !float.IsNaN(number) && !float.IsInfinity(number);
    }

    private static string Plain(string text) => new((text ?? "").Where(c => !char.IsWhiteSpace(c)).Select(char.ToLowerInvariant).ToArray());

    internal const int None = -1, Several = -2;

    // Which of these is meant: the whole name first, then how it starts, then a part of it.
    internal static int Pick(IReadOnlyList<string> names, string wanted)
    {
        string want = Plain(wanted);
        if (want.Length == 0) return None;
        List<string> all = names.Select(Plain).ToList();
        int whole = all.IndexOf(want);
        if (whole >= 0) return whole;
        int start = Only(all, n => n.StartsWith(want, StringComparison.Ordinal));
        return start != None ? start : Only(all, n => n.Contains(want, StringComparison.Ordinal));
    }

    private static int Only(List<string> all, Predicate<string> fits)
    {
        int first = all.FindIndex(fits);
        return first < 0 ? None : all.FindLastIndex(fits) == first ? first : Several;
    }

    // ---- players ---------------------------------------------------------------------------------------------

    // Who the first words mean, as places in the list. `used` is how many of the words that took. When it's nobody,
    // `problem` says why.
    internal static List<int> Players(IReadOnlyList<Person> people, string[] words, out int used, out string problem)
    {
        used = 0;
        problem = null;
        if (words.Length == 0) { problem = "Say who, like red, a name, me, host or all."; return new List<int>(); }

        used = 1;
        switch (words[0].ToLowerInvariant())
        {
            case "me":
                List<int> me = Where(people, p => p.Me);
                if (me.Count == 0) problem = "You're not in the lobby yet.";
                return me;
            case "host":
                List<int> host = Where(people, p => p.Host);
                if (host.Count == 0) problem = "The host isn't here.";
                return host;
            case "all" or "everyone":
                List<int> others = Where(people, p => !p.Me);
                if (others.Count == 0) problem = "No one else is here.";
                return others;
        }

        // Names can have spaces, so the most words that fit count. A color comes before a name that is the same.
        for (int n = words.Length; n > 0; n--)
        {
            string want = Plain(string.Concat(words.Take(n)));
            List<int> found = Where(people, p => p.Colors.Any(c => Plain(c) == want));
            if (found.Count == 0) found = Where(people, p => Plain(p.Name) == want);
            if (found.Count > 0) return One(found, n, words, ref used, ref problem);
        }
        // Then the start of either, then any part of a name.
        for (int n = words.Length; n > 0; n--)
        {
            string want = Plain(string.Concat(words.Take(n)));
            List<int> found = Where(people, p => Plain(p.Name).StartsWith(want, StringComparison.Ordinal) || p.Colors.Any(c => Plain(c).StartsWith(want, StringComparison.Ordinal)));
            if (found.Count == 0 && want.Length > 1) found = Where(people, p => Plain(p.Name).Contains(want, StringComparison.Ordinal));
            if (found.Count > 0) return One(found, n, words, ref used, ref problem);
        }
        problem = $"No player matches \"{words[0]}\".";
        return new List<int>();
    }

    private static List<int> Where(IReadOnlyList<Person> people, Func<Person, bool> fits) => Enumerable.Range(0, people.Count).Where(i => fits(people[i])).ToList();

    private static List<int> One(List<int> found, int count, string[] words, ref int used, ref string problem)
    {
        used = count;
        if (found.Count == 1) return found;
        problem = $"{found.Count} players match \"{string.Join(" ", words.Take(count))}\". Type more of the name.";
        return new List<int>();
    }
}
