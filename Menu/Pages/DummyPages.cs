// Dummies (host only): Hydra's Dummies tab. Copies of players that the host spawns, moves and acts with.
// See DummyTools for the wrappers. Dummies > Control gets an on-screen joystick (Menu/Ui/ControlStick).

using System.Collections.Generic;
using HydraMenu.modules.host;
using UnityEngine;

namespace HydralumMobile;

internal static class DummyPages
{
    private static readonly (string label, DummyMover.Mode mode)[] Modes =
    {
        ("Off", DummyMover.Mode.Off), ("Wander", DummyMover.Mode.Wander), ("Follow", DummyMover.Mode.Follow),
        ("Copy You", DummyMover.Mode.CopyMovement), ("Formation", DummyMover.Mode.Formation), ("Pattern", DummyMover.Mode.Pattern),
        ("Surround Everyone", DummyMover.Mode.SurroundAll), ("Swarm", DummyMover.Mode.Swarm), ("Chase", DummyMover.Mode.Chase),
        ("Do Tasks", DummyMover.Mode.Tasks), ("Control", DummyMover.Mode.Control),
    };

    internal static Category Make() => new("Dummies",
        new Page("Spawn", Spawn, () => $"{DummyTools.Count} {DummySpawner.spawnMix} {DummyTools.SourceName()} {DummyTools.RandomLooks}"),
        new Page("Movement", Movement, MovementState),
        new Page("Actions", Actions, () => $"{DummyActions.all} {DummyTools.Count} {PlayerTools.State()}"));

    // ---- Spawn ------------------------------------------------------------------------------------

    private static string amount = "1";

    private static readonly Page SourcePage = new("Copy of", p =>
    {
        p.Option("You", () => !DummySpawner.spawnMix && DummySpawner.spawnSource == null, () => DummyTools.SetSource(null));
        p.Option("Everyone, taking turns", () => DummySpawner.spawnMix, DummyTools.SetSourceMix);
        foreach (PlayerControl player in DummyTools.RealPlayers())
        {
            if (player.AmOwner) continue;
            PlayerControl it = player;
            p.Option(DummyTools.Name(it), () => DummyTools.IsSource(it), () => DummyTools.SetSource(it)).Mark = it.Data.Color;
        }
    }, () => $"{DummySpawner.spawnMix} {DummyTools.SourceName()} {PlayerTools.State()}");

    private static void Spawn(PageBuilder p)
    {
        p.HostPage();
        p.Info("").GetText = () => $"Dummies: {DummyTools.Count}{(DummyTools.Spawning ? "  (working...)" : "")}";
        p.Link("Copy of", SourcePage, DummyTools.SourceName);
        p.Text("Amount", () => amount, s => amount = s, 4).Typing = Typing.Digits;
        p.Action("Spawn Dummy", "Spawn", () => DummyTools.Spawn(int.TryParse(amount, out int n) ? n : 1)).From("amount", s => amount = s);
        p.Action("Despawn All", "Despawn", DummyTools.DespawnAll);
        p.Switch("Discreet Spawning", () => DummyTools.Discreet, v => DummyTools.Discreet = v, "Spawns them off the map until you move them.");
        p.Switch("Random Looks", () => DummyTools.RandomLooks, v => DummyTools.RandomLooks = v, "Copies of you, each with its own color and clothes.");
        if (DummyTools.RandomLooks) p.Slider("Wait Per Dummy", () => DummyOutfits.wearTime * 1000f, v => DummyOutfits.wearTime = Mathf.Round(v) / 1000f, 0f, 250f, 5f, v => $"{v:F0} ms", "Too low and some look the same to phone players.");
        p.Info("Over ~40 dummies they move slower and may shake on your screen, but move smoothly for everyone else.");
    }

    // ---- Movement ---------------------------------------------------------------------------------

    private static string MovementState()
    {
        DummyMover.Mode m = DummyTools.Mode;
        string extra = m == DummyMover.Mode.Formation ? DummyMover.shape.ToString() + DummyMover.textScroll : "";
        return $"{m} {extra} {DummyTools.Count} {PlayerTools.State()}";
    }

    private static readonly Page ModePage = new("Mode", p =>
    {
        foreach (var (label, mode) in Modes) { DummyMover.Mode m = mode; p.Option(label, () => DummyTools.Mode == m, () => DummyTools.SetMode(m)); }
    }, () => $"{DummyTools.Mode}");

    private static readonly Page TargetPage = new("Target", p =>
    {
        p.Option("You", () => DummyMover.target == null, () => DummyTools.SetTarget(null));
        foreach (PlayerControl player in DummyTools.RealPlayers())
        {
            if (player.AmOwner) continue;
            PlayerControl it = player;
            p.Option(DummyTools.Name(it), () => DummyMover.target == it, () => DummyTools.SetTarget(it)).Mark = it.Data.Color;
        }
    }, PlayerTools.State);

    private static void Movement(PageBuilder p)
    {
        p.HostPage();
        p.Link("Mode", ModePage, () => System.Array.Find(Modes, m => m.mode == DummyTools.Mode).label ?? DummyTools.Mode.ToString());

        p.Action("Gather (walk)", "Go", () => DummyTools.OneShot(DummyMover.Mode.Gather));
        p.Action("Bring (instant)", "Go", () => DummyTools.OneShot(DummyMover.Mode.Bring));
        p.Action("Vent", "Go", () => DummyTools.OneShot(DummyMover.Mode.VentSync));
        if (DummyMover.ErrandRunning) p.Info(DummyMover.ErrandStatus);

        DummyMover.Mode mode = DummyTools.Mode;
        if (DummyTools.UsesTarget(mode))
            p.Link("Target", TargetPage, () => { PlayerControl t = DummyTools.Target; return t == null || t.AmOwner ? "You" : DummyTools.Name(t); });

        switch (mode)
        {
            case DummyMover.Mode.Follow:
                p.Switch("Delay Follow", () => DummyMover.followLeader, v => { DummyMover.followLeader = v; DummyMover.mode = DummyMover.Mode.Follow; }, "Each dummy reacts a moment after the one ahead.");
                if (DummyMover.followLeader) p.Slider("Delay", () => DummyMover.leaderDelay, v => DummyMover.leaderDelay = v, 0.1f, 1.5f, 0.05f, v => $"{v:F2} s");
                break;
            case DummyMover.Mode.Swarm:
                p.Slider("Spread", () => DummyMover.swarmSpread, v => DummyMover.swarmSpread = v, 0.5f, 4f, 0.1f, v => $"{v:F1}");
                break;
            case DummyMover.Mode.Chase:
                p.Slider("Stop At", () => DummyMover.chaseDistance, v => DummyMover.chaseDistance = v, 0.3f, 3f, 0.1f, v => $"{v:F1}");
                break;
            case DummyMover.Mode.SurroundAll:
                p.Slider("Per Player", () => DummyMover.surroundPerPlayer, v => DummyMover.surroundPerPlayer = Mathf.RoundToInt(v), 1f, 10f, 1f, v => $"{v:F0}");
                p.Info($"{DummyMover.SurroundPlayers().Count} players, {DummyMover.SurroundPlayers().Count * DummyMover.surroundPerPlayer} dummies.");
                break;
            case DummyMover.Mode.Pattern:
                Pattern(p);
                break;
            case DummyMover.Mode.Formation:
                Formation(p);
                break;
            case DummyMover.Mode.Control:
                Control(p);
                break;
            case DummyMover.Mode.Tasks:
                if (ShipStatus.Instance == null) p.Info("No tasks in the lobby: they wander until a game starts.");
                break;
        }
    }

    private static void Control(PageBuilder p)
    {
        p.Info("Close the menu and use the joystick at the bottom-left to walk the dummy. Pick Off to stop.");
        p.Switch("All Dummies At Once", () => DummyMover.controlAll, v => DummyMover.controlAll = v);
        if (!DummyMover.controlAll) DummyPicker(p);
    }

    // A slider over the dummies, for Control and Actions (they share the index).
    private static void DummyPicker(PageBuilder p)
    {
        int count = DummyTools.Count;
        if (count <= 0) { p.Info("No dummies yet."); return; }
        if (count == 1) { p.Info(DummyTools.ControlledName()); return; }
        p.Slider("Dummy", () => DummyTools.ControlIndex, v => DummyTools.SetControlIndex(Mathf.RoundToInt(v)), 0f, count - 1, 1f, _ => DummyTools.ControlledName());
    }

    private static void Pattern(PageBuilder p)
    {
        p.Link("Pattern", new Page("Pattern", pb =>
        {
            for (int i = 0; i < DummyTools.Patterns.Length; i++) { int id = i; pb.Option(DummyTools.Patterns[i], () => DummyMover.pattern == id, () => DummyMover.pattern = id); }
        }), () => DummyTools.Patterns[Mathf.Clamp(DummyMover.pattern, 0, DummyTools.Patterns.Length - 1)]);
        p.Slider("Dummies", () => DummyMover.patternCount, v => DummyMover.patternCount = Mathf.RoundToInt(v), 1f, 20f, 1f, v => $"{v:F0}");
        p.Slider("Speed", () => DummyMover.patternSpeed, v => DummyMover.patternSpeed = v, 0.2f, 3f, 0.1f, v => $"{v:F1}");
        p.Slider("Size", () => DummyMover.patternSize, v => DummyMover.patternSize = v, 0.5f, 4f, 0.1f, v => $"{v:F1}");
        p.Switch("Cycle Patterns", () => DummyMover.patternCycle, v => DummyMover.patternCycle = v);
        if (DummyMover.patternCycle) p.Slider("Every", () => DummyMover.patternCycleSeconds, v => DummyMover.patternCycleSeconds = v, 2f, 20f, 1f, v => $"{v:F0} s");
    }

    private static readonly Page ShapePage = new("Shape", p =>
    {
        for (int i = 0; i < DummyTools.Shapes.Length; i++) { int id = i; p.Option(DummyTools.Shapes[i], () => (int)DummyMover.shape == id, () => DummyMover.shape = (DummyShapes.Shape)id); }
    }, () => $"{DummyMover.shape}");

    private static void Formation(PageBuilder p)
    {
        p.Link("Shape", ShapePage, () => DummyMover.shape.ToString());

        if (DummyMover.shape == DummyShapes.Shape.Text) FormationText(p);
        else if (DummyMover.shape == DummyShapes.Shape.Custom) CustomShape(p);
        else if (DummyMover.shape == DummyShapes.Shape.Grid)
        {
            p.Slider("Columns", () => DummyMover.gridColumns, v => DummyMover.gridColumns = Mathf.RoundToInt(v), 1f, 12f, 1f, v => $"{v:F0}");
            p.Slider("Rows", () => DummyMover.gridRows, v => DummyMover.gridRows = Mathf.RoundToInt(v), 1f, 12f, 1f, v => $"{v:F0}");
            p.Info($"{DummyMover.gridColumns * DummyMover.gridRows} dummies.");
        }
        else p.Slider("Dummies", () => DummyMover.formationCount, v => DummyMover.formationCount = Mathf.RoundToInt(v), 3f, 80f, 1f, v => $"{v:F0}");

        p.Slider("Spacing", () => DummyMover.formationSpacing, v => DummyMover.formationSpacing = v, 0.3f, 4f, 0.1f, v => $"{v:F1}");
        if (DummyMover.shape is DummyShapes.Shape.Grid or DummyShapes.Shape.Line)
            p.Slider("Rotation", () => DummyMover.formationRotation, v => DummyMover.formationRotation = Mathf.Round(v), 0f, 180f, 5f, v => $"{v:F0}");
        p.Slider("Spin", () => DummyMover.formationSpin, v => DummyMover.formationSpin = v, 0f, 3f, 0.1f, v => $"{v:F1}");
        p.Switch("Clockwise", () => DummyMover.formationClockwise, v => DummyMover.formationClockwise = v);
        p.Switch("Pulse", () => DummyMover.formationPulse, v => DummyMover.formationPulse = v);
    }

    private static void FormationText(PageBuilder p)
    {
        p.Text("Text", () => DummyMover.formationText, s => DummyMover.formationText = DummyTools.CleanText(s).Substring(0, Mathf.Min(DummyTools.CleanText(s).Length, DummyMover.MaxTextLength)), DummyMover.MaxTextLength);
        p.Info($"A-Z 0-9 space ! ? . -  (max {DummyMover.MaxTextLength})");
        p.Switch("Scroll", () => DummyMover.textScroll, v =>
        {
            DummyMover.textScroll = v;
            if (!v && DummyMover.formationText.Length > 12) DummyMover.formationText = DummyMover.formationText.Substring(0, 12);
        });
        if (DummyMover.textScroll)
        {
            p.Slider("Window Width", () => DummyMover.scrollWidth, v => DummyMover.scrollWidth = Mathf.RoundToInt(v), 8f, 40f, 1f, v => $"{v:F0}");
            p.Slider("Scroll Speed", () => DummyMover.scrollSpeed, v => DummyMover.scrollSpeed = v, 1f, 12f, 0.5f, v => $"{v:F1}");
            p.Info($"{DummyMover.FormationSpotCount()} dummies.");
        }
    }

    private static void CustomShape(PageBuilder p)
    {
        p.HostOnly = false;   // only files
        if (DummyCustomShapes.Count == 0) p.Info("No shapes yet. Make a template and put X where dummies go.");
        else p.Info($"{DummyCustomShapes.SelectedName} ({DummyCustomShapes.SelectedCells} dummies)");
        p.Action("Next Shape", "Next", () => DummyCustomShapes.Cycle(1));
        p.Action("Previous Shape", "Prev", () => DummyCustomShapes.Cycle(-1));
        p.Action("New Template", "Make", () =>
        {
            string path = DummyCustomShapes.CreateTemplate();
            DummyCustomShapes.Reload();
            System.Diagnostics.Process.Start("notepad.exe", $"\"{path}\"");
        });
        p.Action("Reload", "Reload", () => { DummyCustomShapes.Reload(); MenuPlugin.Window.Say($"Loaded {DummyCustomShapes.Count} shape(s)."); });
        p.Action("Shape Files", "Edit", () => { System.IO.Directory.CreateDirectory(DummyCustomShapes.FolderPath); System.Diagnostics.Process.Start("explorer.exe", $"\"{DummyCustomShapes.FolderPath}\""); });
        if (!string.IsNullOrEmpty(DummyCustomShapes.LastError)) p.Info(DummyCustomShapes.LastError);
        p.HostOnly = true;
    }

    // ---- Actions ----------------------------------------------------------------------------------

    private static readonly Page VictimPage = new("Victim", p =>
    {
        foreach (PlayerControl player in DummyTools.RealPlayers())
        {
            if (player.Data.IsDead) continue;
            PlayerControl it = player;
            p.Option(DummyTools.Name(it), () => DummyActions.killTarget == it, () => DummyActions.killTarget = it).Mark = it.Data.Color;
        }
    }, PlayerTools.State);

    private static void Actions(PageBuilder p)
    {
        p.HostPage();
        p.Switch("All Dummies", () => DummyActions.all, v => DummyActions.all = v, "Off: just the one picked below.");
        if (!DummyActions.all) DummyPicker(p);
        p.Action("Vanish", "Vanish", () => DummyTools.Vanish(true));
        p.Action("Appear", "Appear", () => DummyTools.Vanish(false));

        p.Heading("Buggy (may break the game for others)");
        PlayerControl victim = DummyActions.killTarget;
        if (victim != null && (victim.Data == null || victim.Data.Disconnected)) DummyActions.killTarget = null;
        p.Link("Victim", VictimPage, () => DummyActions.killTarget == null ? "None" : DummyTools.Name(DummyActions.killTarget));
        p.Action("No-Body Kill", "Kill", DummyTools.NoBodyKill, "Kills the victim and leaves no body.");
        p.Action("Report Nearest Body", "Report", DummyTools.ReportNearestBody, "The dummy walks to the body, then reports it. May break the meeting screen.");
        p.Action("Call Meeting", "Call", DummyTools.CallMeeting, "The dummy walks to the button first. May break the meeting screen.");
    }
}
