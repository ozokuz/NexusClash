using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.People;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Movement;

/// <summary>
/// An Idle Unit steps aside when a teammate needs the space (#53), but never for enemies: a
/// group gets through a one-cell gap that teammates stand Idle in, while an Idle Unit holding the
/// gap against enemies stays in it.
/// </summary>
public sealed class StepAsideTests
{
    [Theory]
    [InlineData(-4f)]
    [InlineData(-2f)]
    [InlineData(0f)]
    public void AGroupGetsThroughAOneCellGapWithTeammatesStandingIdleInIt(float startZ)
    {
        Match match = GapLayouts.WithAOneCellGap();
        EntityId[] standing = [Spawn(match, SideId.Cyan, new Vector3(-1f, 0f, 0.5f)), Spawn(match, SideId.Cyan, new Vector3(1f, 0f, 0.5f))];
        List<EntityId> group = GapLayouts.SpawnBlock(match, new Vector3(-8f, 0f, startZ), 12);
        Assert.All(standing, id => Assert.True(match.IsUnitIdle(id)));

        Assert.Equal(group.Count, TestOrders.Move(match, [.. group], new Vector3(8f, 0f, 0f)).Accepted);
        bool arrived = TestMatches.RunUntil(match, () => group.All(id => !match.GetUnit(id).Mover.IsMoving), 20f);

        Assert.True(arrived, $"after 20 s, {group.Count(id => match.GetUnit(id).Mover.IsMoving)} of {group.Count} Units were still on the way");
        Assert.All(group, id => Assert.True(match.GetUnit(id).Position.X > 2f, $"Unit {id.Value} stopped at {match.GetUnit(id).Position}, short of the gap's far end"));
    }

    [Theory]
    [InlineData(-4f)]
    [InlineData(-2f)]
    [InlineData(0f)]
    public void AnIdleUnitInAGapStaysThereWhenEnemiesPushAgainstIt(float startZ)
    {
        Match match = GapLayouts.WithAOneCellGap();
        EntityId holder = Spawn(match, SideId.Cyan, new Vector3(0f, 0f, 0.5f));
        List<EntityId> enemies = [];
        for (int i = 0; i < 8; i++)
        {
            enemies.Add(Spawn(match, SideId.Orange, new Vector3(-8f - (i % 4 * 1.2f), 0f, startZ + (i / 4 * 1.2f))));
        }

        Assert.Equal(enemies.Count, TestOrders.Move(match, [.. enemies], new Vector3(8f, 0f, 0f)).Accepted);
        TestMatches.RunTicks(match, 15 * TickRate.TicksPerSecond);

        Vector3 at = match.GetUnit(holder).Position;
        Assert.True(at.X is > -2f and < 2f && at.Z is > 0f and < 1f, $"the Idle Unit was pushed out of the gap to {at}");
    }

    [Fact]
    public void AnIdleUnitStaysWhenATouchingTeammateMovesAway()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId idle = Spawn(match, SideId.Cyan, Vector3.Zero);
        EntityId leaving = Spawn(match, SideId.Cyan, new Vector3(0.52f, 0f, 0f));

        Assert.True(TestOrders.Move(match, [leaving], new Vector3(10f, 0f, 0f)).Succeeded);
        bool steppedAside = false;
        for (int tick = 0; tick < TickRate.TicksPerSecond; tick++)
        {
            TestMatches.RunTicks(match, 1);
            steppedAside |= match.GetUnit(idle).Mover.IsSteppingAside;
        }

        Assert.False(steppedAside, "the Idle Unit stepped aside for a teammate moving away from it");
    }

    /// <summary>One that waits beside its Station until there is room for its load stands in the only way of others: it makes room like an Idle one, and unloads later.</summary>
    [Fact]
    public void AWorkerThatWaitsWithAFullLoadMakesRoomForOthers()
    {
        Match match = TestColonies.Begin(changes: "modes.long_combined.Stores.HqRoom=1");
        EntityId station = match.AddBuilding(SideId.Cyan, new DefinitionId("wood_station"), new Vector3(0.5f, 0f, 2.5f));
        match.AddBuilding(SideId.Cyan, new DefinitionId("wood_station"), new Vector3(0.5f, 0f, -1.5f));
        TestColonies.Empty(match, TestColonies.HqOf(match));
        match.StageGoods(TestColonies.HqOf(match), StoreRole.Depot, [new GoodAmount(TestColonies.Stone, 1)]);
        foreach (BuildingState full in match.Buildings.Where(building => building.Definition == new DefinitionId("wood_station")).ToArray())
        {
            match.StageGoods(full.Id, StoreRole.OutTray, match.Stores!.LimitsOf(match.Stores!.At(full.Id)!.OutTray!));
        }

        EntityId waits = match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), new Vector3(0.5f, 0f, 0.5f));
        GatheringState job = match.GetUnit(waits).Gathering!;
        (job.Station, job.Phase, job.CargoType, job.CargoAmount) = (station, GatheringPhase.MovingToStation, new DefinitionId("wood"), 1);
        match.Stores!.Note(GoodsFlow.Deposited, [new GoodAmount(new DefinitionId("wood"), 1)]);
        TestMatches.RunTicks(match, 5);
        Assert.False(match.GetUnit(waits).Mover.IsMoving);

        EntityId[] others = [.. Enumerable.Range(0, 3).Select(i => match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), new Vector3(-6f - i, 0f, 0.5f)))];
        TestOrders.Move(match, others, new Vector3(8f, 0f, 0.5f));
        Assert.True(TestMatches.RunUntil(match, () => others.All(id => match.GetUnit(id).Position.X > 2f), 15f));

        TestColonies.Empty(match, station);
        Assert.True(TestMatches.RunUntil(match, () => !match.GetUnit(waits).Gathering!.HasCargo, 15f));
    }

    /// <summary>Whoever walked out stands before a building for minutes, and would shut everybody else out of the only way past it.</summary>
    [Fact]
    public void WhoWalkedOutMakesRoomForOthers()
    {
        Match match = TestColonies.Begin();
        EntityId at = match.AddBuilding(SideId.Cyan, new DefinitionId("wood_station"), new Vector3(0.5f, 0f, 2.5f));
        match.AddBuilding(SideId.Cyan, new DefinitionId("wood_station"), new Vector3(0.5f, 0f, -1.5f));
        UnitState[] angry = [.. new[] { -0.6f, 0.5f, 1.6f }.Select(x => match.GetUnit(match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), new Vector3(x, 0f, 0.5f))))];
        Assert.All(angry, unit => unit.Protest = new ProtestState(new InterruptedWork([])) { At = at });
        TestMatches.RunTicks(match, 5);
        Assert.All(angry, unit => Assert.False(unit.Mover.IsMoving));

        EntityId[] others = [.. Enumerable.Range(0, 10).Select(i => match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), new Vector3(-6f - (i / 2), 0f, i % 2)))];
        TestOrders.Move(match, others, new Vector3(8f, 0f, 0.5f));
        bool madeWay = false;
        Assert.True(TestMatches.RunUntil(match, () =>
        {
            madeWay |= angry.Any(unit => unit.Mover.IsSteppingAside);
            Assert.DoesNotContain(angry, unit => unit.Mover is { IsMoving: true, IsSteppingAside: false });
            return others.All(id => match.GetUnit(id).Position.X > 2f);
        }, 15f));
        Assert.True(madeWay, "They only pushed it along.");
    }

    /// <summary>Spawns an unarmed Combat robot, so Units of the two Sides walk past each other without fighting.</summary>
    private static EntityId Spawn(Match match, SideId side, Vector3 at)
    {
        EntityId id = match.SpawnUnit(side, TestMatches.CombatRobot, at);
        match.SetAmmo(id, 0);
        return id;
    }
}
