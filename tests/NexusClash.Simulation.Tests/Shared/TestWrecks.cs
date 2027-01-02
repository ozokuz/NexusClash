using System;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using Xunit;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Worlds to which one kind of wreck comes (<see cref="ComingDepositsRecord"/>): 20 Ore for who takes it apart, with 7 Mana inside, and 10 Crystal for who tears it.</summary>
internal static class TestWrecks
{
    public const int Held = 20;
    public const int Found = 7;

    public static readonly FillRecord Wreck = new()
    {
        Id = new DefinitionId("test_wreck"),
        Good = ShippedGoods.Ore,
        FootprintCells = 4,
        Light = new(0, Held),
        Medium = new(0, Held),
        Dense = new(0, Held),
        UsualDensity = FillDensity.Dense,
        SecondsToRemove = 20f,
        IsGathered = true,
        Rough = new RoughYieldRecord(ShippedGoods.Crystal, 500, 4f),
    };

    public static readonly ComingDepositsRecord Rules = new()
    {
        Kinds = [new ComingKindRecord { Fill = Wreck.Id, Find = [new GoodAmount(ShippedGoods.Mana, Found)], FindSeconds = 60f, ForEachSide = 1, Weight = 1 }],
        ClearOfHq = 14f,
        Impact = new ImpactRecord(100, 100, 3),
    };

    /// <summary>Two colonies of <see cref="TestColonies"/> on flat ground in a world with such wrecks, none of which come by themselves.</summary>
    public static Match Begin(ComingDepositsRecord? rules = null, bool fogOfWar = false, DefinitionId? faction = null) => TestColonies.BeginWith(whole => With(whole, TestColonies.Mode, rules ?? Rules), faction, fogOfWar);

    /// <summary><paramref name="whole"/> with those wrecks in every world of <paramref name="mode"/> that has a fill.</summary>
    public static MatchDefinitions With(MatchDefinitions whole, DefinitionId mode, ComingDepositsRecord rules) => whole.With(
        environments: [.. whole.Environments.Select(world => world with { Modes = [.. world.Modes.Select(played => played.Mode == mode && played.Fills.Count > 0 ? played with { Fills = [.. played.Fills, Wreck], ComingDeposits = rules, Places = [], Wildlife = [] } : played)] })]);

    /// <summary>One comes down at <paramref name="place"/> and stands there.</summary>
    public static DepositState Land(Match match, Vector3 place, SideId? owner = null)
    {
        match.StageComing(0, place, 0.5f, owner);
        DepositCame came = RunToLanding(match);
        Assert.False(came.Deposit.IsNone);
        return match.GetDeposit(came.Deposit);
    }

    public static DepositCame RunToLanding(Match match, float seconds = 10f)
    {
        DepositCame? came = null;
        for (int i = 0; i < seconds * TickRate.TicksPerSecond && came == null; i++)
        {
            came = ScenarioKeyframes.Step(match).Events.OfType<DepositCame>().FirstOrDefault();
        }

        Assert.NotNull(came);
        return came;
    }

    public static EntityId[] WorkersBeside(Match match, Vector3 place, int count = 2, SideId side = SideId.Cyan) =>
        [.. Enumerable.Range(0, count).Select(i => match.SpawnUnit(side, TestColonies.WorkerOf(match), place + new Vector3(-5f, 0f, i * 2f)))];
}
