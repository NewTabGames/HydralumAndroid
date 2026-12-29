// Host > Lobby Settings: every lobby setting, with no limits on the numbers. The settings, the edits waiting for Apply
// and the saved files are Malum's own (its Host Lobby Settings window); this is only another way to show them.

using System;
using System.IO;
using UnityEngine;
using Cheats = MalumMenu.CheatToggles;
using Lobby = MalumMenu.HostSettingsUI;
using Malum = MalumMenu.Utils;

namespace HydralumMobile;

internal static class LobbySettingsPages
{
    internal static Page Make() => new("Lobby Settings", Settings, State) { Tick = Reread };

    private static bool CanApply => Malum.isHost || Malum.isFreePlay;
    private static int Changes => Lobby._pendingNumbers.Count + Lobby._pendingBools.Count;

    // Changes when there are other rows to show (joined, left, or a different game mode).
    private static string State() => $"{Lobby._hasOptions} {CanApply} {Lobby._rows.Count} {(Lobby._rows.Count > 0 ? Lobby._rows[^1].Key : "")}";

    // Malum's window did this while it was drawn.
    private static void Reread()
    {
        if (Time.unscaledTime >= Lobby._nextRefresh) Lobby.Refresh();
    }

    private static void SayResult() => MenuPlugin.Window.Say(PlayerTools.Plain(Lobby._status));

    private static readonly Page RolesPage = new("Role Settings", p => AddRows(p, roles: true), State) { Tick = Reread, Searchable = true };

    private static void Settings(PageBuilder p)
    {
        if (Lobby._rows.Count == 0) Lobby.Refresh();
        if (!Lobby._hasOptions) { p.Info("Join or host a lobby to see its settings."); return; }

        p.HostOnly = true;
        p.Info(CanApply ? "You need to be the host for these. Changes marked * are sent when you press Apply." : "You must be the host to change lobby settings.");
        p.Switch("No Options Limits", () => Cheats.noOptionsLimits, v => Cheats.noOptionsLimits = v, "Needed for odd values.");
        AddApply(p);
        p.HostOnly = false;
        p.Link("Saved Settings", SavedPage);
        p.HostOnly = true;
        if (Lobby._hasRoles) p.Link("Role Settings", RolesPage);

        p.Heading("Game");
        AddRows(p, roles: false);
    }

    private static void AddApply(PageBuilder p)
    {
        Row row = p.Action("Apply", "Apply", () => { Lobby.Apply(CanApply); SayResult(); }).Also("Discard", () =>
        {
            Lobby._pendingNumbers.Clear();
            Lobby._pendingBools.Clear();
        });
        row.LiveLabel = () => Changes == 0 ? "No changes" : Changes == 1 ? "1 change" : $"{Changes} changes";
    }

    private static void AddRows(PageBuilder p, bool roles)
    {
        p.HostOnly = true;
        if (roles) AddApply(p);
        foreach (Lobby.Row row in Lobby._rows)
            if (row.RoleSection == roles) AddRow(p, row);
        AddApply(p);
    }

    // The list is read again every few seconds, so a row looks its setting up by name each time.
    private static void AddRow(PageBuilder p, Lobby.Row setting)
    {
        string key = setting.Key, name = PlayerTools.Plain(setting.Label).Trim();
        bool whole = setting.IsInt;
        Row row = setting.Kind switch
        {
            Lobby.Kind.Map => p.Link(name, MapPage, () => Lobby.MapName((int)NumberOf(key))),
            Lobby.Kind.Bool => p.Switch(name, () => BoolOf(key), v => { if (Lobby._rowsByKey.TryGetValue(key, out Lobby.Row it)) Lobby.SetBool(it, v); }),
            _ => p.Number(name, () => NumberOf(key), v => SetNumber(key, v), setting.Step, v => Lobby.Format(v, whole), setting.Min, setting.Max),
        };
        row.After = () => { Lobby.Apply(CanApply); SayResult(); };     // typed in chat, there's no Apply button to press after it
        row.LiveLabel = () => Lobby._pendingNumbers.ContainsKey(key) || Lobby._pendingBools.ContainsKey(key) ? name + " *" : name;
    }

    private static float NumberOf(string key)
        => Lobby._pendingNumbers.TryGetValue(key, out float edited) ? edited : Lobby._rowsByKey.TryGetValue(key, out Lobby.Row it) ? it.Current : 0f;

    private static bool BoolOf(string key)
        => Lobby._pendingBools.TryGetValue(key, out bool edited) ? edited : Lobby._rowsByKey.TryGetValue(key, out Lobby.Row it) && it.CurrentBool;

    private static void SetNumber(string key, float value)
    {
        if (Lobby._rowsByKey.TryGetValue(key, out Lobby.Row it)) Lobby.SetNumber(it, value);
    }

    private const string MapKey = "M:MapId";

    private static readonly Page MapPage = new("Map", p =>
    {
        foreach (int map in Lobby.MapIds)
        {
            int id = map;
            p.Option(Lobby.MapName(id), () => (int)NumberOf(MapKey) == id, () => SetNumber(MapKey, id));
        }
    });

    // ---- saved settings ---------------------------------------------------------------------------

    private static float nextLook;

    private static readonly Page SavedPage = new("Saved Settings", p =>
    {
        Lobby.RefreshPresets();
        p.Text("Name", () => Lobby._nameInput, s => Lobby._nameInput = s, 32);
        p.Action("Save These Settings", "Save", () => { Lobby.SavePreset(); Lobby.RefreshPresets(); SayResult(); }, "Includes changes you haven't applied yet.");

        p.Heading("Saved");
        if (Lobby._presets.Count == 0) { p.Info("Nothing saved yet."); return; }
        foreach (string preset in Lobby._presets)
        {
            string name = preset;
            p.Action(name, "Delete", () =>
            {
                try { File.Delete(Lobby.PresetPath(name)); } catch (Exception ex) { Platform.LogError($"Deleting {name}: {ex.Message}"); }
                Lobby.RefreshPresets();
            }).Sure().Also("Load", () => { Lobby.LoadPreset(name); SayResult(); });
        }
    }, () => string.Join("|", Lobby._presets))
    {
        Tick = () =>
        {
            Reread();
            if (Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + 2f;
            Lobby.RefreshPresets();
        }
    };
}
