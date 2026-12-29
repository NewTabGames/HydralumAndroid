// Looks & Chat > Commands: make a chat command for any option, change its name or take it away.

using System;
using System.Collections.Generic;
using System.Linq;

namespace HydralumMobile;

internal static class CommandPages
{
    internal static Page CommandsTab() => Commands.Tab = new Page("Commands", List, () => string.Join(" ", Commands.All.Select(c => c.Usage)) + Platform.CommandsOn);

    private static string typed = "";

    private static void List(PageBuilder p)
    {
        p.Switch("Chat Commands", () => Platform.CommandsOn, v => Platform.CommandsOn = v, "Type them in the game's chat. Nobody else sees them.");
        if (Platform.CommandsOn) p.Switch("Send Unknown Commands", () => Platform.SendUnknown, v => Platform.SendUnknown = v, "For modded lobbies that have / commands of their own.");
        p.Text("Command", () => typed, v => typed = v, 120, null, "/lv red 90");
        p.Action("Run It Here", "Run", () => Commands.Later(typed));
        p.Action("New Command", "Add", () => Pick(Make));

        p.Heading("Your commands");
        foreach (Command command in Commands.All.ToList())
        {
            Command it = command;
            p.Link(it.Usage, CommandPage(it), null, it.Key);
        }
        if (Commands.All.Count == 0) p.Info("None yet.");
        p.Action("Ready-Made Commands", "Restore", Commands.Restore);
    }

    private static Page CommandPage(Command it)
    {
        string before = it.Name;        // to go back to when what's typed ends up as a name that is taken
        return new("Command", p => One(p, it, before), () => it.Key);
    }

    private static void One(PageBuilder p, Command it, string before)
    {
        if (!Commands.All.Contains(it)) return;
        p.Text("Name", () => "/" + it.Name, v => Rename(it, v, before), CommandText.LongestName + 1);
        p.Info("").GetText = () => $"{it.Usage}\n{it.Key}";
        p.Action("Feature", "Change", () => Pick(f => Give(it, f)));
        p.Action("Remove This Command", "Remove", () =>
        {
            Commands.All.Remove(it);
            Commands.Save();
            MenuPlugin.Window.Back();
        }).Sure();
    }

    // Comes with every letter that is typed.
    private static void Rename(Command it, string to, string before)
    {
        string name = CommandText.CleanName(to);
        if (name == it.Name) return;
        bool taken = name == "help" || Commands.Named(name) != null;
        if (taken) MenuPlugin.Window.Say($"/{name} is already used.");
        it.Name = name.Length == 0 || taken ? before : name;
        Commands.Save();
    }

    // ---- picking a feature -----------------------------------------------------------------------------------

    private static void Give(Command it, Feature f)
    {
        it.Key = f.Key;
        it.Hint = Commands.HintOf(f);
        Commands.Save();
    }

    private static void Make(Feature f)
    {
        var made = new Command { Name = CommandText.Suggest(f.Label, n => n == "help" || Commands.Named(n) != null) };
        Commands.All.Add(made);
        Give(made, f);
        MenuPlugin.Window.Push(CommandPage(made));
    }

    private const int MostFound = 40;

    // Also for HUD buttons. `picked` runs once the menu is back on the page this was opened from.
    internal static void Pick(Action<Feature> picked)
    {
        string looking = "";
        List<Feature> all = null;       // read once, because looking goes on with every letter
        MenuPlugin.Window.Push(new Page("Pick a Feature", p =>
        {
            p.Text("Find", () => looking, v => looking = v.Trim(), 40, null, "Tap to type");
            if (looking.Length > 0)
            {
                string[] words = looking.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                List<Feature> found = (all ??= Commands.Everything().ToList()).Where(f => words.All(w => f.Key.Contains(w, StringComparison.OrdinalIgnoreCase))).ToList();
                foreach (Feature f in found.Take(MostFound)) Offer(p, f, f.Key, picked, 1);
                if (found.Count == 0) p.Info($"Nothing found for \"{looking}\".");
                if (found.Count > MostFound) p.Info($"{found.Count - MostFound} more. Type more to narrow it down.");
                return;
            }

            p.Link("Something to a Player", Features("Player", () => Commands.OnPlayers(), picked));
            foreach (Category c in Commands.Categories)
            {
                Category of = c;
                p.Heading(of.Name);
                foreach (Page tab in of.Tabs.Where(t => t.Shown && t != Commands.Tab))
                {
                    Page on = tab;
                    p.Link(on.Title, Features(on.Title, () => Commands.In(of, on), picked));
                }
            }
        }, () => looking));
    }

    private static Page Features(string title, Func<IEnumerable<Feature>> all, Action<Feature> picked) => new(title, p =>
    {
        string group = "";
        bool any = false;
        foreach (Feature f in all())
        {
            any = true;
            if (f.Group != group) p.Heading(group = f.Group);
            Offer(p, f, null, picked, 2);
        }
        if (!any) p.Info("Nothing to pick here right now. Some options need a lobby or a game.");
    });

    private static void Offer(PageBuilder p, Feature f, string note, Action<Feature> picked, int back) => p.Action(f.Label, "Pick", () =>
    {
        for (int i = 0; i < back; i++) MenuPlugin.Window.Back();
        picked(f);
    }, note);
}
