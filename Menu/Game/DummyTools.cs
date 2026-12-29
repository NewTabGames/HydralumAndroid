// Dummies for the touch menu: wrappers over Hydra's DummySpawner / DummyMover / DummyActions, plus the state the
// Control joystick writes. Host-only, like the PC Dummies tab.

using System.Collections.Generic;
using HydraMenu.modules.host;
using UnityEngine;
using NameText = HydraMenu.ui.NameText;

namespace HydralumMobile;

internal static class DummyTools
{
    internal static bool AmHost => AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost;
    private static void Say(string m) => MenuPlugin.Window.Say(m);

    private static bool CanUse()
    {
        if (AmHost) return true;
        Say("You must be the host of the lobby.");
        return false;
    }

    internal static int Count => DummySpawner.Count;
    internal static bool Spawning => DummySpawner.IsSpawning || DummyOutfits.Running;
    internal static string Name(PlayerControl p) => p == null || p.Data == null ? "?" : NameText.Safe(p.Data.PlayerName);

    // ---- spawning -------------------------------------------------------------------------------------

    internal static bool Discreet { get => DummySpawner.discreet; set => DummySpawner.discreet = value; }

    // Who new dummies copy: "You", "Everyone" (each dummy copies the next player), or a player's name.
    internal static string SourceName()
    {
        if (DummySpawner.spawnMix) return "Everyone";
        PlayerControl s = DummySpawner.spawnSource;
        return s == null || s.Data == null || s.Data.Disconnected ? "You" : Name(s);
    }

    internal static void SetSourceMix()
    {
        bool changed = !DummySpawner.spawnMix;
        DummySpawner.spawnMix = true;
        if (changed && DummyMover.ManagesDummyCount) DummySpawner.RespawnAll();
    }

    internal static void SetSource(PlayerControl player)   // null = you
    {
        bool changed = DummySpawner.spawnMix || DummySpawner.spawnSource != player;
        DummySpawner.spawnMix = false;
        DummySpawner.spawnSource = player;
        if (changed && DummyMover.ManagesDummyCount) DummySpawner.RespawnAll();
    }

    internal static bool IsSource(PlayerControl player) => !DummySpawner.spawnMix && DummySpawner.spawnSource == player;
    internal static List<PlayerControl> RealPlayers() => DummySpawner.RealPlayers();

    internal static void Spawn(int amount)
    {
        if (!CanUse()) return;
        if (DummyMover.ManagesDummyCount)
        {
            Say("This movement mode picks the number of dummies itself. Change it with its Count slider.");
            return;
        }
        amount = Mathf.Max(1, amount);
        if (!DummyOutfits.enabled) DummySpawner.SpawnMany(DummySpawner.SpawnSource(), amount);
        else if (DummyOutfits.Active) DummyOutfits.SpawnRandom(amount);
        else Say("Random Looks only works on copies of you. Set Copy of to You, or turn it off.");
    }

    // Each dummy gets its own color and clothes. A mode that keeps its own set of dummies gets them replaced.
    internal static bool RandomLooks
    {
        get => DummyOutfits.enabled;
        set
        {
            if (DummyOutfits.enabled == value) return;
            DummyOutfits.enabled = value;
            if (DummyOutfits.Active && DummyMover.ManagesDummyCount) DummySpawner.RespawnAll();
        }
    }

    internal static void DespawnAll() => DummySpawner.DespawnAll();

    // ---- movement -------------------------------------------------------------------------------------

    internal static DummyMover.Mode Mode => DummyMover.mode;

    internal static void SetMode(DummyMover.Mode mode)
    {
        if (mode != DummyMover.Mode.Off && !CanUse()) return;
        DummyMover.bringInHidden = mode != DummyMover.Mode.Off;
        DummyMover.mode = mode;
        if (DummyMover.ManagesDummyCount) DummySpawner.RespawnOthers();
    }

    internal static void OneShot(DummyMover.Mode mode)
    {
        if (!CanUse()) return;
        if (DummySpawner.Count == 0) { Say("Spawn some dummies first."); return; }
        DummyMover.bringInHidden = true;
        DummyMover.mode = mode;
    }

    // Modes that walk toward a player.
    internal static bool UsesTarget(DummyMover.Mode m) => m is DummyMover.Mode.Follow or DummyMover.Mode.CopyMovement
        or DummyMover.Mode.Formation or DummyMover.Mode.Pattern or DummyMover.Mode.Swarm or DummyMover.Mode.Chase or DummyMover.Mode.Gather or DummyMover.Mode.Bring;

    internal static PlayerControl Target => DummyMover.ResolveTarget();
    internal static void SetTarget(PlayerControl p) => DummyMover.target = p;   // null = you

    // ---- Control: which dummy, and the joystick ------------------------------------------------------

    internal static bool ControlActive => DummyMover.Controlling;
    internal static PlayerControl Controlled() => DummyMover.ControlledDummy();

    internal static string ControlledName()
    {
        PlayerControl d = Controlled();
        if (d == null) return "No dummies";
        string hidden = DummySpawner.IsHidden(d) ? ", hidden" : "";
        return $"Dummy {DummyMover.controlIndex + 1} of {DummySpawner.Count} ({Name(d)}{hidden})";
    }

    internal static void SetControlIndex(int index) => DummyMover.controlIndex = index;
    internal static int ControlIndex => DummyMover.controlIndex;

    // The touch joystick (Menu/Ui/ControlStick) writes the dummy's movement here each frame.
    internal static void Drive(Vector2 direction) => DummyMover.controlInput = Vector2.ClampMagnitude(direction, 1f);

    // ---- actions --------------------------------------------------------------------------------------

    internal static bool ActionsAll { get => DummyActions.all; set => DummyActions.all = value; }
    internal static void Vanish(bool vanish) => DummyActions.Vanish(vanish);
    internal static bool KillRunning => DummyActions.KillRunning;
    internal static PlayerControl KillVictim { get => DummyActions.killTarget; set => DummyActions.killTarget = value; }
    internal static void NoBodyKill() => DummyActions.Kill();
    internal static void ReportNearestBody() => DummyActions.ReportBody();
    internal static void CallMeeting() => DummyActions.CallMeeting();

    // ---- formation / pattern data --------------------------------------------------------------------

    internal static string[] Shapes => DummyShapes.ShapeNames;
    internal static string[] Patterns => DummyHands.PatternNames;
    internal static bool SupportedChar(char c) => DummyShapes.IsSupportedCharacter(c);
    internal static string CleanText(string text)
    {
        var sb = new System.Text.StringBuilder();
        foreach (char c in text ?? "") if (DummyShapes.IsSupportedCharacter(c)) sb.Append(char.ToUpperInvariant(c));
        return sb.ToString();
    }
}
