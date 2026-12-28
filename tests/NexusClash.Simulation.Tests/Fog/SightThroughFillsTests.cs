using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Factions;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Fog;

/// <summary>What woods and rock fields hide (<see cref="FillRecord.BlocksSight"/>), and from whom.</summary>
public sealed class SightThroughFillsTests
{
    private const SideId Cyan = SideId.Cyan;
    private const int Amount = 25;

    private static readonly FillRecord _hedge = new()
    {
        Id = new DefinitionId("hedge"),
        Good = ShippedGoods.Ore,
        FootprintCells = 3,
        Light = new(30, Amount),
        Medium = new(45, Amount),
        Dense = new(60, Amount),
        UsualDensity = FillDensity.Dense,
        SecondsToRemove = 5f,
        Returns = FillReturn.Never,
        BlocksSight = true,
        SightDepth = 4f,
    };

    private static readonly Vector3 _before = new(-0.5f, 0f, 0.5f);
    private static readonly Vector3 _behind = new(7.5f, 0f, 0.5f);

    /// <summary>A wall of pieces 3 m thick hides nothing yet, one of 6 m all that is behind it. A fill that doesn't say so blocks no sight.</summary>
    [Theory]
    [InlineData(1, true, true)]
    [InlineData(2, true, false)]
    [InlineData(2, false, true)]
    public void OneSeesAFewMetresIntoAWoodAndNothingBehindIt(int columns, bool blocksSight, bool isSeen)
    {
        Match match = NewMatch(_hedge with { BlocksSight = blocksSight });
        EntityId[] wood = Wall(match, columns);
        match.SpawnUnit(Cyan, TestMatches.Worker, _before);
        EntityId enemy = match.SpawnUnit(SideId.Orange, TestMatches.Worker, _behind);

        TestMatches.RunTicks(match, 1);

        Assert.Equal(isSeen, match.Fog.IsVisibleTo(Cyan, enemy));
        Assert.Equal(isSeen, match.Fog.CanTarget(Cyan, enemy));
        Assert.Equal(isSeen, match.Fog.CellAt(Cyan, _behind) == VisibilityState.Visible);
        Assert.Equal(VisibilityState.Visible, match.Fog.CellAt(Cyan, new Vector3(3.5f, 0f, 0.5f)));
        Assert.Equal(isSeen, match.Fog.CellAt(Cyan, new Vector3(4.5f, 0f, 0.5f)) == VisibilityState.Visible);
        Assert.True(match.Fog.IsDepositVisible(Cyan, wood[^5]));
    }

    /// <summary>
    /// Pairs anywhere between the trees and rocks of a real Map, on one level: they see each other or neither does, however the lines between them fall on the cells.
    /// </summary>
    [Theory]
    [InlineData("forest_world")]
    [InlineData("mineral_planet")]
    public void TwoOfAKindSeeEachOtherThroughTheTreesOrNeitherDoes(string world)
    {
        DefinitionId clankers = new("clankers");
        Match match = StandardMatches.Create(5, MatchFormat.OneVsOne, [clankers, clankers], environment: new DefinitionId(world), catalogue: FilledMaps.Definitions);
        MapTerrain terrain = match.Map!.Terrain;
        UnitState one = match.GetUnit(match.SpawnUnit(Cyan, TestMatches.CombatRobot, default));
        UnitState other = match.GetUnit(match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, default));
        float range = match.Definitions.GetUnit(TestMatches.CombatRobot).SightRange;
        MatchRandom random = new(9);
        int hidden = 0;
        int seen = 0;
        List<string> oneSided = [];
        while (hidden + seen < 20_000)
        {
            Vector3 from = new(((float)random.NextDouble() - 0.5f) * match.Map.Size.X, 0f, ((float)random.NextDouble() - 0.5f) * match.Map.Size.Y);
            Vector3 to = from + (SimMath.Direction((float)random.NextDouble() * MathF.Tau) * range * (0.5f + ((float)random.NextDouble() * 0.5f)));
            if (!IsOpen(from) || !IsOpen(to) || IsNearOthers(from) || terrain.LevelAt(from) != terrain.LevelAt(to) || terrain.CrossesCliffUpward(from, to) || terrain.CrossesCliffUpward(to, from))
            {
                continue;
            }

            (one.Position, other.Position) = (from, to);
            bool isSeen = match.Fog.IsVisibleTo(Cyan, other.Id);
            _ = isSeen ? seen++ : hidden++;
            if (isSeen != match.Fog.IsVisibleTo(SideId.Orange, one.Id))
            {
                oneSided.Add($"{from} and {to}");
            }
        }

        Assert.True(hidden > 500 && seen > 500, $"{hidden} hidden, {seen} seen.");
        Assert.True(oneSided.Count == 0, $"{oneSided.Count} of {hidden + seen} pairs ({hidden} hidden), such as {oneSided.FirstOrDefault()}");

        // An HQ and its Workers see for their Side too.
        bool IsNearOthers(Vector3 at) => match.Buildings.Any(hq => Vector3.Distance(hq.Position with { Y = 0f }, at) < 35f)
            || match.Units.Any(unit => unit != one && unit != other && Vector3.Distance(unit.Position with { Y = 0f }, at) < 30f);

        bool IsOpen(Vector3 at) => MathF.Abs(at.X) < match.Map.Size.X * 0.5f && MathF.Abs(at.Z) < match.Map.Size.Y * 0.5f
            && !match.Deposits.Any(piece => MathF.Abs(piece.Position.X - at.X) < piece.Footprint.X * 0.5f && MathF.Abs(piece.Position.Z - at.Z) < piece.Footprint.Y * 0.5f);
    }

    [Fact]
    public void FromHigherGroundOneLooksOverAWood()
    {
        var terrain = MapTerrain.CreateFlat(32, 32);
        for (int z = 0; z < terrain.CellsZ; z++)
        {
            for (int x = 24; x < terrain.CellsX; x++)
            {
                terrain.SetLevel(terrain.Index(x, z), 1);
            }
        }

        GeneratedMap map = new(TestMapSettings.Default, 1, 0, terrain, new Vector3(-12f, 0f, -12f), new Vector3(12f, MapTerrain.LevelHeight, 12f), []);
        Match match = new(new MatchStartSettings(MatchFormat.OneVsOne, 1) { Map = map, FogOfWar = true }, Definitions(_hedge), TestMaps.Pathfinder(terrain));
        Wall(match, columns: 2);
        EntityId below = match.SpawnUnit(Cyan, TestMatches.Worker, _before);
        EntityId above = match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(8.5f, MapTerrain.LevelHeight, 0.5f));

        TestMatches.RunTicks(match, 1);

        Assert.True(match.Fog.IsVisibleTo(SideId.Orange, below));
        Assert.False(match.Fog.IsVisibleTo(Cyan, above));
    }

    [Fact]
    public void FellingAWayOpensTheViewAtOnceAndAPieceThatComesBackClosesIt()
    {
        Match match = NewMatch(_hedge);
        EntityId[] wood = Wall(match, columns: 2);
        EntityId[] way = [.. wood.Where(id => MathF.Abs(match.GetDeposit(id).Position.Z - 0.5f) < 1f)];
        match.SpawnUnit(Cyan, TestMatches.Worker, _before);
        EntityId enemy = match.SpawnUnit(SideId.Orange, TestMatches.Worker, _behind);
        TestMatches.RunTicks(match, 2);
        Assert.False(match.Fog.IsVisibleTo(Cyan, enemy));

        Assert.All(way, id => match.ExtractFromDeposit(id, Amount));
        TestMatches.RunTicks(match, 1);
        Assert.True(match.Fog.IsVisibleTo(Cyan, enemy));
        Assert.Equal(VisibilityState.Visible, match.Fog.CellAt(Cyan, _behind));

        Assert.All(way, id => match.GetDeposit(id).Refill(Amount));
        TestMatches.RunTicks(match, 1);
        Assert.False(match.Fog.IsVisibleTo(Cyan, enemy));
        Assert.Equal(VisibilityState.Explored, match.Fog.CellAt(Cyan, _behind));
    }

    /// <summary>The dragon crosses a closed wood and looks down on it, and lands beside the trees she was sent into. A charge with a lance is a leap as well, but keeps to the ground.</summary>
    [Fact]
    public void WhoeverIsInTheAirPassesOverAWoodAndSeesOverIt()
    {
        Match match = InTheTrees(ShippedCinderhoard.Id, ShippedHeroes.Vexarra, out UnitState dragon);
        match.SpawnUnit(Cyan, TestMatches.Worker, new Vector3(9.5f, 0f, 17.5f));
        EntityId hidden = match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(8.5f, 0f, 0.5f));
        TestMatches.RunTicks(match, 1);
        Assert.False(match.Fog.IsVisibleTo(Cyan, hidden));
        TestHeroes.MustCast(match, dragon.Id, AbilitySlot.SecondCombat, new Vector3(5.4f, 0f, 9.5f));
        bool sawOver = false;
        Assert.True(TestMatches.RunUntil(match, () =>
        {
            sawOver |= dragon.IsAloft && dragon.Position.X < 6f && match.Fog.IsVisibleTo(Cyan, hidden);
            return !dragon.Forced.IsLeap;
        }, 5f));
        Assert.True(sawOver);
        Assert.InRange(dragon.Position.X, 6f, 8f);

        match = InTheTrees(ShippedCombhold.Id, ShippedHeroes.Bumble, out UnitState knight);
        EntityId enemy = match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(-1.5f, 0f, 5.5f));
        hidden = match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(7.5f, 0f, 2.5f));
        TestMatches.RunTicks(match, 1);
        TestHeroes.MustCast(match, knight.Id, AbilitySlot.FirstCombat, target: enemy);
        Assert.True(knight.Forced.IsLeap);
        Assert.False(knight.IsAloft);
        Assert.False(match.Fog.IsVisibleTo(Cyan, hidden));
    }

    /// <summary>A scout beside the target lets somebody behind the trees fire at it. The target sees it then and fires back by itself, until a while after the last shot.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhoeverFiresFromBehindTreesShowsForAWhile(bool isTurret)
    {
        MatchDefinitions rules = Definitions(_hedge);
        Match match = NewMatch(rules.With(rules: rules.Rules with { HighGroundRevealSeconds = 2f }));
        Wall(match, columns: 2);
        match.Goods.Deposit(SideId.Orange, GoodsContext.SideWide, ShippedGoods.Ammo, 10);
        EntityId target = TestCaster.Shooter(match, Cyan, _before + new Vector3(0.5f, 0f, 0f));
        EntityId shooter = isTurret ? match.AddBuilding(SideId.Orange, TestMatches.Turret, new Vector3(7f, 0f, 1f)) : TestCaster.Shooter(match, SideId.Orange, new Vector3(6.5f, 0f, 0.5f));
        TestMatches.RunTicks(match, 1);
        Assert.False(match.Fog.CanTarget(Cyan, shooter));
        Assert.False(match.Fog.CanTarget(SideId.Orange, target));

        EntityId scout = match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(-0.5f, 0f, 7.5f));
        Assert.True(TestMatches.RunUntil(match, () => match.Fog.CanTarget(Cyan, shooter), 3f));
        Assert.True(Observer.Observe(match, Viewer.Of(Cyan)).Sees(shooter));
        Assert.NotEqual(VisibilityState.Visible, match.Fog.CellAt(Cyan, new Vector3(7.5f, 0f, 0.5f)));
        TestMatches.Order(match, SideId.Orange, MatchOrder.DebugDestroy(SideId.Orange, scout));
        if (!isTurret)
        {
            Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(shooter).Hp < match.GetUnit(shooter).MaxHp, 2f));
        }

        TestMatches.Order(match, Cyan, MatchOrder.DebugDestroy(Cyan, target));
        Assert.True(match.Fog.CanTarget(Cyan, shooter));
        TestMatches.RunTicks(match, (int)(2.1f * TickRate.TicksPerSecond));
        Assert.False(match.Fog.CanTarget(Cyan, shooter));
    }

    /// <summary>A fighter whose target slips behind the trees goes on to where it saw it last, and fights it there.</summary>
    [Fact]
    public void AnAttackerFollowsATargetThatGoesOutOfSightBehindTrees()
    {
        Match match = NewMatch(_hedge);
        for (int z = -4; z <= 13; z += 3)
        {
            match.AddFill(_hedge.Id, new Vector3(1.5f, 0f, z + 0.5f), FillDensity.Dense);
            match.AddFill(_hedge.Id, new Vector3(4.5f, 0f, z + 0.5f), FillDensity.Dense);
        }

        EntityId fighter = TestCaster.Shooter(match, Cyan, new Vector3(-7.5f, 0f, -7.5f));
        EntityId target = match.SpawnUnit(SideId.Orange, TestMatches.Runner, new Vector3(3.5f, 0f, -8.5f));
        TestMatches.RunTicks(match, 1);
        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [fighter], target).Succeeded);
        Assert.True(TestOrders.Move(match, SideId.Orange, [target], new Vector3(8.5f, 0f, -0.5f)).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => !match.Fog.CanTarget(Cyan, target), 5f));
        int hp = match.GetUnit(target).Hp;

        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(target).Hp < hp, 15f), $"The fighter is at {match.GetUnit(fighter).Position}, {match.GetUnit(fighter).Weapon!.Order}, its target at {match.GetUnit(target).Position}.");
    }

    /// <summary>One that was stunned while its target slipped away and went on: where the target is by then stays hidden.</summary>
    [Fact]
    public void AnAttackerDoesNotLearnWhereItsTargetWentWhileItCouldNotLook()
    {
        Match match = NewMatch(_hedge);
        Wall(match, columns: 2);
        EntityId fighter = TestCaster.Shooter(match, Cyan, new Vector3(-9.5f, 0f, 0.5f));
        EntityId target = match.SpawnUnit(SideId.Orange, TestMatches.Runner, new Vector3(-1.5f, 0f, 0.5f));
        TestMatches.RunTicks(match, 1);
        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [fighter], target).Succeeded);
        TestMatches.RunTicks(match, 1);
        Vector3 lastSeen = match.GetUnit(target).Position;

        match.GetUnit(fighter).Conditions.Give(new UnitCondition(UnitConditionKind.Stunned, 1f), SideId.Orange);
        match.GetUnit(target).Position = new Vector3(8.5f, 0f, 8.5f);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(fighter).Weapon!.Order == CombatOrder.AttackMoving, 3f));

        Assert.InRange(Vector3.Distance(match.GetUnit(fighter).Weapon!.AttackMovePoint, lastSeen), 0f, 1f);
    }

    /// <summary>
    /// Scouts of one Side walk the ways while trees fall and come back all over the Map, most of them where nobody looks. A LAN Guest works its fog out from its views alone.
    /// </summary>
    [Fact]
    public void AGuestsFogInTheWoodsIsThatOfTheHost()
    {
        DefinitionId clankers = new("clankers");
        Match match = StandardMatches.Create(11, MatchFormat.OneVsOne, [clankers, clankers], catalogue: FilledMaps.Definitions, change: GrowingBackSoon);
        IReadOnlyList<Vector3> way = match.Map!.Fill!.Ways[0].Points;
        EntityId[] scouts = [.. Enumerable.Range(0, 6).Select(i => match.SpawnUnit(Cyan, TestMatches.CombatRobot, way[(way.Count - 1) * i / 6]))];
        DepositState[] trees = [.. match.Deposits.Where(tree => tree.Fill != null)];
        ViewFog guest = ViewFogTests.ForGuest(match, Cyan);
        MatchRandom random = new(3);
        HashSet<EntityId> fallen = [];
        int returned = 0;
        for (int tick = 0; tick < 600; tick++)
        {
            if (tick % 200 == 0)
            {
                TestOrders.Move(match, scouts, tick % 400 == 0 ? way[^3] : way[2]);
            }

            Vector3 near = match.GetUnit(scouts[tick % scouts.Length]).Position;
            DepositState tree = tick % 3 == 0 ? trees[random.Next(0, trees.Length)] : trees.Where(each => Vector3.Distance(each.Position, near) < 14f).ElementAtOrDefault(random.Next(0, 12)) ?? trees[0];
            if (tick % 60 < 25 && !tree.IsDepleted)
            {
                match.ExtractFromDeposit(tree.Id, tree.MaxYield);
                fallen.Add(tree.Id);
            }

            // The helper restores a Keyframe each second. In every other one nothing falls by hand, so its twin runs on while the trees return.
            TestMatches.RunTicks(match, 1);
            returned += trees.Count(each => !each.IsDepleted && fallen.Remove(each.Id));
            ViewFogTests.AssertSameFog(match, guest, Cyan);
        }

        Assert.True(returned > 50, $"Only {returned} trees came back.");
    }

    private static MatchDefinitions GrowingBackSoon(MatchDefinitions from) => from.With(modes:
    [
        .. from.Modes.Select(mode => mode with
        {
            DepositGrowth = new() { HealthyShare = 0.25f, RefillSeconds = 60f, SlowRefillSeconds = 60f, ReturnSeconds = 1f, ReturnShare = 0.1f, SteadySeconds = 60f },
        }),
    ]);

    /// <summary>Two walls of trees from edge to edge of the Map, and a Hero before them.</summary>
    private static Match InTheTrees(DefinitionId faction, DefinitionId hero, out UnitState unit)
    {
        Match match = TestHeroes.Match(faction, fogOfWar: true, definitions: FilledMaps.Definitions);
        for (int z = -31; z <= 29; z += 3)
        {
            match.AddFill(new DefinitionId("trees"), new Vector3(1.5f, 0f, z + 0.5f), FillDensity.Dense);
            match.AddFill(new DefinitionId("trees"), new Vector3(4.5f, 0f, z + 0.5f), FillDensity.Dense);
        }

        unit = match.GetUnit(match.SpawnUnit(Cyan, hero, new Vector3(-1.5f, 0f, 0.5f)));
        TestMatches.RunTicks(match, 1);
        return match;
    }

    /// <summary>Columns of pieces from x = 0 on, from edge to edge.</summary>
    private static EntityId[] Wall(Match match, int columns) =>
        [.. from x in Enumerable.Range(0, columns) from z in Enumerable.Range(0, 10) select match.AddFill(_hedge.Id, new Vector3(1.5f + (3f * x), 0f, -11.5f + (3f * z) - 3f), FillDensity.Dense)];

    private static MatchDefinitions Definitions(FillRecord fill) => TestMatches.Definitions().With(environments: [TestMatches.Forest with { Fills = [fill] }]);

    private static Match NewMatch(FillRecord fill) => NewMatch(Definitions(fill));

    private static Match NewMatch(MatchDefinitions definitions) => TestMatches.OnFlatGround(fogOfWar: true, definitions: definitions);
}
