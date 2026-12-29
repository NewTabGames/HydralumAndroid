// Gets the player out of a round that stays black (see RoundWatch), and writes down how each round began: that says
// whose data was missing or broken.
//
// Only functions that make a coroutine are hooked here. An error inside a hooked game function can end the whole game.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AmongUs.GameOptions;
using HarmonyLib;
using InnerNet;
using UnityEngine;
using Routine = Il2CppSystem.Collections.IEnumerator;

namespace HydralumMobile;

internal static class RoundStart
{
    private static readonly RoundWatch watch = new();
    private static IntPtr map;
    private static bool finished = true, helped, ours, introSeen;
    private static volatile bool failed;
    private static Routine whole, cutscene;
    private static string step = "";
    private static float opening = -1f;
    private static int droppedBefore;

    internal static void Install(Harmony harmony)
    {
        Hook(harmony, typeof(HudManager), nameof(HudManager.CoShowIntro), nameof(IntroBegins), nameof(OnlyOnce));
        Hook(harmony, typeof(IntroCutscene), nameof(IntroCutscene.CoBegin), nameof(CutsceneBegins));
        Hook(harmony, typeof(IntroCutscene), nameof(IntroCutscene.ShowTeam), nameof(TeamShows));
        Hook(harmony, typeof(IntroCutscene), nameof(IntroCutscene.ShowRole), nameof(RoleShows));
    }

    private static void Hook(Harmony harmony, Type type, string name, string postfix, string prefix = null)
    {
        try
        {
            MethodInfo target = AccessTools.Method(type, name) ?? throw new MissingMethodException("the game changed");
            harmony.Patch(target, prefix: prefix == null ? null : new HarmonyMethod(typeof(RoundStart), prefix), postfix: new HarmonyMethod(typeof(RoundStart), postfix));
        }
        catch (Exception ex) { Platform.LogError($"Round start, {type.Name}.{name}: {ex.Message}"); }
    }

    // A role that still arrives after Hydralum started the round would play the intro again over the running game.
    private static bool OnlyOnce(ref Routine __result)
    {
        if (ours || !helped) return true;
        __result = Effects.Wait(0f);
        return false;
    }

    private static void IntroBegins(Routine __result)
    {
        if (helped && !ours) return;
        whole = __result;
        Next("starting");
    }

    private static void CutsceneBegins(Routine __result)
    {
        cutscene = __result;
        Next("loading everyone's outfits");
    }

    private static void TeamShows() => Next("showing the team");
    private static void RoleShows() => Next("showing your role");

    private static void Next(string name)
    {
        step = name;
        watch.Step();
    }

    // From any thread: an error that got all the way out of the intro ended it.
    internal static void Seen(string error)
    {
        if (!finished && error.Contains("MoveNext") && (error.Contains("IntroCutscene") || error.Contains("CoShowIntro"))) failed = true;
    }

    // ---- every frame -----------------------------------------------------------------------------------------

    internal static void Tick()
    {
        try { Look(); }
        catch (Exception ex)
        {
            finished = true;        // until the next map
            Platform.LogError($"Round start can't be watched: {ex}");
        }
    }

    private static void Look()
    {
        ShipStatus ship = ShipStatus.Instance;
        IntPtr now = ship == null ? IntPtr.Zero : ship.Pointer;
        if (now != map) Changed(now);
        if (finished || now == IntPtr.Zero) return;

        AmongUsClient client = AmongUsClient.Instance;
        GameManager game = GameManager.Instance;
        PlayerControl me = PlayerControl.LocalPlayer;
        HudManager hud = HudManager.InstanceExists ? HudManager.Instance : null;      // Instance alone would make an empty one
        if (client == null || client.NetworkMode == NetworkModes.FreePlay || client.GameState != InnerNetClient.GameStates.Started || game == null || me == null || hud == null) return;

        // While the app is in the background nothing arrives and nothing plays, so that time doesn't count.
        float time = Mathf.Min(Time.unscaledDeltaTime, 0.25f);
        if (opening >= 0f) { Opening(ship, game, me, hud, time); return; }
        if (game.GameHasStarted)
        {
            finished = true;
            SessionLog.Write($"The round began {watch.SinceMap:0.0} s after the map loaded{(helped ? ", started by Hydralum" : "")}{Dropped()}");
            Forget();
            return;
        }

        if (watch.Intro)
        {
            bool there = IntroCutscene.Instance != null;
            if (introSeen && !there) Next("opening the map");
            introSeen = there;
        }
        if (failed) { failed = false; watch.Failed(); }

        switch (watch.Tick(time, me.roleAssigned, watch.Intro ? Countdown(game) : 0))
        {
            case RoundWatch.Do.StartIntro: StartIntro(me, hud); break;
            case RoundWatch.Do.SkipIntro: SkipIntro(ship, hud); break;
            case RoundWatch.Do.SayNoRole:
                Platform.LogError($"Round start: no role for you after {watch.SinceMap:0} s{Dropped()}\n{Everyone()}");
                MenuPlugin.Window.Say("The host hasn't given you a role yet.");
                break;
        }
    }

    private static float Countdown(GameManager game)
    {
        LogicOptionsHnS options = game.LogicOptions?.TryCast<LogicOptionsHnS>();
        return options == null ? 0 : options.GetCrewmateLeadTime();
    }

    private static void Changed(IntPtr now)
    {
        map = now;
        finished = now == IntPtr.Zero;
        helped = ours = introSeen = failed = false;
        opening = -1f;
        step = "";
        droppedBefore = HydralumAndroid.Hydra.Dropped.Count;
        watch.Reset();
        Forget();
    }

    private static void Forget() => whole = cutscene = null;

    // ---- a role is missing -----------------------------------------------------------------------------------

    private static void StartIntro(PlayerControl me, HudManager hud)
    {
        var without = Players().Where(p => p.Data == null || (!p.roleAssigned && !p.Data.Disconnected)).ToList();
        Platform.LogError($"Round start: still waiting after {watch.SinceMap:0} s, so Hydralum started it. Without a role: {without.Count} of {Players().Count}{Dropped()}\n{Everyone()}");
        helped = ours = true;
        try
        {
            // The intro reads everyone's role. If the real one still comes, the game puts it over this one.
            foreach (PlayerControl p in without)
                if (p.Data != null && p.Data.Role == null) Try("role", () => RoleManager.Instance.SetRole(p, RoleTypes.Crewmate));
            me.StopAllCoroutines();
            hud.StartCoroutine(hud.CoShowIntro());
            hud.HideGameLoader();
        }
        finally { ours = false; }
        MenuPlugin.Window.Say("A player's role never arrived, so Hydralum started the round.");
    }

    // ---- the intro broke -------------------------------------------------------------------------------------

    private static void SkipIntro(ShipStatus ship, HudManager hud)
    {
        Platform.LogError($"Round start: the intro got stuck while {step}, so Hydralum skipped it, {watch.SinceMap:0} s after the map loaded{Dropped()}\n{Everyone()}");
        helped = true;
        Try("intro", () => { if (whole != null) hud.StopCoroutine(whole); if (cutscene != null) hud.StopCoroutine(cutscene); });
        Try("cutscene", () => { if (IntroCutscene.Instance != null) UnityEngine.Object.Destroy(IntroCutscene.Instance.gameObject); });
        Try("emblem", () => hud.shhhEmblem.gameObject.SetActive(false));
        Try("loader", hud.HideGameLoader);

        // From here on the same things the game does after its intro.
        Try("kill cooldown", () => PlayerControl.LocalPlayer.SetKillTimer(10f));
        Try("sabotages", () => { if (ship.Systems.TryGetValue(SystemTypes.Sabotage, out ISystemType s)) s.TryCast<SabotageSystemType>()?.SetInitialSabotageCooldown(); });
        Try("doors", () => { if (ship.Systems.TryGetValue(SystemTypes.Doors, out ISystemType s)) s.TryCast<IDoorSystem>()?.SetInitialSabotageCooldown(); });
        // On the Airship this asks where to spawn.
        Try("spawn", () => { if (Minigame.Instance == null) hud.StartCoroutine(ship.PrespawnStep()); });
        opening = 0f;
        MenuPlugin.Window.Say("The intro got stuck, so Hydralum skipped it.");
    }

    private static void Opening(ShipStatus ship, GameManager game, PlayerControl me, HudManager hud, float time)
    {
        opening += time;
        if (ship.TryCast<AirshipStatus>() != null && (opening < 1f || (Minigame.Instance != null && opening < 20f))) return;
        opening = -1f;
        finished = true;
        Forget();
        Try("light", me.AdjustLighting);
        Try("black screen", () =>
        {
            hud.StartCoroutine(hud.CoFadeFullScreen(Color.black, Color.clear, 0.2f, false));
            hud.FullScreen.transform.localPosition = new Vector3(0f, 0f, -500f);
        });
        Try("buttons", () => { hud.IsIntroDisplayed = false; hud.SetMapAndInfoButtonsEnabled(true); hud.SetHudActive(true); });
        Try("kill counter", () => hud.CrewmatesKilled.gameObject.SetActive(game.ShowCrewmatesKilled()));
        if (!game.GameHasStarted) Try("start", game.StartGame);
        SessionLog.Write($"The map was opened by Hydralum, {watch.SinceMap:0} s after it loaded");
    }

    private static void Try(string what, Action action)
    {
        try { action(); }
        catch (Exception ex) { Platform.LogError($"Round start, {what}: {ex}"); }
    }

    // ---- who it was ------------------------------------------------------------------------------------------

    private static List<PlayerControl> Players()
    {
        var all = new List<PlayerControl>();
        foreach (PlayerControl p in PlayerControl.AllPlayerControls) if (p != null) all.Add(p);
        return all;
    }

    private static string Dropped()
    {
        int count = HydralumAndroid.Hydra.Dropped.Count - droppedBefore;
        return count > 0 ? $" ({count} game messages were thrown away in that time)" : "";
    }

    private static string Everyone()
    {
        try { return string.Join("\n", Players().Select(Describe)); }
        catch (Exception ex) { return $"(the players can't be read: {ex.Message})"; }
    }

    private static string Describe(PlayerControl p)
    {
        string text = $"  player {p.PlayerId}";
        try
        {
            NetworkedPlayerInfo data = p.Data;
            if (data == null) return $"{text}: NO DATA";
            text += $" {data.PlayerName}{(p.AmOwner ? " (you)" : "")}: {(p.roleAssigned ? $"role {data.RoleType}" : "NO ROLE")}{(data.Role == null ? ", ROLE NOT MADE" : "")}{(data.Disconnected ? ", left" : "")}";
            var look = data.DefaultOutfit;
            if (look == null) return $"{text}, NO OUTFIT";
            text += $", color {look.ColorId}{(look.ColorId < 0 || look.ColorId >= Palette.PlayerColors.Length ? " UNKNOWN" : "")}";
            HatManager all = HatManager.Instance;
            text += Item("hat", look.HatId, id => all.GetHatById(id)) + Item("skin", look.SkinId, id => all.GetSkinById(id)) + Item("visor", look.VisorId, id => all.GetVisorById(id))
                + Item("pet", look.PetId, id => all.GetPetById(id)) + Item("nameplate", look.NamePlateId, id => all.GetNamePlateById(id));
        }
        catch (Exception ex) { text += $", CAN'T BE READ: {ex.Message}"; }
        return text;
    }

    // The game gives back an empty one for a name it doesn't know.
    private static string Item(string kind, string id, Func<string, CosmeticData> find)
    {
        if (string.IsNullOrEmpty(id)) return $", {kind} MISSING";
        CosmeticData found = find(id);
        return $", {id}{(found == null || found.ProductId != id ? " UNKNOWN" : "")}";
    }
}
