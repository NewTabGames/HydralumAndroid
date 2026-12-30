// Chat commands for anything in the menu. A command remembers where its option is (category, tab, heading, name), looks
// it up there each time it's typed, and uses it the way a tap would.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace HydralumMobile;

internal sealed class Feature
{
    internal string Key, Label, Group;
    internal Row Row;
    internal bool Other;        // an action's second button

    internal bool OnPlayer => Key.StartsWith(Commands.Player + Commands.Then, StringComparison.Ordinal);
}

internal static class Commands
{
    internal const string Player = "Player", Then = " > ";
    private const int Deepest = 3;

    // The ones everybody starts with. They can be changed and removed like any other.
    internal const string ReadyMade =
        "lv=player level=Player > More > Host Only > Look > Give That Level\n" +
        "color=player color=Player > More > Host Only > Look > Give That Color\n" +
        "tp=player=Player > Actions > Teleport to Them\n" +
        "bring=player=Player > More > Teleport Them > To You\n" +
        "kill=player=Player > Actions > Murder\n" +
        "kick=player=Player > Actions > Kick Player\n" +
        "noclip=on/off=Self > Movement > Moving > NoClip\n" +
        "speed=number=Self > Movement > Speed\n" +
        "tasks==Self > Tasks > Complete All Tasks";

    internal static List<Category> Categories = new();      // the menu's own, set by the window
    internal static Page Tab;                               // the Commands tab, which has nothing to make a command for

    private static List<Command> all;
    internal static List<Command> All => all ??= CommandText.Load(Platform.Commands);

    internal static void Save() => Platform.Commands = CommandText.Save(All);

    internal static void ReadAgain() => all = null;         // the settings file was changed by hand

    internal static Command Named(string name) => All.Find(c => c.Name == name);

    internal static void Restore()
    {
        foreach (Command c in CommandText.Load(ReadyMade)) if (Named(c.Name) == null) All.Add(c);
        Save();
    }

    // ---- finding options -------------------------------------------------------------------------------------

    private static string PathOf(Category c, Page tab) => c.Name + Then + tab.Title;

    internal static IEnumerable<Feature> In(Category c, Page tab) => tab == Tab ? Enumerable.Empty<Feature>() : Within(tab, PathOf(c, tab), "", null, 0);

    // What can be done to a player, from the page a player opens. Nobody has to be here for the list.
    internal static List<Feature> OnPlayers()
    {
        PlayersPages.Listing = true;
        try { return Within(PlayersPages.ForCommand(null), Player, "", null, 0).ToList(); }
        finally { PlayersPages.Listing = false; }
    }

    internal static int TabsShown => Categories.Sum(c => c.Tabs.Count(t => t.Shown));

    internal static IEnumerable<Feature> Everything()
        => OnPlayers().Concat(Categories.SelectMany(c => c.Tabs.Where(t => t.Shown).SelectMany(t => In(c, t))));

    // Everything on a page and on the pages it opens. With `want`, only opens the pages on the way to that one.
    private static IEnumerable<Feature> Within(Page page, string path, string group, string want, int depth)
    {
        var seen = new Dictionary<string, int>();
        foreach (Row row in MenuWindow.RowsOf(page))
        {
            if (row.Kind is RowKind.Heading or RowKind.Info or RowKind.Option or RowKind.Check) continue;
            // Players, messages and saved entries come and go; there is no option there to name.
            if (row.Passing || row.Rich || (row.Mark != null && row.Kind is (RowKind.Action or RowKind.Link))) continue;

            string section = Regex.Replace(row.Section ?? "", @"\s*\(\d+\)$", "");      // "Saved Presets (3)"
            string inside = section.Length == 0 || section == page.Title ? group : group.Length == 0 ? section : group + Then + section;
            string key = path + Then + (section.Length > 0 ? section + Then : "") + (row.Id ?? row.Label);
            int times = seen[key] = seen.GetValueOrDefault(key) + 1;
            if (times > 1) key += " #" + times;

            yield return new Feature { Key = key, Label = row.Label, Group = inside, Row = row };
            if (row.OtherVerb != null) yield return new Feature { Key = $"{key}: {row.OtherVerb}", Label = $"{row.Label}: {row.OtherVerb}", Group = inside, Row = row, Other = true };
            if (row.Kind != RowKind.Link || row.Target == null || row.Target.Passing || depth >= Deepest || (want != null && !want.StartsWith(key + Then, StringComparison.Ordinal))) continue;
            foreach (Feature deeper in Within(row.Target, key, inside.Length == 0 ? row.Label : inside + Then + row.Label, want, depth + 1)) yield return deeper;
        }
    }

    internal static Feature Find(string key, PlayerControl player)
    {
        if (player != null) return Within(PlayersPages.ForCommand(player), Player, "", key, 0).FirstOrDefault(f => f.Key == key);
        foreach (Category c in Categories)
        foreach (Page tab in c.Tabs)
        {
            string path = PathOf(c, tab);
            if (!key.StartsWith(path + Then, StringComparison.Ordinal)) continue;
            try { tab.Tick?.Invoke(); } catch (Exception ex) { Platform.LogError($"Command {key}: {ex.Message}"); }     // some pages read what they show while they're open
            Feature found = Within(tab, path, "", key, 0).FirstOrDefault(f => f.Key == key);
            if (found != null) return found;
        }
        return null;
    }

    // An option as it looks without a player, to read what can be chosen for it.
    internal static Feature Sample(string key)
        => key.StartsWith(Player + Then, StringComparison.Ordinal) ? OnPlayers().FirstOrDefault(f => f.Key == key) : Find(key, null);

    internal static List<Row> Choices(Page page) => MenuWindow.RowsOf(page).Where(r => r.Kind is RowKind.Option or RowKind.Check).ToList();
    private static List<Row> Choices(Row link) => Choices(link.Target);

    // What to type after the name.
    internal static string HintOf(Feature f)
    {
        Row row = f.Row;
        string value = f.Other ? "" : row.Takes ?? row.Kind switch
        {
            RowKind.Switch => "on/off",
            RowKind.Slider or RowKind.Number => "number",
            RowKind.Text => row.Typing == Typing.Anything ? "text" : "number",
            RowKind.Link when Choices(row).Count > 0 => "choice",
            _ => "",
        };
        return (f.OnPlayer ? "player " + value : value).Trim();
    }

    // ---- typing one ------------------------------------------------------------------------------------------

    private static string waiting;

    // Runs on the next frame, outside of the game's own chat code.
    internal static void Later(string line) => waiting = line;

    internal static void Tick()
    {
        if (waiting == null) return;
        string line = waiting;
        waiting = null;
        Run(line);
    }

    internal static bool Knows(string line)
    {
        string name = CommandText.Read(line).name;
        return name == "help" || Named(name) != null;
    }

    internal static void Run(string line) => Guarded($"Command {CommandText.Read(line).name}", () => Do(line));

    // Whether the last option that was used did what it's for.
    internal static bool Worked { get; private set; }

    // Says what the answer is, unless what was used already said something itself.
    internal static void Guarded(string what, Func<string> use)
    {
        Worked = false;
        MenuWindow window = MenuPlugin.Window;
        bool said = false;
        window.Elsewhere = message => { said = true; Platform.Notify(message); };
        window.Heard = () => said = true;
        try
        {
            string answer = use();
            if (!said && !string.IsNullOrEmpty(answer)) window.Say(answer);
        }
        catch (Exception ex)
        {
            Platform.LogError($"{what}: {ex}");
            window.Say("That didn't work. The log has the details.");
        }
        finally { window.Elsewhere = null; window.Heard = null; }
        window.RefreshSoon();
    }

    private static string Do(string line)
    {
        var (name, words) = CommandText.Read(line);
        if (name.Length == 0) return "Type a command after the /.";
        Command command = Named(name);
        if (command == null)
        {
            if (name != "help") return $"There's no command /{name}. /help shows yours.";
            Show(null, "Looks & Chat", Tab.Title);
            return null;
        }

        if (!command.Key.StartsWith(Player + Then, StringComparison.Ordinal))
        {
            Feature one = Find(command.Key, null);
            return one == null ? Gone(command) : Use(one, $"Type {command.Usage}.", string.Join(" ", words), null, "");
        }

        List<PlayerControl> here = PlayerTools.All();
        if (here.Count == 0) return "Join a lobby first.";
        List<int> who = CommandText.Players(here.Select(PersonOf).ToList(), words, out int used, out string problem);
        if (problem != null) return problem;
        string value = string.Join(" ", words.Skip(used));
        return OnThese(command.Key, $"Type {command.Usage}.", who.Select(i => here[i]).ToList(), value, Gone(command));
    }

    internal static string OnThese(string key, string usage, List<PlayerControl> who, string value, string gone)
    {
        List<Feature> features = who.Select(p => Find(key, p)).ToList();
        if (features.Contains(null)) return gone;

        // For several players a switch goes the same way for all of them.
        bool? flip = null;
        if (features[0].Row.Kind == RowKind.Switch && value.Length == 0) flip = !features.All(f => f.Row.GetBool());
        string to = who.Count == 1 ? PlayerTools.Name(who[0]) : $"{who.Count} players", answer = null;
        foreach (Feature f in features) answer = Use(f, usage, value, flip, to);
        return answer;
    }

    private static void Show(Page page, string category = "Settings", string tab = "Menu")
    {
        if (Platform.Pc) MenuPlugin.Window.Open();      // that opens the PC menus, which don't have these pages
        else MenuPlugin.Window.OpenAt(page, category, tab);
    }

    private static string Gone(Command command) => $"/{command.Name} isn't available right now. Some options need a lobby, a game or a certain map.";

    private static Person PersonOf(PlayerControl p) => new() { Name = PlayerTools.Name(p), Colors = PlayerTools.ColorNames(p), Me = p.AmOwner, Host = PlayerTools.IsHost(p) };

    // `usage`: what to say when it needs a value it didn't get.
    internal static string Use(Feature f, string usage, string value, bool? flip, string to)
    {
        Row row = f.Row;
        string about = to.Length == 0 ? f.Label : $"{f.Label}, {to}", done;
        Worked = false;

        if (row.Kind is RowKind.Slider or RowKind.Number && row.Take != null)
        {
            if (value.Length == 0) return $"{about}: {row.Format(row.GetNumber())}. {usage}";
            row.Take(value);
            done = row.Format(row.GetNumber());
        }
        else switch (row.Kind)
        {
            case RowKind.Switch:
                bool? on = value.Length == 0 ? flip ?? !row.GetBool() : CommandText.OnOff(value);
                if (on == null) return usage;
                row.SetBool(on.Value);
                done = on.Value ? "on" : "off";
                break;

            case RowKind.Slider or RowKind.Number:
                if (value.Length == 0) return $"{about}: {row.Format(row.GetNumber())}. {usage}";
                if (!CommandText.Number(value, out float number)) return usage;
                row.SetNumber(Mathf.Clamp(number, row.Min, row.Max));
                done = row.Format(row.GetNumber());
                break;

            case RowKind.Text:
                if (value.Length == 0) return usage;
                if (row.Typing == Typing.Digits ? !value.All(char.IsDigit) : row.Typing == Typing.Decimals && !CommandText.Number(value, out _)) return usage;
                row.SetText(value.Length > row.MaxLength ? value.Substring(0, row.MaxLength) : value);
                done = row.GetText();
                break;

            case RowKind.Link:
                if (value.Length == 0) { Show(row.Target); return null; }
                string wrong = Choose(row.Target, value, out done);
                if (wrong != null) return wrong;
                break;

            default:
                if (!f.Other && value.Length > 0)
                {
                    if (row.TakesFrom != null)
                    {
                        string bad = Choose(row.TakesFrom, value, out _);
                        if (bad != null) return bad;
                    }
                    else row.Take?.Invoke(value);
                }
                (f.Other ? row.OtherRun : row.Run)();
                done = "done";
                break;
        }
        row.After?.Invoke();
        Worked = true;
        return $"{about}: {done}{(row.NeedsHost && !PlayerTools.AmHost ? ". This needs host." : "")}";
    }

    // Picks the option called that on the page a row opens. A player's color works where players are listed.
    private static string Choose(Page page, string value, out string chosen)
    {
        chosen = null;
        List<Row> choices = MenuWindow.RowsOf(page).Where(r => r.Kind is RowKind.Option or RowKind.Check).ToList();
        if (choices.Count == 0) return "There's nothing to choose right now.";

        // "red off" unticks red
        string[] words = value.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
        bool? tick = words.Length > 1 && choices.Any(r => r.Kind == RowKind.Check) ? CommandText.OnOff(words[^1]) : null;
        if (tick != null) value = string.Join(" ", words.Take(words.Length - 1));

        List<string> names = choices.Select(r => r.Label).ToList();
        int at = CommandText.Pick(names, value);
        if (at < 0)
        {
            List<PlayerControl> here = PlayerTools.All();
            List<int> who = CommandText.Players(here.Select(PersonOf).ToList(), value.Split((char[])null, StringSplitOptions.RemoveEmptyEntries), out _, out string problem);
            if (problem == null && who.Count == 1)
            {
                int named = names.IndexOf(PlayerTools.Name(here[who[0]]));
                if (named >= 0) at = named;
            }
        }
        if (at == CommandText.Several) return $"More than one matches \"{value}\". Type more of it.";
        if (at < 0) return $"There's no \"{value}\" to choose.";

        Row row = choices[at];
        chosen = row.Label;
        if (row.Kind == RowKind.Option) row.Run();
        else
        {
            bool on = tick ?? !row.GetBool();
            row.SetBool(on);
            chosen += on ? " on" : " off";
        }
        return null;
    }
}
