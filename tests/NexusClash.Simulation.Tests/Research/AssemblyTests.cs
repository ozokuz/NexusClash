using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>The Assembly (<see cref="CallAssembly"/>): Cyan and Lime are players, one of them a Guest maybe, Orange is a Bot, and Magenta loses its HQ.</summary>
public sealed class AssemblyTests
{
    private static readonly DefinitionId _table = new("assembly_table");
    private static readonly DefinitionId _food = new("shared_food");
    private static readonly DefinitionId _roads = new("safe_roads");
    private static readonly DefinitionId _shunned = new("no_trade");

    /// <summary>One vote each, the Bot's too, and none for whoever is Defeated before the count. The law then holds for all: people of a Side without food eat with another.</summary>
    [Fact]
    public void ALawNeedsMoreYesThanNoOfThoseWhoStillPlayAndHoldsForAll()
    {
        (Match match, EntityId table) = Begin();
        MatchRunner runner = new(match, [new MatchBot(SideId.Orange)], record: false);
        Assert.Equal(OrderRejection.NoVoteNow, Vote(match, SideId.Lime, isYes: true));
        Assert.Equal(OrderRejection.None, Call(match, table, _food));
        Assert.Equal(OrderRejection.None, Vote(match, SideId.Magenta, isYes: false));
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Magenta, MatchOrder.DebugDestroy(SideId.Magenta, HqOf(match, SideId.Magenta))).Rejection);
        runner.Run(2 * TickRate.TicksPerSecond);
        Assert.True(match.IsDefeated(SideId.Magenta));
        Assert.Equal([SideId.Cyan, SideId.Orange], Seen(match).Votes.Select(vote => vote.Side));

        // It has food enough and gives none away.
        Assert.False(Seen(match).Votes[1].IsYes);
        Assert.Equal(OrderRejection.None, Vote(match, SideId.Lime, isYes: true));
        runner.Run(2 * TickRate.TicksPerSecond);
        Assert.Equal((null, _food), (Seen(match).Open, Seen(match).Law?.Law));
        Assert.Equal(OrderRejection.AlreadyThisCycle, Call(match, table, _roads));

        EntityId guest = match.SpawnUnit(SideId.Lime, TestColonies.WorkerOf(match), match.GetBuilding(HqOf(match, SideId.Cyan)).Position + new Vector3(0f, 0f, 6f));
        match.GetUnit(guest).TicksToMeal = 1;
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(guest).TicksToMeal > TickRate.TicksPerSecond, 30f));
    }

    /// <summary>The hungry walk to no table their Team never saw, which would show where it is.</summary>
    [Fact]
    public void NobodyFindsATableThatTheirTeamDoesNotKnow()
    {
        (Match match, EntityId table) = Begin(fogOfWar: true);
        Assert.Equal(OrderRejection.None, Call(match, table, _food));
        foreach (SideId side in new[] { SideId.Orange, SideId.Lime, SideId.Magenta })
        {
            Assert.Equal(OrderRejection.None, Vote(match, side, isYes: true));
        }

        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.NotNull(Seen(match).Law);

        // Everybody knows the HQs of Capitals, so there is food only in a Granary of Cyan's.
        EntityId granary = match.AddBuilding(SideId.Cyan, new DefinitionId("granary"), new Vector3(-28f, 0f, -14f));
        match.StageGoods(granary, StoreRole.Larder, [new GoodAmount(new DefinitionId("bread"), 20)]);
        foreach (SideId side in MatchFormats.Sides(MatchFormat.FreeForAllFour))
        {
            TestColonies.Empty(match, HqOf(match, side));
        }

        UnitState hungry = match.GetUnit(match.SpawnUnit(SideId.Lime, TestColonies.WorkerOf(match), match.GetBuilding(HqOf(match, SideId.Lime)).Position + new Vector3(0f, 0f, -6f)));
        hungry.TicksToMeal = 1;
        TestMatches.RunTicks(match, 10 * TickRate.TicksPerSecond);
        Assert.Null(hungry.NeedTrip);

        match.SpawnUnit(SideId.Lime, TestColonies.WorkerOf(match), match.GetBuilding(granary).Position + new Vector3(0f, 0f, 6f));
        Assert.True(TestMatches.RunUntil(match, () => hungry.NeedTrip?.At == granary, 10f));
    }

    /// <summary>As many against it as for it are not enough, and a Bot says no to a law against itself. Whoever calls a vote says yes with that.</summary>
    [Fact]
    public void ATieIsNoLaw()
    {
        (Match match, EntityId table) = Begin();
        MatchRunner runner = new(match, [new MatchBot(SideId.Orange)], record: false);
        Assert.Equal(OrderRejection.InvalidOrder, Call(match, table, _shunned));
        Assert.Equal(OrderRejection.None, Call(match, table, _shunned, SideId.Orange));
        runner.Run(50 * TickRate.TicksPerSecond);
        Assert.Equal((null, null), (Seen(match).Open, Seen(match).Law));
    }

    /// <summary>Nothing keeps a Side from breaking a law, but all hear of it, once for a while, and trust it less. The law ends with the next Storm.</summary>
    [Fact]
    public void WhoeverBreaksALawLosesItsWordAndTheStormEndsIt()
    {
        (Match match, EntityId table) = Begin();
        Assert.Equal(OrderRejection.None, Call(match, table, _roads));
        Assert.Equal(OrderRejection.None, Vote(match, SideId.Lime, isYes: true));
        Assert.Equal(OrderRejection.None, Vote(match, SideId.Orange, isYes: false));
        Assert.Equal(OrderRejection.None, Vote(match, SideId.Magenta, isYes: false));
        Assert.Equal(OrderRejection.None, Vote(match, SideId.Magenta, isYes: true));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.Equal(_roads, Seen(match).Law?.Law);

        EntityId depot = match.AddBuilding(SideId.Orange, TestColonies.Depot, new Vector3(0f, 0f, 4f));
        EntityId cart = match.AddCart(SideId.Orange, depot);
        EntityId robber = match.SpawnUnit(SideId.Lime, TestWatches.FighterOf(match), new Vector3(0f, 0f, 9f));
        TestMatches.RunTicks(match, 2);
        Assert.True(TestOrders.Submit(match, MatchOrderKind.Attack, SideId.Lime, [robber], cart).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => Seen(match).Breaches.Count > 0, 20f));
        TestMatches.RunTicks(match, 3 * TickRate.TicksPerSecond);
        Assert.Equal([new BreachView(SideId.Lime, 1)], Seen(match).Breaches);
        Assert.True(match.Distrusts(SideId.Cyan, SideId.Lime));
        Assert.False(match.Distrusts(SideId.Lime, SideId.Cyan));

        match.StageWeather(WeatherPhase.Storm, 30f);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.Null(Seen(match).Law);
        Assert.Equal(OrderRejection.NoVoteNow, Call(match, table, _food));
    }

    /// <summary>A post by the road and whoever pulls a Cart are under the law for the roads too, from the first hit.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHitOnAPostOrAPullerBreaksTheLawForTheRoads(bool isPuller)
    {
        (Match match, EntityId west, EntityId east, EntityId cart) = TestCarts.TwoDepots();
        match.StageTier(SideId.Cyan, LongTiers.Capital);
        match.StageTechnologies(SideId.Cyan, new DefinitionId("the_assembly"));
        Assert.Equal(OrderRejection.None, Call(match, match.AddBuilding(SideId.Cyan, _table, new Vector3(-16f, 0f, -20f)), _roads));
        Assert.Equal(OrderRejection.None, Vote(match, SideId.Orange, isYes: true));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        EntityId target = match.AddBuilding(SideId.Cyan, new DefinitionId("waystation"), new Vector3(4f, 0f, 20f));
        if (isPuller)
        {
            TestCarts.Draw(match, west, east, TestCarts.Wood);
            Assert.True(TestMatches.RunUntil(match, () => TestCarts.CartOf(match, cart) is { IsOnRoad: true, Load: not null }, 60f));
            target = TestCarts.CartOf(match, cart).Puller;
        }

        AssemblyView Known() => Observer.Observe(match, Viewer.Of(SideId.Orange)).Assembly!;
        Assert.Equal((_roads, 0), (Known().Law!.Law, Known().Breaches.Count));
        EntityId robber = match.SpawnUnit(SideId.Orange, TestWatches.FighterOf(match), new Vector3(isPuller ? 12f : 4f, 0f, isPuller ? 17f : 26f));
        TestMatches.RunTicks(match, 2);
        Assert.True(TestOrders.Submit(match, MatchOrderKind.Attack, SideId.Orange, [robber], target).Succeeded);

        Assert.True(TestMatches.RunUntil(match, () => Known().Breaches.Count > 0, 10f));
        Assert.True(isPuller ? match.GetUnit(target).IsAlive : match.GetBuilding(target).Side == SideId.Cyan);
    }

    /// <summary>A Keyframe under a law that lets people dig on brings back a Worker that stands idle as it stood, though there would be work for it by now.</summary>
    [Fact]
    public void AKeyframeUnderALawSetsNobodyToWork()
    {
        (Match match, EntityId table) = Begin();
        BuildingRecord station = match.FactionOf(SideId.Cyan).Buildings.Select(match.Definitions.GetBuilding).First(building => building.StationGood != null);
        match.AddDeposit(station.StationGood!.Value, new Vector3(0f, 0f, 36f), 100);
        Assert.Equal(OrderRejection.None, Call(match, table, new DefinitionId("dig_on")));
        Assert.Equal(OrderRejection.None, Vote(match, SideId.Lime, isYes: true));
        Assert.Equal(OrderRejection.None, Vote(match, SideId.Orange, isYes: true));
        Assert.Equal(OrderRejection.None, Vote(match, SideId.Magenta, isYes: true));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.NotNull(Seen(match).Law);

        EntityId worker = match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), new Vector3(0f, 0f, 6f));
        match.GetUnit(worker).Gathering!.Station = match.AddBuilding(SideId.Cyan, station.Id, new Vector3(0f, 0f, 0f));
        match.AddDeposit(station.StationGood!.Value, new Vector3(0f, 0f, 12f), 100);

        (Match resumed, _) = Begin();
        resumed.RestoreKeyframe(match.CaptureKeyframe());
        Assert.Equal(GatheringPhase.Idle, resumed.GetUnit(worker).Gathering!.Phase);
        Assert.Equal(match.ComputeStateHash(), resumed.ComputeStateHash());
    }

    private static EntityId HqOf(Match match, SideId side) => match.Buildings.Single(building => building.Side == side && building.Definition == match.FactionOf(side).Hq).Id;

    private static OrderRejection Call(Match match, EntityId table, DefinitionId law, SideId? named = null) =>
        TestMatches.Order(match, SideId.Cyan, MatchOrder.CallAssembly(SideId.Cyan, table, law, named)).Rejection;

    private static OrderRejection Vote(Match match, SideId side, bool isYes) => TestMatches.Order(match, side, MatchOrder.Vote(side, isYes)).Rejection;

    private static AssemblyView Seen(Match match) => Observer.Observe(match, Viewer.Of(SideId.Lime)).Assembly!;

    private static (Match Match, EntityId Table) Begin(bool fogOfWar = false)
    {
        EnvironmentRecord world = ShippedDefinitions.Create().EnvironmentOrDefault(TestColonies.ForestWorld).PlayedIn(TestColonies.Mode);
        MatchStartSettings settings = new(MatchFormat.FreeForAllFour, 7) { Mode = TestColonies.Mode, Environment = world.Id, Factions = [.. Enumerable.Repeat(ShippedElarans.Id, 4)], FogOfWar = fogOfWar, MapSize = new Vector2(80f, 80f) };
        Match match = new(settings, ShippedDefinitions.Create().ReachableBy([ShippedElarans.Id], world.RawResources.Select(raw => raw.Good), TestColonies.Mode, world), TestMaps.FlatPathfinder(80, 80));
        SideId[] sides = [.. MatchFormats.Sides(MatchFormat.FreeForAllFour)];
        for (int i = 0; i < sides.Length; i++)
        {
            match.StageTier(sides[i], LongTiers.Capital);
            EntityId hq = match.AddBuilding(sides[i], match.FactionOf(sides[i]).Hq, new Vector3(i % 2 == 0 ? -28f : 28f, 0f, i < 2 ? -28f : 28f));
            if (sides[i] is SideId.Cyan or SideId.Orange)
            {
                match.StageGoods(hq, StoreRole.Depot, [new GoodAmount(new DefinitionId("bread"), 60)]);
            }
        }

        match.StageTechnologies(SideId.Cyan, new DefinitionId("the_assembly"));
        EntityId table = match.AddBuilding(SideId.Cyan, _table, new Vector3(-16f, 0f, -28f));
        TestMatches.RunTicks(match, 2);
        return (match, table);
    }
}
