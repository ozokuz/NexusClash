using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Victory;
using Xunit;

namespace NexusClash.Simulation.Tests.Replays;

/// <summary>Casts on a Unit, on an enemy building and with a choice go into a Replay and come out of it as they were.</summary>
public sealed class CastReplayTests
{
    private const int HashInterval = 15;

    private static readonly AbilityRecord[] _casts =
    [
        TargetCaster.Cast(TargetCaster.Haste, AbilityTargeting.FriendlyUnit, AbilityTargetLimits.NoHeroes),
        TargetCaster.Cast(TargetCaster.Drag, AbilityTargeting.EnemyUnit),
        TargetCaster.Cast(TargetCaster.Halt, AbilityTargeting.EnemyBuilding),
        TargetCaster.Cast(new PiercingLine(1f, 20, 8f, ShippedGoods.Mana, 12, 3f, 0f), AbilityTargeting.EnemyUnit) with { Choices = [0.25f, 0.5f, 1f] },
    ];

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ACastPlaysBackInSync(int index)
    {
        (Match match, MatchOrder order) = Stage(_casts[index]);
        MatchRunner runner = new(match, [], hashIntervalTicks: HashInterval);
        runner.Run(3);
        match.Submit(SideId.Cyan, order);
        Assert.Equal(OrderRejection.None, runner.Step().Outcomes[0].Rejection);
        runner.Run(4 * HashInterval);
        ReplayHeader header = new(SimulationVersion.Current, MapGenerator.Version, "test", 0, [], match.Tick, false, null, MatchEndReason.None);

        Replay replay = ReplayCodec.Decode(ReplayCodec.Encode(runner.Recorder!.Finish(header)));

        MatchOrder read = Assert.Single(replay.Orders).Order;
        Assert.Equal((order.Slot, order.Target, order.Choice), (read.Slot, read.Target, read.Choice));
        ReplayPlayback playback = new(replay, Stage(_casts[index]).Match);
        playback.PlayToEnd();
        Assert.False(playback.IsOutOfSync);
        Assert.Equal(replay.Hashes.Count, playback.VerifiedHashCount);
        Assert.Equal(match.ComputeStateHash(), playback.Match.ComputeStateHash());
    }

    /// <summary>A caster with something of each kind around it, the same each time, and the Order that casts on what <paramref name="cast"/> takes.</summary>
    private static (Match Match, MatchOrder Order) Stage(AbilityRecord cast)
    {
        Match match = TestHeroes.Match(ShippedElarans.Id, definitions: TargetCaster.With(cast));
        match.Goods.Deposit(SideId.Cyan, GoodsContext.SideWide, [new GoodAmount(ShippedGoods.Mana, 40)]);
        EntityId hero = match.SpawnUnit(SideId.Cyan, TargetCaster.Id, Vector3.Zero);
        EntityId friend = match.SpawnUnit(SideId.Cyan, ShippedElarans.Guard, new Vector3(-3f, 0f, 0f));
        EntityId enemy = match.SpawnUnit(SideId.Orange, ShippedHeroes.Bulwark, new Vector3(6f, 0f, 0f));
        EntityId building = match.AddBuilding(SideId.Orange, new DefinitionId("metal_factory"), new Vector3(0f, 0f, 7f));
        EntityId target = cast.Targeting switch
        {
            AbilityTargeting.FriendlyUnit => friend,
            AbilityTargeting.EnemyUnit => enemy,
            _ => building,
        };
        return (match, MatchOrder.CastAbility(SideId.Cyan, hero, AbilitySlot.FirstCombat, target: target, choice: cast.Choices.Count > 0 ? 2 : 0));
    }
}
