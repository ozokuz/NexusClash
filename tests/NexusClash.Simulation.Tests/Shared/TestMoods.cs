using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Fed colonies of <see cref="TestColonies"/> with a Commons beside the HQ, and cycles as long as a test needs them.</summary>
internal static class TestMoods
{
    public static readonly DefinitionId Commons = new("commons");
    public static readonly DefinitionId Bread = new("bread");
    public static readonly DefinitionId Clothes = new("clothes");
    public static readonly DefinitionId Brandy = new("brandy");
    public static readonly DefinitionId Jewels = new("jewels");
    public static readonly DefinitionId Rations = new("rations");

    /// <summary>A colony of <paramref name="people"/> Workers at <paramref name="tier"/> that has a bed for each and 400 meals, and its Commons. A Town here doesn't ask for upgraded homes.</summary>
    public static (Match Match, EntityId Commons) Begin(int tier = LongTiers.Settlement, int people = 10, int haulers = 0, bool fogOfWar = false, params string[] changes)
    {
        Match match = TestColonies.Begin(fogOfWar: fogOfWar, haulers: haulers, tier: tier, changes: ["buildings.elaran_hq.Housing=30", "modes.long_combined.Tiers.Steps.town.Needs.1.Amount=0", .. changes]);
        for (int i = match.UnitCountOf(SideId.Cyan); i < people; i++)
        {
            TestColonies.WorkerBeside(match, TestColonies.HqOf(match), new Vector3(7f + (i % 3), 0f, i - 8f));
        }

        TestMatches.SetGoods(match, SideId.Cyan, [new GoodAmount(Rations, 400)]);
        return (match, match.AddBuilding(SideId.Cyan, Commons, new Vector3(-20f, 0f, 12f)));
    }

    public static OrderRejection SetRow(Match match, EntityId commons, DefinitionId good, bool isOn = true) =>
        TestTiers.Give(match, MatchOrder.SetShelf(SideId.Cyan, commons, good, isOn));

    /// <summary>Puts rows for <paramref name="goods"/> on the shelf with 20 of each.</summary>
    public static void Stock(Match match, EntityId commons, params DefinitionId[] goods)
    {
        foreach (DefinitionId good in goods)
        {
            SetRow(match, commons, good);
            match.StageGoods(commons, StoreRole.InTray, [new GoodAmount(good, 20)]);
        }
    }

    /// <summary>Runs <paramref name="seconds"/> of Calm, and ends the cycle with a Storm that hurt nobody.</summary>
    public static void RunCycle(Match match, float seconds = 20f)
    {
        match.StageWeather(WeatherPhase.Calm);
        TestMatches.RunTicks(match, (int)(seconds * TickRate.TicksPerSecond));
        EndCycle(match);
    }

    public static void EndCycle(Match match)
    {
        match.StageWeather(WeatherPhase.Storm, 0.05f);
        TestMatches.RunTicks(match, 2);
        Assert.Equal(WeatherPhase.Calm, match.PhaseFor(SideId.Cyan));
    }

    /// <summary>Runs on until the match has looked at the mood again.</summary>
    public static MoodStep StepOf(Match match)
    {
        TestMatches.RunTicks(match, TickRate.TicksPerSecond + 1);
        return match.MoodOf(SideId.Cyan)!.Step;
    }

    public static UnitState[] WhoWalkedOut(Match match) => [.. match.Units.Concat(match.UnitsInside).Where(unit => unit.Side == SideId.Cyan && unit.Protest != null)];

    public static MoodStep MoodStepIs(this Match match) => match.MoodOf(SideId.Cyan)!.Step;
}
