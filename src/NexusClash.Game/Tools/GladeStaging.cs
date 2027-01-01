using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Glades;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Panels;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Stages Glades for the parity screenshot set (see <see cref="ParityShotStaging"/>): one that Workers cut open while they know its sign, two Camps that race inside, an offer to share a Choice, the guest it left at an HQ, and in Short
/// Economy one that is called and one whose Survey party has its turn.
/// </summary>
internal static class GladeStaging
{
    public const string ShotPrefix = "hud_glade";
    public const string ClosedShot = "hud_glade_closed";
    public const string RockfallShot = "hud_glade_rockfall";
    public const string RaceShot = "hud_glade_race";
    public const string OfferShot = "hud_glade_offer";
    public const string GuestShot = "hud_glade_guest";
    public const string CallShot = "hud_glade_survey_call";
    public const string TurnShot = "hud_glade_survey_turn";

    private static readonly DefinitionId _camp = new("camp");
    private static readonly DefinitionId _gift = new("gift");
    private static readonly DefinitionId _moveIn = new("move_in");
    private static readonly DefinitionId _strip = new("strip");

    /// <summary>A Glade with this content behind this Cover, opened, with a Camp of Cyan in it where <c>HasCamp</c>, and answered where there is a <c>Choice</c>.</summary>
    private static readonly (string Shot, string Content, string Cover, bool HasCamp, string? Choice)[] _staged =
    [
        ("hud_glade_merchant", "stuck_merchant", "thicket", true, null),
        ("hud_glade_spring", "kettle_spring", "rockfall", true, null),
        ("hud_glade_herd", "quiet_herd", "thicket", true, null),
        ("hud_glade_star_floor", "star_floor", "old_wall", true, null),
        ("hud_glade_orchard", "orchard", "thicket", true, null),
        ("hud_glade_bridge", "unfinished_bridge", "thicket", true, null),
        ("hud_glade_bridge_gate", "unfinished_bridge", "thicket", true, "gate"),
        ("hud_glade_wall", "warm_stove", "old_wall", false, null),
        (CrustShot, "star_floor", "salt_crust", false, null),
        ("hud_glade_lost_colony", "lost_colony", "thicket", true, null),
        ("hud_glade_later", "later_clock", "thicket", true, null),
        ("hud_glade_heart", "green_heart", "thicket", true, null),
        ("hud_glade_star", "chained_star", "thicket", true, null),
        ("hud_glade_door", "door_husks", "thicket", true, null),
        ("hud_glade_shoulder", "old_shoulder", "thicket", true, null),
        ("hud_glade_nail", "nail", "thicket", true, null),
        ("hud_glade_mould", "mould", "thicket", true, null),
        ("hud_glade_cellar", "deep_cellar", "thicket", true, null),
        ("hud_glade_lamps", "lamp_road", "thicket", true, null),
        ("hud_glade_lamps_lit", "lamp_road", "thicket", true, "raise"),
        ("hud_glade_giant", "old_shoulder", "thicket", true, "wash"),
        ("hud_glade_court", "empty_court", "thicket", true, null),
        (LearnedShot, "weaver", "thicket", true, null),
    ];

    /// <summary>A Choice and another way that crews have learned.</summary>
    private const string LearnedShot = "hud_glade_learned";

    /// <summary>What wakes Ruins and grows out of the Heart, side by side with the page of the build bar it is on.</summary>
    private const string WokenShot = "hud_glade_woken";

    public const string CrustShot = "hud_glade_crust";

    public static readonly string[] Shots = [ClosedShot, RockfallShot, RaceShot, OfferShot, GuestShot, CallShot, TurnShot, WokenShot, .. _staged.Select(each => each.Shot)];

    public static void ChooseMatch(string shotId)
    {
        SceneRoutes.EventSeed = 5;
        if (shotId is CallShot or TurnShot)
        {
            SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default, new DefinitionId("short_economy")));
            return;
        }

        LongCombinedStaging.Play(LongCombinedStaging.SettingsFor(onMineralPlanet: shotId is RockfallShot or CrustShot), LongCombinedStaging.WithoutDeposits);
    }

    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        if (shotId is CallShot or TurnShot)
        {
            GladeView called = StageCall(match, isTurn: shotId == TurnShot);
            return called.Position.ToGodot();
        }

        if (shotId is LearnedShot or WokenShot)
        {
            match.Simulation!.StageTechnologies(SideId.Cyan, new("careful_hands"), new("tame_guardians"), new("waking_the_ruins"));
        }

        if (shotId == WokenShot)
        {
            return StageWoken(arena);
        }

        if (_staged.FirstOrDefault(each => each.Shot == shotId) is { Shot: not null } staged)
        {
            return StageContent(arena, new DefinitionId(staged.Content), new DefinitionId(staged.Cover), staged.HasCamp, staged.Choice);
        }

        // What is in the nearest Glade goes by the Map, and these shots need one with a gift, a home and something to strip.
        GladeView glade = shotId is ClosedShot or RockfallShot ? NearestTo(match, SideId.Cyan) : AddNearCyan(match, new DefinitionId("warm_stove"), new DefinitionId("thicket"));
        EntityId[] workers = SpawnAtEdge(match, SideId.Cyan, glade, 4);
        if (shotId is ClosedShot or RockfallShot)
        {
            match.Submit(MatchOrder.ListenAtGlade(SideId.Cyan, [workers[0]], glade.Id));
            RunUntil(match, () => Find(match, glade).Sign != null, 60);
            match.Submit(MatchOrder.OpenGlade(SideId.Cyan, workers, glade.Id, EdgeOf(match, SideId.Cyan, glade).ToNumerics()));
            RunUntil(match, () => Find(match, glade).Gone.Count > 0, 90);
            arena.PlayerInput.Selection.ReplaceWithUnits([.. match.GetUnits(SideId.Cyan).Where(unit => workers.Contains(unit.Id))]);
            arena.PlayerInput.PickGlade(glade.Id);
            return glade.Position.ToGodot();
        }

        OpenUp(match, SideId.Cyan, glade, workers);
        EntityId ours = StageCamp(match, SideId.Cyan, glade, workers);
        if (shotId == GuestShot)
        {
            Choose(match, SideId.Cyan, ours, _moveIn);
            RunUntil(match, () => match.LastView!.Glades!.Guests.Count > 0, 60);
            return match.GetHq(SideId.Cyan)!.GlobalPosition;
        }

        EntityId[] others = SpawnAtEdge(match, SideId.Orange, glade, 4);
        EntityId theirs = StageCamp(match, SideId.Orange, glade, others);
        arena.PlayerInput.PickGlade(glade.Id);
        if (shotId == OfferShot)
        {
            match.Submit(MatchOrder.MakeOffer(SideId.Orange, new OfferTerms(SideId.Cyan, [OfferItem.Share(_gift, glade.Id)], [])));
            match.RunTicks(TickRate.TicksPerSecond);
            return glade.Position.ToGodot();
        }

        Choose(match, SideId.Cyan, ours, _strip);
        match.RunTicks(15 * TickRate.TicksPerSecond);
        Choose(match, SideId.Orange, theirs, _gift);
        match.RunTicks(4 * TickRate.TicksPerSecond);
        return glade.Position.ToGodot();
    }

    /// <summary>The four buildings that wake Ruins, and a Thorn Hedge in front of them.</summary>
    private static Vector3 StageWoken(ArenaBuildResult arena)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = match.GetHq(SideId.Cyan)!.GlobalPosition;
        Vector3 spot = (hq + ((-hq with { Y = 0f }).Normalized() * 18f)).Round();
        string[] ruins = ["ruin_well", "ruin_garden", "ruin_fort", "ruin_machine"];
        for (int i = 0; i < ruins.Length; i++)
        {
            match.Simulation!.AddBuilding(SideId.Cyan, new DefinitionId(ruins[i]), (spot + new Vector3((i * 6f) - 9f, 0f, 0f)).ToNumerics());
            match.Simulation.AddBuilding(SideId.Cyan, new DefinitionId("thicket_wall"), (spot + new Vector3((i * 4f) - 6f, 0f, 5f)).ToNumerics());
        }

        match.RunTicks(TickRate.TicksPerSecond);
        return spot;
    }

    /// <summary>How far from the middle of a staged Glade nothing grows, in metres: past where its Workers stand and the room they need to pass each other.</summary>
    private const float ClearAroundGlade = 14f;

    /// <summary>One more Glade, between the HQ of Cyan and the middle of the Map.</summary>
    public static GladeView AddNearCyan(MatchController match, DefinitionId content, DefinitionId cover)
    {
        Vector3 hq = match.GetHq(SideId.Cyan)!.GlobalPosition;
        Vector3 spot = hq + ((-hq with { Y = 0f }).Normalized() * 27f);
        // The trees and rocks of a Map keep clear of its own Glades, but not of one more.
        MatchStaging.ClearGround(match, spot, ClearAroundGlade);
        EntityId id = match.Simulation!.AddGlade(new System.Numerics.Vector3(Mathf.Round(spot.X), hq.Y, Mathf.Round(spot.Z)), content, cover);
        match.RunTicks(1);
        return match.LastView!.Glades!.Find(id)!;
    }

    /// <summary>Opens such a Glade as its Cover asks for, and puts Workers or a Camp of Cyan there.</summary>
    private static Vector3 StageContent(ArenaBuildResult arena, DefinitionId content, DefinitionId cover, bool hasCamp, string? choice)
    {
        MatchController match = arena.MatchController;
        GladeView glade = AddNearCyan(match, content, cover);
        EntityId[] workers = SpawnAtEdge(match, SideId.Cyan, glade, choice == null ? 4 : 6);
        GladeCoverDefinition look = match.Config.FindGladeCover(cover)!;
        if (look.CarriesPeople)
        {
            match.Submit(MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, workers[..2], glade.Position, 1f, 0.5f));
            match.RunTicks(4 * TickRate.TicksPerSecond);
        }
        else if (look.Gate != null)
        {
            MatchStaging.AddGoods(match, match.GetHq(SideId.Cyan)!.Id, StoreRole.Depot, [new GoodAmount(new DefinitionId("tools"), 1)]);
            match.Submit(MatchOrder.OpenGlade(SideId.Cyan, workers, glade.Id, EdgeOf(match, SideId.Cyan, glade).ToNumerics(), new DefinitionId("gate")));
            RunUntil(match, () => Find(match, glade).IsOpen, 90);
            match.RunTicks(2 * TickRate.TicksPerSecond);
        }
        else
        {
            OpenUp(match, SideId.Cyan, glade, workers);
        }

        if (hasCamp)
        {
            EntityId camp = StageCamp(match, SideId.Cyan, glade, workers);
            if (choice != null)
            {
                Choose(match, SideId.Cyan, camp, new DefinitionId(choice));
                RunUntil(match, () => Find(match, glade).Content!.Answers.Count > 0, 400);
                foreach (BuildingState lamp in match.Simulation!.Buildings.Where(building => building.Definition == new DefinitionId("road_lamp")).ToArray())
                {
                    MatchStaging.AddGoods(match, lamp.Id, StoreRole.InTray, [new GoodAmount(new DefinitionId("coal"), 1)]);
                }

                match.Submit(MatchOrder.ReleaseCrew(SideId.Cyan, camp, []));
                match.RunTicks(1);
                match.Submit(MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, [.. match.GetUnits(SideId.Cyan).Where(unit => unit.GlobalPosition.DistanceTo(glade.Position.ToGodot()) < 6f).Select(unit => unit.Id)], glade.Position, 1f, 0.5f));
                match.RunTicks(3 * TickRate.TicksPerSecond);
            }
        }
        else
        {
            arena.PlayerInput.Selection.ReplaceWithUnits([.. match.GetUnits(SideId.Cyan).Where(unit => workers.Contains(unit.Id))]);
        }

        arena.PlayerInput.PickGlade(glade.Id);
        return glade.Position.ToGodot();
    }

    public static void Settle(NavSceneRoot nav, string shotId)
    {
        nav.Hud!.GladeCard.Refresh();
        if (shotId is CallShot or TurnShot || !nav.PlayerInput.PickedGlade.IsNone)
        {
            nav.Hud.Panels.Open(HudPanelTable.Glades);
        }

        if (shotId == WokenShot)
        {
            nav.Hud.BuildBar.ShowPage(nav.Hud.BuildBar.Tabs.Count - 1);
        }
    }

    /// <summary>The Glade with <paramref name="danger"/> closest to the HQ of <paramref name="side"/>.</summary>
    public static GladeView NearestTo(MatchController match, SideId side, GladeDanger danger = GladeDanger.Quiet)
    {
        Vector3 hq = match.GetHq(side)!.GlobalPosition;
        IReadOnlyList<EntityId> which = match.Simulation!.GladesWith(danger);
        return match.LastView!.Glades!.All.Where(glade => which.Contains(glade.Id)).MinBy(glade => glade.Position.ToGodot().DistanceSquaredTo(hq))!;
    }

    public static GladeView Find(MatchController match, GladeView glade) => match.LastView!.Glades!.Find(glade.Id)!;

    /// <summary>So many Workers of <paramref name="side"/> at the edge that looks to its HQ.</summary>
    public static EntityId[] SpawnAtEdge(MatchController match, SideId side, GladeView glade, int count)
    {
        Vector3 edge = EdgeOf(match, side, glade);
        return [.. Enumerable.Range(0, count).Select(n => MatchStaging.SpawnUnit(match, side, UnitIds.Worker, edge + new Vector3((n % 2) - 0.5f, 0f, (n / 2) - 0.5f)))];
    }

    /// <summary>Has <paramref name="workers"/> cut a wide lane, and waits until it is through.</summary>
    public static void OpenUp(MatchController match, SideId side, GladeView glade, EntityId[] workers)
    {
        match.Submit(side, MatchOrder.OpenGlade(side, workers, glade.Id, EdgeOf(match, side, glade).ToNumerics(), width: 3));
        RunUntil(match, () => Find(match, glade) is { IsOpen: true, Lanes.Count: 0 }, 240);
    }

    /// <summary>A finished Camp of <paramref name="side"/> with all that any Choice costs in it, and <paramref name="crew"/> inside.</summary>
    public static EntityId StageCamp(MatchController match, SideId side, GladeView glade, EntityId[] crew)
    {
        EntityId camp = MatchStaging.AddFinished(match, side, _camp, glade.Position.ToGodot() + new Vector3(0f, 0f, side == SideId.Cyan ? 2.6f : -2.6f));
        match.Submit(side, MatchOrder.ForUnits(MatchOrderKind.Crew, side, crew, camp));
        RunUntil(match, () => match.Simulation!.Units.All(unit => !crew.Contains(unit.Id)), 40);
        return camp;
    }

    public static void Choose(MatchController match, SideId side, EntityId camp, DefinitionId choice)
    {
        match.Submit(side, MatchOrder.ChooseInGlade(side, camp, choice));
        match.RunTicks(1);
        GladeContentView content = match.LastView!.Glades!.All.First(glade => glade.Camps.Any(each => each.Building == camp)).Content!;
        if (content.Choices.First(each => each.Id == choice).Price is { Count: > 0 } price)
        {
            MatchStaging.AddGoods(match, camp, StoreRole.InTray, [.. price]);
        }
    }

    /// <summary>Waits for the first call of Short Economy, and sends a party of each Side; with <paramref name="isTurn"/> until that of Cyan can choose.</summary>
    public static GladeView StageCall(MatchController match, bool isTurn)
    {
        IReadOnlyList<EntityId> quiet = match.Simulation!.GladesWith(GladeDanger.Quiet);
        RunUntil(match, () => match.LastView!.Glades!.All.Any(each => each.Call != null && quiet.Contains(each.Id)), 900);
        GladeView glade = match.LastView!.Glades!.All.First(each => each.Call != null && quiet.Contains(each.Id));
        foreach (SideId side in new[] { SideId.Cyan, SideId.Orange })
        {
            MatchStaging.SetGoods(match, side, [new GoodAmount(new DefinitionId("planks"), 60), new GoodAmount(new DefinitionId("tools"), 20)]);
            EntityId worker = MatchStaging.SpawnUnit(match, side, UnitIds.Worker, match.GetHq(side)!.GlobalPosition + new Vector3(3f, 0f, 3f));
            if (side == SideId.Orange || isTurn)
            {
                match.Submit(side, MatchOrder.SendSurvey(side, worker, glade.Id, new DefinitionId("planks"), side == SideId.Cyan ? 20 : 10));
            }
        }

        match.RunTicks(5 * TickRate.TicksPerSecond);
        if (isTurn)
        {
            RunUntil(match, () => Find(match, glade).Call is not { } call || call.Parties.Any(party => party.Side == SideId.Cyan && party.TurnSeconds != null), 200);
        }

        return Find(match, glade);
    }

    public static Vector3 EdgeOf(MatchController match, SideId side, GladeView glade)
    {
        Vector3 middle = glade.Position.ToGodot();
        return middle + ((match.GetHq(side)!.GlobalPosition - middle) with { Y = 0f }).Normalized() * ((glade.Size.X * 0.5f) + 2f);
    }

    public static void RunUntil(MatchController match, Func<bool> isThere, int seconds)
    {
        for (int second = 0; second < seconds && !isThere(); second++)
        {
            match.RunTicks(TickRate.TicksPerSecond);
        }
    }
}
