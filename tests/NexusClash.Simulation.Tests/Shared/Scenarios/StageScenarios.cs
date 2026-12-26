using NexusClash.Simulation.Tests.Shared;
using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Tests.Shared.Scenarios;

/// <summary>
/// The stages of a match, each declared as a <see cref="ScenarioBuilder"/> that stages it in
/// milliseconds instead of playing minutes to reach it. Tests build them with their own tweaks; the
/// <see cref="All"/> catalogue names each with the default seed and a run length, so a profiler can
/// play exactly the scenarios the tests do.
/// </summary>
internal static class StageScenarios
{
    public const int DefaultSeed = 4242;

    // The shipped definition ids the stages stage, declared here so the folder needs no test helper.
    public static readonly DefinitionId MetalFactory = new("metal_factory");
    public static readonly DefinitionId RobotFactory = new("robot_factory");
    public static readonly DefinitionId MunitionsFactory = new("munitions_factory");
    public static readonly DefinitionId SwitchRoom = new("switch_room");
    public static readonly DefinitionId Turret = new("turret");
    public static readonly DefinitionId CombatRobot = new("combat_robot");

    /// <summary>A full Reserve (2) and a full attack wave (4) of the shipped Bot tuning.</summary>
    public const int ArmySize = 6;

    /// <summary>The Combat robots each Side holds by its HQ in <see cref="LateGameAssault"/>.</summary>
    public const int Defenders = 2;

    /// <summary>Every stage scenario with their defaults.</summary>
    public static IReadOnlyList<StageScenario> All { get; } =
    [
        new("EarlyEconomy", 90f, () => EarlyEconomy()),
        new("BaseExpansion", 120f, () => BaseExpansion()),
        new("MidGameCombat", 120f, () => MidGameCombat()),
        new("LateGameAssault", 240f, () => LateGameAssault()),
        new("LargeLongMatch", 60f, () => LargeLongMatch.Declare(MatchFormat.FreeForAllFour, DefaultSeed, new LargeLongMatchSize())),
        new("BotDecisions", 60f,
            () => BotDecisions().WithUnits(SideId.Cyan, CombatRobot, ArmySize)),
        new("SmallCartColony", 60f, () => CartColony.Small(DefaultSeed)),
        new("JammedCartColony", 120f, () => CartColony.Jammed(DefaultSeed)),
        new("Town", 60f, () => RunningColony.Town(LargeLongMatch.Forest)),
        new("LargeResearchMatch", 60f, () => LargeLongMatch.Declare(MatchFormat.FreeForAllFour, DefaultSeed, new LargeLongMatchSize { HasPower = true, HasResearch = true })),
    ];

    /// <summary>
    /// The opening: a Bot in every Seat with only its HQ, its opening Workers and the starting
    /// Stockpile, as a match starts.
    /// </summary>
    public static ScenarioBuilder EarlyEconomy(MatchFormat format = MatchFormat.OneVsOne, int seed = DefaultSeed) =>
        ScenarioBuilder.OnGeneratedMap(seed, format).WithBots();

    /// <summary>
    /// A Bot in every Seat with its opening build order done: a Station for each Raw resource,
    /// five Workers staffing them, a Metal, a Unit and a Munitions Factory, a full Reserve of two loaded
    /// Combat robots, and Goods enough for a Hero building and a second HQ.
    /// </summary>
    public static ScenarioBuilder BaseExpansion(MatchFormat format = MatchFormat.OneVsOne, int seed = DefaultSeed) =>
        ScenarioBuilder.OnGeneratedMap(seed, format).ForEachSide((builder, side) => EstablishedBase(builder, side)
            .WithUnits(side, CombatRobot, 2)
            .WithGoods(side, ShippedGoods.Of(wood: 250, ore: 180, crystal: 26, metal: 20, ammo: 24))
            .WithBot(side));

    /// <summary>
    /// A Bot in every Seat with an established base, a Hero building and a Turret in front of its HQ, a full Reserve
    /// and a full attack wave of loaded Combat robots, and Metal and Ammo to Rearm from: the waves
    /// march at once. <paramref name="map"/> generates the Map instead of the Standard Map.
    /// </summary>
    public static ScenarioBuilder MidGameCombat(MatchFormat format = MatchFormat.TwoVsTwo, int seed = DefaultSeed, MapSettings? map = null)
    {
        var builder = ScenarioBuilder.OnGeneratedMap(seed, format);
        if (map != null)
        {
            builder.WithMapSettings(map);
        }

        return builder.ForEachSide((b, side) => EstablishedBase(b, side)
            .WithBuilding(side, SwitchRoom)
            .WithBuilding(side, Turret)
            .WithUnits(side, CombatRobot, ArmySize)
            .WithGoods(side, ShippedGoods.Of(wood: 100, ore: 100, crystal: 20, metal: 20, ammo: 96))
            .WithBot(side));
    }

    /// <summary>
    /// Full bases at the end of a match: every Side has an established base with a Turret and
    /// <see cref="Defenders"/> loaded Combat robots by its HQ, and the first Side's Bot (Cyan's) holds
    /// an army of <see cref="ArmySize"/> more and Goods to Rearm and rebuild from. The other Sides have
    /// no Bot: their Units fight back only what comes at them.
    /// </summary>
    public static ScenarioBuilder LateGameAssault(MatchFormat format = MatchFormat.OneVsOne, int seed = DefaultSeed) =>
        ScenarioBuilder.OnGeneratedMap(seed, format)
            .ForEachSide((b, side) => EstablishedBase(b, side).WithBuilding(side, Turret).WithUnits(side, CombatRobot, Defenders))
            .WithUnits(SideId.Cyan, CombatRobot, ArmySize)
            .WithGoods(SideId.Cyan, ShippedGoods.Of(wood: 200, ore: 200, crystal: 40, metal: 40, ammo: 192))
            .WithBot(SideId.Cyan);

    /// <summary>
    /// One Bot's decisions in isolation: Cyan's Bot with an established base and Goods, Orange with
    /// its HQ and opening Workers and no Bot. A test adds what triggers the decision it looks at.
    /// </summary>
    public static ScenarioBuilder BotDecisions(int seed = DefaultSeed) =>
        EstablishedBase(ScenarioBuilder.OnGeneratedMap(seed), SideId.Cyan)
            .WithGoods(SideId.Cyan, ShippedGoods.Of(wood: 200, ore: 200, crystal: 40, metal: 40, ammo: 96))
            .WithBot(SideId.Cyan);

    /// <summary>Declares <paramref name="side"/>'s opening build order done: staffed Stations and the three factories.</summary>
    public static ScenarioBuilder EstablishedBase(ScenarioBuilder builder, SideId side) => builder
        .WithStation(side, ShippedGoods.Wood, workers: 2)
        .WithStation(side, ShippedGoods.Ore, workers: 2)
        .WithStation(side, ShippedGoods.Crystal, workers: 1)
        .WithBuilding(side, MetalFactory)
        .WithBuilding(side, RobotFactory)
        .WithBuilding(side, MunitionsFactory);
}
