using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>Push, drag and leap, cast by a test-only Hero against a Cliff, a building, the Map edge and a crowd.</summary>
public sealed class ForcedMoveTests
{
    private const float PushMetres = 6f;

    private static readonly AffectUnits _push = new(AffectedUnits.Enemies, 5f, [], [], PushMetres, 12f);
    private static readonly MagnetPull _drag = new(12f, 2f, 6f);

    /// <summary>A push far faster than any Unit walks: over a metre a tick. Avoidance brakes it before a wall, so it may stop a metre short.</summary>
    private static readonly AffectUnits _blast = _push with { PushSpeed = 40f };

    public static TheoryData<bool> Pushes => [false, true];

    [Theory]
    [MemberData(nameof(Pushes))]
    public void APushGoesStraightAwayForItsDistance(bool blast)
    {
        Match match = TestCaster.Match([blast ? _blast : _push]);
        UnitState hero = TestCaster.Spawn(match, Vector3.Zero);
        UnitState enemy = Enemy(match, new Vector3(0f, 0f, 3f));

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);
        AwaitEnd(match, enemy);

        Assert.InRange(Vector3.Distance(enemy.Position, new Vector3(0f, 0f, 3f + PushMetres)), 0f, 0.05f);
        Assert.True(match.IsUnitIdle(enemy.Id));
    }

    [Theory]
    [InlineData(-6f, -3f, false)]
    [InlineData(-6f, -3f, true)]
    [InlineData(6f, 3f, false)]
    [InlineData(6f, 3f, true)]
    public void APushEndsAtACliffFromBelowAndFromAbove(float heroX, float enemyX, bool blast)
    {
        Match match = TestCaster.Match([blast ? _blast : _push], TestElevationMaps.TwoLevelMap(withRamp: false));
        UnitState hero = TestCaster.Spawn(match, new Vector3(heroX, 0f, 10f));
        UnitState enemy = Enemy(match, new Vector3(enemyX, 0f, 10f));

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);
        AwaitEnd(match, enemy);

        Assert.InRange(enemy.Position.X * System.MathF.Sign(enemyX), 0.3f, blast ? 1.6f : 1f);
    }

    [Theory]
    [MemberData(nameof(Pushes))]
    public void APushEndsAtABuilding(bool blast)
    {
        Match match = TestCaster.Match([blast ? _blast : _push]);
        UnitState hero = TestCaster.Spawn(match, Vector3.Zero);
        UnitState enemy = Enemy(match, new Vector3(0f, 0f, 3f));
        EntityId wall = match.AddBuilding(SideId.Orange, TestMatches.Station, new Vector3(0f, 0f, 7f));

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);
        AwaitEnd(match, enemy);

        AssertOutside(match, wall, enemy);
        Assert.InRange(enemy.Position.Z, 4f, 7f);
    }

    [Theory]
    [MemberData(nameof(Pushes))]
    public void APushEndsAtTheMapEdge(bool blast)
    {
        Match match = TestCaster.Match([blast ? _blast : _push]);
        UnitState hero = TestCaster.Spawn(match, new Vector3(25f, 0f, 0f));
        UnitState enemy = Enemy(match, new Vector3(28f, 0f, 0f));

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);
        AwaitEnd(match, enemy);

        Assert.InRange(enemy.Position.X, blast ? 30f : 30.5f, 32f);
    }

    [Fact]
    public void APushIntoACrowdLeavesNobodyInsideAnother()
    {
        Match match = TestCaster.Match([_push]);
        UnitState hero = TestCaster.Spawn(match, Vector3.Zero);
        UnitState enemy = Enemy(match, new Vector3(0f, 0f, 3f));
        UnitState[] crowd = Crowd(match, new Vector3(0f, 0f, 7f));

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);
        AwaitEnd(match, enemy);
        TestHeroes.RunSeconds(match, 1f);

        AssertApart([enemy, .. crowd]);
        Assert.True(enemy.Position.Z > 4.5f);
    }

    [Fact]
    public void ADragBringsTheUnitToTheHero()
    {
        Match match = TestCaster.Match([_drag]);
        UnitState hero = TestCaster.Spawn(match, Vector3.Zero);
        UnitState enemy = Enemy(match, new Vector3(0f, 0f, 9f));

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);
        AwaitEnd(match, enemy);

        Assert.InRange(Vector3.Distance(enemy.Position, hero.Position), 0.5f, 1f);
    }

    [Theory]
    [InlineData(-5f, 5f)]
    [InlineData(5f, -5f)]
    public void ADragDoesNotCrossACliff(float heroX, float enemyX)
    {
        Match match = TestCaster.Match([_drag], TestElevationMaps.TwoLevelMap(withRamp: false));
        UnitState hero = TestCaster.Spawn(match, new Vector3(heroX, 0f, 10f));
        UnitState enemy = Enemy(match, new Vector3(enemyX, 0f, 10f));

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);
        AwaitEnd(match, enemy);

        Assert.InRange(enemy.Position.X * System.MathF.Sign(enemyX), 0.3f, 1f);
    }

    [Fact]
    public void ADragStopsAtABuildingAndAlongTheMapEdgeStaysOnTheMap()
    {
        Match match = TestCaster.Match([_drag]);
        UnitState hero = TestCaster.Spawn(match, new Vector3(31f, 0f, 0f));
        UnitState enemy = Enemy(match, new Vector3(22f, 0f, 0f));
        UnitState byTheEdge = Enemy(match, new Vector3(31.4f, 0f, 9f));
        EntityId wall = match.AddBuilding(SideId.Orange, TestMatches.Station, new Vector3(26f, 0f, 0f));

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);
        AwaitEnd(match, enemy);

        AssertOutside(match, wall, enemy);
        Assert.InRange(enemy.Position.X, 23f, 26f);
        Assert.InRange(byTheEdge.Position.X, 30f, 32f);
        Assert.InRange(Vector3.Distance(byTheEdge.Position, hero.Position), 0.5f, 1.1f);
    }

    [Fact]
    public void ADragThroughACrowdLeavesNobodyInsideAnother()
    {
        Match match = TestCaster.Match([_drag]);
        UnitState hero = TestCaster.Spawn(match, Vector3.Zero);
        UnitState enemy = Enemy(match, new Vector3(0f, 0f, 9f));
        UnitState[] crowd = Crowd(match, new Vector3(0f, 0f, 5f));

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);
        AwaitEnd(match, enemy);
        TestHeroes.RunSeconds(match, 1f);

        AssertApart([hero, enemy, .. crowd]);
        Assert.True(enemy.Position.Z < 7f);
    }

    [Fact]
    public void ALeapCrossesACliffOnlyWhenItSaysSo()
    {
        Vector3 to = new(5f, 0f, 10f);
        foreach (bool over in new[] { false, true })
        {
            Match match = TestCaster.Match([new LeapToPoint(10f, OverBuildings: false, OverCliffs: over)], TestElevationMaps.TwoLevelMap(withRamp: false));
            UnitState hero = TestCaster.Spawn(match, new Vector3(-5f, 0f, 10f));

            OrderOutcome outcome = TestHeroes.Cast(match, hero.Id, AbilitySlot.FirstCombat, to);

            Assert.Equal(over ? OrderRejection.None : OrderRejection.DestinationUnreachable, outcome.Rejection);
            AwaitEnd(match, hero);
            Assert.InRange(FlatDistance(hero.Position, over ? to : new Vector3(-5f, 0f, 10f)), 0f, 0.05f);
            Assert.Equal(over ? MapTerrain.LevelHeight : 0f, hero.Position.Y, 2);
        }
    }

    [Fact]
    public void ALeapCrossesABuildingOnlyWhenItSaysSoAndNeverLandsInOne()
    {
        foreach (bool over in new[] { false, true })
        {
            Match match = TestCaster.Match([new LeapToPoint(10f, OverBuildings: over, OverCliffs: false)]);
            UnitState hero = TestCaster.Spawn(match, Vector3.Zero);
            EntityId wall = match.AddBuilding(SideId.Orange, TestMatches.Station, new Vector3(0f, 0f, 5f));

            Assert.Equal(over ? OrderRejection.None : OrderRejection.DestinationUnreachable, TestHeroes.Cast(match, hero.Id, AbilitySlot.FirstCombat, new Vector3(0f, 0f, 10f)).Rejection);
            AwaitEnd(match, hero);
            Assert.Equal(over ? 10f : 0f, hero.Position.Z, 1);

            // At the building itself, it comes down beside it.
            Vector3 middle = match.GetBuilding(wall).Position;
            OrderOutcome onto = TestHeroes.Cast(match, hero.Id, AbilitySlot.FirstCombat, middle + new Vector3(0f, 0f, over ? 0.9f : -0.9f));
            Assert.True(onto.Succeeded);
            AwaitEnd(match, hero);
            AssertOutside(match, wall, hero);
        }
    }

    [Fact]
    public void ALeapLandsBesideWhatWasBuiltOnItsPlaceMeanwhile()
    {
        Match match = TestCaster.Match([new LeapToPoint(5f, OverBuildings: true, OverCliffs: false)]);
        UnitState hero = TestCaster.Spawn(match, Vector3.Zero);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat, new Vector3(0f, 0f, 10f));
        EntityId wall = match.AddBuilding(SideId.Orange, TestMatches.Station, new Vector3(0f, 0f, 10f));

        AwaitEnd(match, hero);

        AssertOutside(match, wall, hero);
        Assert.True(match.TrySampleNavMesh(hero.Position, 0.05f, out _));
    }

    [Fact]
    public void ALeapStaysOnTheMap()
    {
        Match match = TestCaster.Match([new LeapToPoint(10f, OverBuildings: true, OverCliffs: true)]);
        UnitState hero = TestCaster.Spawn(match, new Vector3(25f, 0f, 0f));

        Assert.False(TestHeroes.Cast(match, hero.Id, AbilitySlot.FirstCombat, new Vector3(40f, 0f, 0f)).Succeeded);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat, new Vector3(32f, 0f, 0f));
        AwaitEnd(match, hero);

        Assert.InRange(hero.Position.X, 30.5f, 32f);
    }

    [Fact]
    public void ALeapGoesOverACrowdAndLandsWhereThereIsRoom()
    {
        Match match = TestCaster.Match([new LeapToPoint(10f, OverBuildings: false, OverCliffs: false)]);
        UnitState hero = TestCaster.Spawn(match, Vector3.Zero);
        UnitState[] crowd = Crowd(match, new Vector3(0f, 0f, 8f));
        Vector3[] stood = [.. crowd.Select(unit => unit.Position)];

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat, new Vector3(0f, 0f, 8f));
        AwaitEnd(match, hero);

        Assert.Equal(stood, crowd.Select(unit => unit.Position));
        AssertApart([hero, .. crowd]);
        Assert.InRange(FlatDistance(hero.Position, new Vector3(0f, 0f, 8f)), 0.5f, 4f);
    }

    [Fact]
    public void AHeroInTheAirCannotActAndIsNotMovedByOthers()
    {
        Match match = TestCaster.Match([new LeapToPoint(5f, OverBuildings: false, OverCliffs: false), _drag]);
        UnitState hero = TestCaster.Spawn(match, Vector3.Zero);
        UnitState enemy = TestCaster.Spawn(match, new Vector3(3f, 0f, 5f), SideId.Orange);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat, new Vector3(0f, 0f, 10f));

        Assert.Equal(OrderRejection.AbilityNotReady, TestHeroes.Cast(match, hero.Id, AbilitySlot.SecondCombat).Rejection);
        Assert.Equal(OrderRejection.NothingToAffect, TestHeroes.Cast(match, enemy.Id, AbilitySlot.SecondCombat).Rejection);
        Assert.Equal(UnitConditionFlags.Leaping | UnitConditionFlags.Aloft, Observer.Observe(match, Viewer.Of(SideId.Orange)).Units.Single(unit => unit.Id == hero.Id).Conditions);
        AwaitEnd(match, hero);
        Assert.InRange(FlatDistance(hero.Position, new Vector3(0f, 0f, 10f)), 0f, 0.05f);
    }

    [Fact]
    public void AMoveGoesOnAfterAPushAndAfterALeap()
    {
        Match match = TestCaster.Match([_push, new LeapToPoint(10f, OverBuildings: false, OverCliffs: false)]);
        UnitState hero = TestCaster.Spawn(match, Vector3.Zero);
        UnitState enemy = Enemy(match, new Vector3(0f, 0f, 3f));
        Vector3 goal = new(-12f, 0f, 3f);
        Assert.True(TestOrders.Move(match, [enemy.Id], goal).Succeeded);
        Assert.True(TestOrders.Move(match, [hero.Id], new Vector3(12f, 0f, 0f)).Succeeded);

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.SecondCombat, new Vector3(0f, 0f, -8f));
        AwaitEnd(match, enemy);
        Assert.True(enemy.Position.Z > 7f);

        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(enemy.Id) && match.IsUnitIdle(hero.Id), 12f));
        Assert.InRange(FlatDistance(enemy.Position, goal), 0f, 0.7f);
        Assert.InRange(FlatDistance(hero.Position, new Vector3(12f, 0f, 0f)), 0f, 0.7f);
    }

    [Fact]
    public void AnAttackGoesOnAfterAPushUnlessItsTargetIsGone()
    {
        foreach (bool targetDies in new[] { false, true })
        {
            Match match = TestCaster.Match([_push]);
            UnitState hero = TestCaster.Spawn(match, Vector3.Zero);
            UnitState enemy = TestCaster.Spawn(match, new Vector3(0f, 0f, 3f), SideId.Orange);
            EntityId target = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(-4f, 0f, 0f));
            Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [enemy.Id], target).Succeeded);
            TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);
            if (targetDies)
            {
                match.Submit(SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, target));
            }

            AwaitEnd(match, enemy);
            Assert.Equal(!targetDies, TestCaster.HitsBy(match, enemy.Id, 5f).Length > 0);
            Assert.Equal(targetDies, match.IsUnitIdle(enemy.Id));
        }
    }

    [Fact]
    public void AWorkerPushedOffItsDepositWalksBackAndGathers()
    {
        Match match = TestCaster.Match([_push]);
        UnitState hero = TestCaster.Spawn(match, Vector3.Zero);
        EntityId station = match.AddBuilding(SideId.Orange, TestMatches.Station, new Vector3(-8f, 0f, 6f));
        match.AddDeposit(ShippedGoods.Wood, new Vector3(-4f, 0f, 3f), 100);
        UnitState worker = Enemy(match, new Vector3(-2.3f, 0f, 3f));
        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker.Id], station).Succeeded);
        TestHeroes.RunSeconds(match, 1.5f);
        int cargo = worker.Gathering!.CargoAmount;
        Assert.True(cargo > 0);

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);
        AwaitEnd(match, worker);
        Assert.Equal(cargo, worker.Gathering.CargoAmount);
        Assert.Equal(GatheringPhase.MovingToDeposit, worker.Gathering.Phase);

        TestHeroes.RunSeconds(match, 5f);
        Assert.True(worker.Gathering.CargoAmount > cargo);
    }

    [Fact]
    public void TwoRunsAndARestoredKeyframeInTheMiddleOfAPushAndAStunHashAlike()
    {
        static List<ulong> Run(bool restore)
        {
            Match match = TestCaster.Match([_push with { PushSpeed = 6f, Conditions = [new UnitCondition(UnitConditionKind.Stunned, 3f), new UnitCondition(UnitConditionKind.Armour, 9f, 40f)] }, new LeapToPoint(6f, true, true)]);
            UnitState hero = TestCaster.Spawn(match, Vector3.Zero);
            UnitState enemy = Enemy(match, new Vector3(0f, 0f, 3f));
            Crowd(match, new Vector3(0f, 0f, 8f));
            Assert.True(TestOrders.Move(match, [enemy.Id], new Vector3(-12f, 0f, 4f)).Succeeded);
            TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);
            TestHeroes.MustCast(match, hero.Id, AbilitySlot.SecondCombat, new Vector3(6f, 0f, -6f));
            TestMatches.RunTicks(match, 10);
            Assert.True(enemy.Conditions.IsStunned);
            Assert.Equal(ForcedMoveKind.Push, enemy.Forced.Kind);
            Assert.Equal(ForcedMoveKind.Leap, hero.Forced.Kind);
            if (restore)
            {
                SimulationKeyframe keyframe = match.CaptureKeyframe();
                Match twin = TestCaster.Match([.. TestCastsOf(match)]);
                twin.RestoreKeyframe(keyframe);
                match = twin;
            }

            List<ulong> hashes = [];
            for (int i = 0; i < 8 * TickRate.TicksPerSecond; i++)
            {
                match.Step();
                hashes.Add(match.ComputeStateHash());
            }

            return hashes;
        }

        List<ulong> first = Run(restore: false);
        Assert.Equal(first, Run(restore: false));
        Assert.Equal(first, Run(restore: true));
    }

    private static IEnumerable<AbilityEffect> TestCastsOf(Match match) =>
        match.Definitions.GetUnit(TestCaster.Id).Hero!.Abilities.Where(ability => ability.Kind == AbilityKind.Castable).Select(ability => ability.Effect);

    private static UnitState Enemy(Match match, Vector3 at) => match.GetUnit(match.SpawnUnit(SideId.Orange, TestMatches.Worker, at));

    /// <summary>Nine Workers of Orange, close together round <paramref name="middle"/>.</summary>
    private static UnitState[] Crowd(Match match, Vector3 middle) =>
        [.. from x in new[] { -1f, 0f, 1f } from z in new[] { -1f, 0f, 1f } select Enemy(match, middle + new Vector3(x, 0f, z))];

    /// <summary>Runs until nothing forces <paramref name="unit"/> any more, checking each tick that it is on the ground.</summary>
    private static void AwaitEnd(Match match, UnitState unit)
    {
        for (int i = 0; i < 5 * TickRate.TicksPerSecond && unit.Forced.IsActive; i++)
        {
            ScenarioKeyframes.Step(match);
            Assert.True(unit.Forced.IsLeap || match.TrySampleNavMesh(unit.Position, 0.1f, out _), $"{unit.Position} is off the walkable ground.");
        }

        Assert.False(unit.Forced.IsActive);
        Assert.True(match.TrySampleNavMesh(unit.Position, 0.1f, out _), $"{unit.Position} is off the walkable ground.");
    }

    private static void AssertOutside(Match match, EntityId building, UnitState unit)
    {
        BuildingState state = match.GetBuilding(building);
        var off = Vector3.Abs(unit.Position - state.Position);
        Assert.True(off.X >= (state.Footprint.X / 2f) - 0.01f || off.Z >= (state.Footprint.Y / 2f) - 0.01f, $"{unit.Position} is inside {state.Position}.");
    }

    private static void AssertApart(UnitState[] units)
    {
        for (int i = 0; i < units.Length; i++)
        {
            foreach (UnitState other in units.Skip(i + 1))
            {
                Assert.True(
                    FlatDistance(units[i].Position, other.Position) >= units[i].CollisionRadius + other.CollisionRadius - 0.05f,
                    $"{units[i].Position} is inside {other.Position}.");
            }
        }
    }

    private static float FlatDistance(Vector3 a, Vector3 b) => UnitMover.FlatDistance(a, b);
}
