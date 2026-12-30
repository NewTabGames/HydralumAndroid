// The AI knows where things are in the two PC menus ("Malum > Self > NoClip"). This puts the place in this menu there:
// by the option's name, or by the list below when it's called something else here.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace HydralumMobile;

internal static class AiPlaces
{
    private const string Then = " > ", NotHere = "PC";
    private static readonly char[] Punctuation = " .,:;!?()\"'`*".ToCharArray();

    // PC name (after its heading or menu, when the name alone isn't enough) = where it is here. PC = phones don't have it.
    internal const string Renamed = @"
Malum > Self = Self
Malum > Themes > Main Menu = Visuals > Screen > Game > Main Menu
Malum > ESP = Visuals
Malum > Roles = Self > Abilities
Malum > Level = Settings > Config > Extra tabs > Show Level Tab
Malum > Ship = Ship
Malum > Schizo = Player > More > Fake Sabotages
Malum > Logging = Settings > Logging
Malum > Chat = Looks & Chat > Chat Settings
Malum > Outfits = Looks & Chat > Outfits
Malum > Console = Settings > Console
Malum > Scripting = PC
Malum > Host = Host
Malum > Votekick = Players > Votekick
Malum > Config = Settings > Config
Malum > Themes = Settings > Themes
Malum > Info = Settings > Info
Hydra > General = Settings > Info
Hydra > Self = Self
Hydra > Troll = Players > Everyone
Hydra > Host = Host
Hydra > Dummies = Dummies
Hydra > Roles = Self > Abilities
Hydra > Players = Players
Hydra > Visual = Visuals
Hydra > Protections = Safety > Protections
Hydra > Anticheat = Safety > Anticheat
Hydra > Blacklist = Safety > Blacklist
Hydra > Anti-Bot = Safety > Anti-Bot
Hydra > Spoofer = Settings > Spoofer
Hydra > Themes = Settings > Themes
Hydra > Config = Settings > Config
Hydra > Chat = Looks & Chat > Chat
Hydra > AI = Looks & Chat > AI
Hydra > Info = Settings > Info
Self Disco = Self > Appearance > Disco
Speed Changer = Self > Movement > Speed
Teleport = Self > Teleport
To Cursor = Self > Teleport > To Where You Tap
To Player = Self > Teleport > To a Player
Hand Animations = Self > Appearance > Hand animation
Custom Friend Code = Self > Account > Custom friend code
ESP > Players = Visuals > Players
Cooldowns = Visuals > Players > Cooldowns
World = Visuals > World
Overlay = Visuals > Screen > Overlay
Camera = Visuals > World > Camera
Tracers = Visuals > Tracers
Tracers > Crewmates = Visuals > Tracers > Lines to > Tracers: Crewmates
Tracers > Impostors = Visuals > Tracers > Lines to > Tracers: Impostors
Tracers > Ghosts = Visuals > Tracers > Lines to > Tracers: Ghosts
Tracers > Dead Bodies = Visuals > Tracers > Lines to > Tracers: Dead Bodies
Tracers > Color-based = Visuals > Tracers > Look > Player Colors
Tracers > Distance-based = Visuals > Tracers > Look > Color by Distance
Minimap = Visuals > Map > Minimap
Minimap > Crewmates = Visuals > Map > Minimap > Map: Crewmates
Minimap > Impostors = Visuals > Map > Minimap > Map: Impostors
Minimap > Ghosts = Visuals > Map > Minimap > Map: Ghosts
Minimap > Color-based = Visuals > Map > Minimap > Map: Player Colors
Radar = Visuals > Map > Radar
Bodies On Radar = Visuals > Map > Radar > Radar: Bodies
Ghosts On Radar = Visuals > Map > Radar > Radar: Ghosts
Doors On Radar = Visuals > Map > Radar > Radar: Doors
Replay Console = Visuals > Replay
Roles > Impostor = Self > Abilities > Impostor
Shapeshifter = Self > Abilities > Shapeshifter
No Ss Animation = Self > Abilities > Shapeshifter > No Shapeshift Animation
Endless Ss Duration = Self > Abilities > Shapeshifter > Endless Shapeshift
No Ss Cooldown = Self > Abilities > Shapeshifter > No Shapeshift Cooldown
Crewmate = Self > Tasks
Show Tasks Menu = Self > Tasks
Tracker = Self > Abilities > Tracker
Engineer = Self > Abilities > Engineer
Scientist = Self > Abilities > Scientist
Detective = Self > Abilities > Detective
Influencer = Self > Abilities > Influencer
Influencer > Reach = Self > Abilities > Influencer > Influencer Reach
Guardian Angel = Self > Abilities > Guardian Angel
Judge = Self > Abilities > Judge
Enable Judge Overrule = Self > Abilities > Judge > Overrule Without Tasks
Ghost = Self > Abilities > Ghost
Seeker = Self > Abilities > Seeker
Phantom = Self > Abilities > Phantom
Endless Vanish Duration = Self > Abilities > Phantom > Endless Vanish
Change Role = Self > Abilities > Change role
Apply Role = Self > Abilities > Change role
Allow Sabotaging In Vents As Impostor = Self > Abilities > Impostor > Sabotage From Vents
Animations = Ship > Ship FX
Doors Menu = Ship > Doors
Show Sabotage Menu = Ship > Sabotage > Hold a sabotage on > Open Sabotage Map
Auto-Fix Reactor/O2 = Ship > Sabotage > Stop sabotages > Auto-Fix Reactor/O2 (Last 3s)
Ship > Vents = Ship > Vents
Ship > Sabotage = Ship > Sabotage
All locations on your map = Self > Teleport > Locations
Schizo > Sabotages = Player > More > Fake Sabotages
Schizo > Doors = Player > More > Fake Sabotages > Doors
Close a specific room's doors = Player > More > Fake Sabotages > Doors
Close All Doors = Player > More > Fake Sabotages > Doors > All Doors
Lobbies = Settings > Logging > Lobby History
Logging > Players = Settings > Logging > Player Log
In This Lobby = Settings > Logging > Player Log
Enable Chat = Looks & Chat > Chat Settings > Chat features > Enable Chat (anytime)
Show Chat Log = Looks & Chat > Chat Log
Textbox = Looks & Chat > Chat Settings > Textbox
Add Timestamps to Messages = Looks & Chat > Chat Settings > Textbox > Add Timestamps
Advanced Chat Tags = Looks & Chat > Chat Settings > Chat tags
Advanced Chat Tags > Show Tasks = Looks & Chat > Chat Settings > Chat tags > Show Tasks (X/Y)
Chat Sender = Looks & Chat > Chat Settings > Chat sender
Save Current Outfit = Looks & Chat > Outfits > Save current outfit
Clone / Steal Outfit = Looks & Chat > Outfits > Clone from a player
Enable Color Sniper = Looks & Chat > Outfits > Color Sniper
Outfits > Quick Actions = Looks & Chat > Outfits > Tools
Show Wardrobe Overlay on Inventory = Looks & Chat > Outfits > Tools > Wardrobe Overlay
Wardrobe Overlay on Inventory = Looks & Chat > Outfits > Tools > Wardrobe Overlay
Saved outfit presets = Looks & Chat > Outfits > Saved Presets
Console > Console = Settings > Console > Event Log
Show Console = Settings > Console > Event Log
Console > Players = Settings > Console > Log players
Console > Meetings = Settings > Console > Log meetings
Console > Game = Settings > Console > Log the game
RPC Console = Settings > Console > RPC Log
Show RPC Console = Settings > Console > RPC Log
Enable Scripting Console = PC
Host > Lobby = Host > Game
Host Lobby Settings = Host > Lobby Settings
Show Protect Menu = Host > Protect
Role Assign = Host > Roles
Votekick & Rejoin System = Players > Votekick > Automation (patched)
Votekick All = Players > Votekick > Automation (patched) > Votekick Everyone Once
Votekick > Players = Players > Votekick > Players
Per-player votekick = Players > Votekick > Players
Options & Protections = Players > Votekick
Floating Notifications on Votekick = Players > Votekick > Votekick Notifications
Auto-Rejoin on Disconnect = Players > Votekick > Rejoin After Disconnect
Profiles = Settings > Config > Malum profile
Config File = Settings > Config
Config > Eject = Settings > Menu > Unload > Eject Everything
Create Default Profile = Settings > Config > Malum profile > Default Profile
Open Profiles Folder = Settings > Config > Malum profile > Profile Files
Reload Config = Settings > Config > Files > Reload Config File
Config > Account = Settings > Config > Account & misc
Modes = Settings > Menu
Dual Menu = PC
Streamer Mode = PC
Open on Cursor = PC
Keep Subwindows Open = PC
Auto-Close Menu on Main Menu = PC
Keybind Settings = PC
Menu Keybind = PC
Show Keybind Info = PC
Menu Opacity = Settings > Menu > This menu > Customize
Pop-up Window Scales = Settings > Menu > This menu > Menu size
Menu Font = Settings > Menu > This menu > Font
Solid Themes = Settings > Themes > Pick a color > Solid Theme
RGB Mode = Settings > Themes > Rainbow (RGB) Mode
Gradient presets = Settings > Themes > Pick a color > Gradient
Saved Themes = Settings > Themes > Saved themes
About / version = Settings > Info
Credits & Community = Settings > Info
Automatically rejoin lobby after game end = Self > General > Rejoin After Game End
Avatar Controls = Self > Appearance > Avatar
Randomize Avatar = Self > Appearance > Avatar > Random Avatar
Randomize Color = Self > Appearance > Avatar > Random Color
Restore Avatar = Self > Appearance > Avatar > Your Own Avatar
Blocked You = Self > Account > Who blocked you
Trigger All Spores = Ship > Sabotage > Hold a sabotage on > Trigger Spores
Room Lock/Block = Players > Room Lock
Host-Authoritative = Players > Everyone > Modded lobbies only
Custom Lobby Expiration timer = Players > Everyone > Modded lobbies only > Lobby Timer (seconds)
Cancel Start = Host > Game > Force Start Game
Use Flipped Skeld Map = Host > Game > Lobby rules > Flipped Skeld
Block Low Levels = Host > Game > Lobby rules > Kick Low Levels
Shapeshift Controls = Host > Shapeshift
Clear All = Host > Roles > Clear All (Random)
Spawning = Dummies > Spawn
Dummies > Movement = Dummies > Movement
Wander = Dummies > Movement > Mode
Formation = Dummies > Movement > Mode
Gather = Dummies > Movement > Gather (walk)
Movement > Pattern = Dummies > Movement > Mode
Dummies > Actions = Dummies > Actions
Buggy Dummy = Dummies > Actions > Buggy (may break the game for others)
Per-Player Actions = Players > Players
Copy Name = Player > Info
Player info = Player > Info
Per-Player Actions > Teleport = Player > Actions > Teleport to Them
Report Body = Player > Actions > Report Their Body
Teleport to Vent = Player > More > Teleport Them > Vents
Host-Only Features = Player > More > Host Only
Host-Only Features > Kill = Player > Actions > Murder
Force Meeting As = Player > More > Host Only > Meetings > Call Meeting as Them
Force All Votes To = Player > More > Host Only > Meetings > All Votes to Them
Frame Shapeshift = Player > More > Host Only > Frame > Shapeshift Them
Frame for Killing All = Player > More > Host Only > Frame > Frame for Killing Everyone
Flood Player with Tasks = Player > More > Host Only > Tasks > Give Every Task
Game Options Modifier = Player > More > Host Only > Their game options
Slow Speed = Player > More > Host Only > Their game options > Slow
Reset to Defaults = Player > More > Host Only > Their game options > Back to Normal
Set Color = Player > More > Host Only > Look > Give That Color
Set Level = Player > More > Host Only > Look > Give That Level
Multi-Target Actions = Players > Players > Select Several
Show Guardian Angel Protections = Visuals > Players > Show Protections
Use more accurate disconnection reasons = Visuals > Screen > Game > Accurate Disconnect Reasons
Block invalid game data message types = Safety > Protections > Anti Overload > Block Invalid Game Data
Block position updates from server = Safety > Protections > Block Server Position Updates
Bypass disconnection penalties = Safety > Protections > Bypass Disconnect Penalties
Bypass ratelimits for Shapeshift RPC = Safety > Protections > Bypass Shapeshift Ratelimits
Force enable DTLS to encrypt network data = Safety > Protections > Force DTLS Encryption
Protect against ReportDeadBody lobby crash exploit = Safety > Protections > Anti ReportDeadBody Crash
Protect against VotingComplete overloads = Safety > Protections > Anti Overload > Block VotingComplete Overload
Protect against host-only RPC kick exploit = Safety > Protections > Anti Kick > Block Host-Only RPC Kick
Protect against votekicks as host = Safety > Protections > Anti Kick > Block Votekicks
Use hardened packed int deserializer = Safety > Protections > Anti Overload > Hardened Int Deserializer
Enable Hydra Anticheat = Safety > Anticheat > Hydra Anticheat
When a cheater is detected = Safety > Anticheat > When a cheater is detected
Discard RPC = Safety > Anticheat > When a cheater is detected > Discard the RPC
Flag Sabotage During Meeting = Safety > Blacklist > Flag Sabotage in Meeting
Flag / Unflag players manually = Safety > Blacklist > Online
Persistent blacklist = Safety > Blacklist
Open Blacklist Folder = Safety > Blacklist > Flagged > Blacklist Files
Open Whitelist Folder = Safety > Blacklist > Whitelist > Whitelisted > Whitelist Files
Expose Bots In Lobby = Safety > Anti-Bot > Expose Bots in Chat
Recorded Players = Safety > Anti-Bot > Recorded Players
Enable Anti-Bot Tab = Safety > Anti-Bot
Version Spoofer = Settings > Spoofer > Version
Enable Version Spoofing = Settings > Spoofer > Version > Version Spoofing
Mod Registration Spoofer = Settings > Spoofer > Version > Spoof Mod Registration
Level Spoofer = Settings > Spoofer > Level
Level Spoofer > Enabled = Settings > Spoofer > Level > Level Spoofing
Type a level / Set = Settings > Spoofer > Level > Spoofed Level
Platform Spoofer = Settings > Spoofer > Platform
Enable Platform Spoofing = Settings > Spoofer > Platform > Platform Spoofing
Open Config Folder = Settings > Config > Hydra config > Config Files
Hydralum Chat = Looks & Chat > Chat
Hydralum Chat > Translate = Looks & Chat > Chat > Translate to
";

    private static Dictionary<string, string> renamed;

    // `options` is every option of the menu, only asked for when the answer names a place.
    internal static string Here(string answer, Func<IEnumerable<(string Key, string Label)>> options)
    {
        if (string.IsNullOrEmpty(answer) || !Regex.IsMatch(answer, @"\b(Malum|Hydra)\s*[>›]")) return answer;
        renamed ??= Renamed.Split('\n').Select(l => l.Trim().Split(" = ")).Where(l => l.Length == 2).ToDictionary(l => Plain(l[0]), l => l[1]);
        var all = options().Where(o => !o.Key.Contains("Game Button Text >") && !o.Key.Contains("Main Menu > Button")).ToList();

        bool elsewhere = false, onlyPc = false;
        // The last name has no end mark ("Malum > Self > NoClip lets you..."), so the longest one that's known counts.
        string text = Regex.Replace(answer, @"\b(?:Malum|Hydra)(?:\s*[>›]\s*[^>›\r\n]+)+", found =>
        {
            string[] parts = Regex.Split(found.Value, @"\s*[>›]\s*");
            string above = parts[^2], last = parts[^1];
            if (parts.Length > 2 && parts[1] == "Scripting") { onlyPc = true; return found.Value; }
            foreach (int end in Ends(last))
            {
                string name = last[..end].TrimEnd(Punctuation);
                if (name.Length == 0) continue;
                string place = Find(parts, above, name, all);
                if (place == null) continue;
                if (place == NotHere) { onlyPc = true; return found.Value; }
                return Shown(place) + last[name.Length..];
            }
            elsewhere = true;
            return found.Value;
        });
        return onlyPc ? text + " (PC only)" : elsewhere ? text + " (PC Version menu)" : text;
    }

    private static string Shown(string place) => place.StartsWith("Player > ", StringComparison.Ordinal) ? "Players > a player > " + place["Player > ".Length..] : place;

    // Where the name could end, longest first. Not before a word with a capital: "Report Body" isn't "Report".
    private static IEnumerable<int> Ends(string text)
    {
        for (int i = text.Length; i > 0; i--)
        {
            if (i == text.Length) { yield return i; continue; }
            if (char.IsLetterOrDigit(text[i]) || !char.IsLetterOrDigit(text[i - 1]) && text[i - 1] != ')') continue;
            string rest = text[i..];
            if (rest[0] == ' ' && rest.Length > 1 && (char.IsUpper(rest[1]) || char.IsDigit(rest[1]))) continue;
            yield return i;
        }
    }

    private static string Find(string[] parts, string above, string name, List<(string Key, string Label)> all)
    {
        string plain = Plain(name);
        if (plain.Length == 0) return null;
        if (renamed.TryGetValue(Plain(above + Then + name), out string place)) return place;
        if (parts.Length == 2) return null;        // a tab, and those are all in the list
        if (renamed.TryGetValue(plain, out place)) return place;

        // Several with this name: the one whose place looks most like the PC one
        var words = new HashSet<string>(parts.Take(parts.Length - 1).SelectMany(Words));
        return all.Where(o => Plain(o.Label) == plain).OrderByDescending(o => Words(o.Key).Count(words.Contains)).Select(o => o.Key).FirstOrDefault();
    }

    private static IEnumerable<string> Words(string text) => Regex.Split(text.ToLowerInvariant(), @"[^\p{L}\p{N}]+").Where(w => w.Length > 1).Distinct();
    private static string Plain(string text) => string.Join(">", text.Split(new[] { '>' }).Select(p => Regex.Replace(p.ToLowerInvariant(), @"[^\p{L}\p{N}]", "")));
}
