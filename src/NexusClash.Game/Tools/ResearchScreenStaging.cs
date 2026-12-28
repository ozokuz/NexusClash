using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Ui.Hud.Panels;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Stages research for the parity screenshot set: the tree of a Town in the middle of a match with 42 technologies, the same with those of its Faction, what is known of a rival, a Study Hall
/// at work with the technologies that ship, and what a Spectator reads of one that went its own way at a fork.
/// </summary>
internal static class ResearchScreenStaging
{
    public const string ShotPrefix = "hud_long_research";
    public const string TreeShot = "hud_long_research_tree";
    public const string FactionTreeShot = "hud_long_research_tree_faction";
    public const string ForkShot = "hud_long_research_fork";
    public const string RivalShot = "hud_long_research_rival";
    public const string HallShot = "hud_long_research_hall";
    public const string ShippedShot = "hud_long_research_shipped";
    public const string SpectatorShot = "hud_long_research_spectator";

    private const int MapSeed = 4242;

    private static StagedTechnologies? _staged;

    /// <summary>Has the next match scene play Long Combined as Elarans against Clankers, with a whole tree for the shots of the tree.</summary>
    public static void ChooseMatch(string shotId)
    {
        _staged?.Dispose();
        _staged = shotId is HallShot or ShippedShot ? null : new StagedTechnologies(withOwn: shotId == FactionTreeShot);
        MatchSettings settings = PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default, new DefinitionId("long_combined")) with { MapSeed = MapSeed, Factions = [new("elarans"), new("clankers")] };
        // With rocks and Cliffs, or what is for those isn't in the tree.
        settings = shotId == SpectatorShot ? settings with { Seats = MatchSeats.BotVsBot } : settings;
        SceneRoutes.UseMatchSettings(settings with { Map = settings.Fit(settings.Map) with { ObstacleDensity = 70, ElevationLevels = 1, ElevationCoverage = 40 } });
    }

    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        bool isWhole = shotId is not (HallShot or ShippedShot);
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Vector3 inward = new(hq.X < 0f ? 1f : -1f, 0f, hq.Z < 0f ? 1f : -1f);
        Vector3 at = hq + (inward * new Vector3(12f, 0f, 8f));
        MatchStaging.SetTier(match, SideId.Cyan, isWhole ? 2 : 0);
        MatchStaging.SetTier(match, SideId.Orange, isWhole ? 3 : 0);
        EntityId hall = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("study_hall"), at);
        MatchStaging.SetWeather(match, Simulation.Weather.WeatherPhase.Calm, 300f);
        DefinitionId worker = match.Config!.UnitsOf(SideId.Cyan).First(unit => unit.CanGather).DefinitionId;
        EntityId[] crew = [.. Enumerable.Range(0, 2).Select(i => MatchStaging.SpawnUnit(match, SideId.Cyan, worker, at + new Vector3(i, 0f, inward.Z * 3f)))];
        Give(match, MatchOrder.ForUnits(MatchOrderKind.Crew, SideId.Cyan, crew, hall));
        match.RunTicks(8 * TickRate.TicksPerSecond);
        Simulation.Matches.Match simulation = match.Simulation!;
        DefinitionId studied = new(isWhole ? "standard_patterns" : "second_seam");
        if (isWhole)
        {
            simulation.StageTechnologies(SideId.Cyan, Ids("swing_crews", "second_seam", "waystations", "ration_cards", "storm_cellars", "read_the_edge", "blasting_powder", "convoys"));
            simulation.StageTechnologies(SideId.Orange, Ids("border_stones", "standing_contracts", "standing_army", "paid_ears", "swing_crews", "boiler_houses", "rough_tracks"));
        }

        Give(match, MatchOrder.Study(SideId.Cyan, hall, isWhole ? new DefinitionId("lee_walls") : new DefinitionId("waystations")));
        match.RunTicks(1);
        simulation.StageKnowledge(hall, isWhole ? 18f : 5f);
        Give(match, MatchOrder.Study(SideId.Cyan, hall, studied));
        match.RunTicks(1);
        simulation.StageKnowledge(hall, isWhole ? 64f : 12f);
        if (isWhole)
        {
            Give(match, MatchOrder.QueueStudy(SideId.Cyan, new DefinitionId("field_camps")));
            Give(match, MatchOrder.QueueStudy(SideId.Cyan, new DefinitionId("stretcher_teams")));
        }
        else
        {
            MatchStaging.AddGoods(match, hall, StoreRole.InTray, [new GoodAmount(new DefinitionId("planks"), 1)]);
        }

        // Two of the four that each Breakthrough of the staged tree takes.
        foreach (EntityId lost in Enumerable.Range(0, 2).Select(i => MatchStaging.SpawnUnit(match, SideId.Cyan, worker, at + new Vector3(i, 0f, inward.Z * 5f))).ToArray())
        {
            Give(match, MatchOrder.DebugDestroy(SideId.Cyan, lost));
        }

        match.RunTicks(2 * TickRate.TicksPerSecond);
        if (shotId == HallShot && match.TryGetBuilding(hall, out Building? building))
        {
            arena.PlayerInput.Selection.SelectSingleBuilding(building);
        }

        return at;
    }

    public static void Settle(NavSceneRoot nav, string shotId)
    {
        if (shotId == HallShot)
        {
            return;
        }

        nav.Hud!.Panels.Open(HudPanelTable.Research);
        if (shotId == RivalShot)
        {
            nav.Hud.Research.ShowSide(SideId.Orange);
        }
        else if (shotId == ForkShot)
        {
            // The question before the way of the pipes closes.
            nav.Hud.Research.PickTechnology(new DefinitionId("cargo_balloons"));
            nav.Hud.Research.HandleKey(GameActions.QueueTechnology.Defaults[0]);
        }
        else if (shotId == SpectatorShot)
        {
            nav.Hud.Research.ShowSide(SideId.Orange);
            nav.Hud.Research.PickTechnology(new DefinitionId("wind_and_water"));
        }
        else if (shotId != ShippedShot)
        {
            nav.Hud.Research.HandleKey(Key.Right);
        }
    }

    private static DefinitionId[] Ids(params string[] ids) => [.. ids.Select(id => new DefinitionId(id))];

    private static void Give(MatchController match, MatchOrder order) => match.Submit(order, outcome =>
    {
        if (!outcome.Succeeded)
        {
            GD.PushError($"{order.Kind} was refused: {outcome.Rejection}.");
        }
    });
}
