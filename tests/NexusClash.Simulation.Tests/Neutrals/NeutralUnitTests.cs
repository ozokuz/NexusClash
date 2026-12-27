using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades.Ruins;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Victory;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Neutrals;

/// <summary>What belongs to nobody: who sees it, who fights it, who may order it, and that it plays back.</summary>
public sealed class NeutralUnitTests
{
    private static readonly Vector3 _west = new(-12f, 0f, 0f);
    private static readonly Vector3 _east = new(12f, 0f, 0f);

    [Fact]
    public void NeutralUnitsAndBuildingsShowUnderTheFogAndReachAGuest()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _west);
        EntityId near = match.SpawnNeutral(TestMatches.CombatRobot, _west + new Vector3(4f, 0f, 0f), NeutralGoal.Wander(1f, 5f));
        EntityId far = match.SpawnNeutral(TestMatches.CombatRobot, _east, NeutralGoal.Stand());
        EntityId turret = match.AddBuilding(SideId.Neutral, TestMatches.Turret, _west + new Vector3(0f, 0f, 5f));
        match.Fog.Refresh();

        MatchView view = OverLan(Observer.Observe(match, Viewer.Of(SideId.Cyan)));
        MatchView spectated = OverLan(Observer.Observe(match, Viewer.Spectator));

        Assert.True(view.TryGetUnit(near, out UnitView seen));
        Assert.Equal((SideId.Neutral, NeutralGoalKind.Wander), (seen.Side, seen.Goal));
        Assert.Null(seen.Detail);
        Assert.False(view.TryGetUnit(far, out _));
        Assert.True(view.TryGetBuilding(turret, out BuildingView building));
        Assert.Equal(SideId.Neutral, building.Side);
        Assert.True(spectated.TryGetUnit(far, out _));
        Assert.DoesNotContain(spectated.Sides, side => side.Side == SideId.Neutral);
    }

    [Fact]
    public void NobodyFightsANeutralUnitUnaskedUntilItAttacksTheirTeam()
    {
        Match match = TestMatches.OnFlatGround();
        UnitState own = Armed(match, SideId.Cyan, Vector3.Zero);
        UnitState peaceful = match.GetUnit(match.SpawnNeutral(TestMatches.CombatRobot, new Vector3(4f, 0f, 2f), NeutralGoal.Retaliate(10f)));
        TestMatches.RunTicks(match, 2 * TickRate.TicksPerSecond);
        Assert.Equal(peaceful.MaxHp, peaceful.Hp);

        UnitState guard = match.GetUnit(match.SpawnNeutral(TestMatches.CombatRobot, new Vector3(4f, 0f, -2f), NeutralGoal.Guard(8f, 10f)));
        Assert.True(TestMatches.RunUntil(match, () => guard.Hp < guard.MaxHp, 5f));
        Assert.True(own.Hp < own.MaxHp);
        Assert.Equal(peaceful.MaxHp, peaceful.Hp);
    }

    [Fact]
    public void ANeutralTurretNeedsNoAmmoAndShootsOnlyWhoAttacksWhatIsNeutral()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId turret = match.AddBuilding(SideId.Neutral, TestMatches.Turret, Vector3.Zero);
        UnitState visitor = Armed(match, SideId.Cyan, new Vector3(5f, 0f, 0f));
        TestMatches.RunTicks(match, 3 * TickRate.TicksPerSecond);
        Assert.Equal(visitor.MaxHp, visitor.Hp);

        TestOrders.For(match, MatchOrderKind.Attack, [visitor.Id], turret);

        Assert.True(TestMatches.RunUntil(match, () => visitor.Hp < visitor.MaxHp, 3f));
    }

    [Fact]
    public void EveryShippedUnitAndBuildingThatNeedsNoSideStandsAndFallsAsNeutral()
    {
        MatchDefinitions definitions = TestDamage.WithAttackers(ShippedDefinitions.Create());
        // One that plants something or blows up a rock is gone once it is finished: nothing of it stands.
        foreach (BuildingRecord record in definitions.Buildings.Where(building => !building.IsHq && building.HeroHome == null && building.Plants == null && building.KnowHow?.RockCharge == null))
        {
            Match match = TestMatches.OnFlatGround(definitions: definitions);
            EntityId building = match.AddBuilding(SideId.Neutral, record.Id, Vector3.Zero);
            if (record.Ruin is Rebuilt)
            {
                // Whoever brings a woken Ruin down has it.
                TestDamage.QueueDestroy(match, building, by: SideId.Cyan);
                TestMatches.RunTicks(match, 2);
                Assert.Equal(SideId.Cyan, match.GetBuilding(building).Side);
                continue;
            }

            Fell(match, building);
        }

        foreach (UnitRecord record in definitions.Units.Where(unit => unit.Hero == null))
        {
            Match match = TestMatches.OnFlatGround(definitions: definitions);
            Fell(match, match.SpawnNeutral(record.Id, Vector3.Zero, NeutralGoal.Guard(8f, 10f)));
        }

        static void Fell(Match match, EntityId neutral)
        {
            TestMatches.RunTicks(match, TickRate.TicksPerSecond);
            OverLan(Observer.Observe(match, Viewer.Spectator));
            TestDamage.Destroy(match, neutral, by: SideId.Cyan);
            TestMatches.RunTicks(match, 2);
        }
    }

    [Fact]
    public void EveryShippedHeroCanHitANeutralUnitAndANeutralBuilding()
    {
        MatchDefinitions definitions = ShippedDefinitions.Create();
        foreach (UnitRecord record in definitions.Units.Where(unit => unit.Hero != null && unit.Weapon != null))
        {
            Match match = TestMatches.OnFlatGround(definitions: definitions);
            UnitState hero = match.GetUnit(match.SpawnUnit(SideId.Cyan, record.Id, Vector3.Zero));
            EntityId unit = match.SpawnNeutral(TestMatches.CombatRobot, new Vector3(2f, 0f, 0f), NeutralGoal.Stand());
            EntityId building = match.AddBuilding(SideId.Neutral, TestMatches.Turret, new Vector3(-4f, 0f, 0f));
            foreach (EntityId target in new[] { unit, building })
            {
                TestOrders.For(match, MatchOrderKind.Attack, [hero.Id], target);
                Assert.True(TestMatches.RunUntil(match, () => HasBeenHit(match, target), 10f), $"{record.Id} did not hit {target}.");
            }
        }

        static bool HasBeenHit(Match match, EntityId target) => match.TryGetUnit(target, out UnitState unit)
            ? unit.Hp < unit.MaxHp
            : !match.TryGetBuilding(target, out BuildingState building) || building.Hp < building.MaxHp;
    }

    [Fact]
    public void NobodyMayOrderNeutralUnitsOrIssueOrdersAsNeutral()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId unit = match.SpawnNeutral(TestMatches.CombatRobot, Vector3.Zero, NeutralGoal.Stand());

        EntityId target = match.SpawnUnit(SideId.Orange, TestMatches.Worker, _east);
        OrderOutcome byASide = TestMatches.Order(match, SideId.Cyan, MatchOrder.ForUnits(MatchOrderKind.Attack, SideId.Cyan, [unit], target));
        OrderOutcome asNeutral = TestMatches.Order(match, SideId.Neutral, MatchOrder.ForUnits(MatchOrderKind.Attack, SideId.Neutral, [unit], target));
        OrderOutcome pretending = TestMatches.Order(match, SideId.Cyan, MatchOrder.ForUnits(MatchOrderKind.Attack, SideId.Neutral, [unit], target));

        Assert.All([byASide, asNeutral, pretending], outcome => Assert.Equal(0, outcome.Accepted));
    }

    [Fact]
    public void TheEventSeedChangesWhatNeutralUnitsDoAndAReplayKeepsIt()
    {
        MatchRunner first = PlayWanderers(eventSeed: 1);
        MatchRunner other = PlayWanderers(eventSeed: 2);
        Assert.NotEqual(first.Match.ComputeStateHash(), other.Match.ComputeStateHash());
        Assert.NotEqual(first.Match.Units.Select(unit => unit.Position), other.Match.Units.Select(unit => unit.Position));

        first.Recorder!.RecordFinalHash();
        ReplayHeader header = new(SimulationVersion.Current, MapGenerator.Version, "test", 0, [], first.Match.Tick, false, null, MatchEndReason.None);
        Replay replay = ReplayCodec.Decode(ReplayCodec.Encode(first.Recorder.Finish(header)));
        ReplayPlayback playback = new(replay, Wanderers(replay.Header.EventSeed));
        playback.PlayToEnd();

        Assert.False(playback.IsOutOfSync);
        Assert.Equal(first.Match.ComputeStateHash(), playback.Match.ComputeStateHash());
        Assert.Throws<InvalidOperationException>(() => new ReplayPlayback(replay, Wanderers(eventSeed: 2)));
    }

    [Fact]
    public void ABotLeavesAPeacefulNeutralUnitAloneAndFightsOneThatAttacksIt()
    {
        (int peaceful, _) = PlayBotBeside(NeutralGoal.Stand());
        (int hostile, bool alive) = PlayBotBeside(NeutralGoal.Guard(20f, 30f));

        Assert.Equal(0, peaceful);
        Assert.True(hostile > 0 || !alive, "The Bot let itself be shot at.");
    }

    /// <summary>A Bot with armed Units next to a neutral one that follows <paramref name="goal"/>: the damage that one took, and whether it lives.</summary>
    private static (int Damage, bool Alive) PlayBotBeside(NeutralGoal goal)
    {
        Match match = BotMatches.CreateMatch(seed: 7);
        Vector3 hq = match.GetBuilding(match.StartingHqOf(SideId.Cyan)).Position;
        var inward = Vector3.Normalize(new Vector3(-hq.X, 0f, -hq.Z));
        for (int i = 0; i < 3; i++)
        {
            Armed(match, SideId.Cyan, match.Map!.Terrain.OnGround(hq + (inward * (6f + i))));
        }

        UnitState neutral = match.GetUnit(match.SpawnNeutral(TestMatches.CombatRobot, match.Map!.Terrain.OnGround(hq + (inward * 11f)), goal));
        new MatchRunner(match, [new Simulation.Bot.MatchBot(SideId.Cyan)]).Run(30 * TickRate.TicksPerSecond);
        return (neutral.MaxHp - neutral.Hp, neutral.IsAlive);
    }

    private static Match Wanderers(int eventSeed)
    {
        Match match = TestMatches.OnFlatGround(eventSeed: eventSeed);
        match.SpawnNeutral(TestMatches.CombatRobot, _west, NeutralGoal.Wander(4f, 0.5f));
        match.SpawnNeutral(TestMatches.Worker, _east, NeutralGoal.Wander(4f, 0.5f));
        return match;
    }

    private static MatchRunner PlayWanderers(int eventSeed)
    {
        MatchRunner runner = new(Wanderers(eventSeed), []);
        runner.Run(20 * TickRate.TicksPerSecond);
        return runner;
    }

    private static UnitState Armed(Match match, SideId side, Vector3 at)
    {
        UnitState unit = match.GetUnit(match.SpawnUnit(side, TestMatches.CombatRobot, at));
        match.SetAmmo(unit.Id, unit.Weapon!.MagazineCapacity);
        return unit;
    }

    private static MatchView OverLan(MatchView view)
    {
        MatchView decoded = MatchSnapshot.Decode(MatchSnapshot.Encode(view, [])).View;
        Assert.Equal(view with { Fog = null }, decoded);
        return decoded;
    }
}
