using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>A second HQ that is a colony (<see cref="FoundColony"/>), 20 m north of the first. Cyan went for Boiler Houses, so Wind and Water is closed to it.</summary>
public sealed class ColonyTests
{
    private static readonly DefinitionId _closedWay = new("wind_and_water");
    private static readonly DefinitionId _wheel = new("great_wheel");
    private static readonly DefinitionId _brickworks = new("brickworks");
    private static readonly Vector3 _there = new(-10f, 0f, 24f);
    private static readonly Vector3 _home = new(-10f, 0f, -6f);

    /// <summary>What stands nearer to the colony goes by its Tier, and the closed way is open there and nowhere else. A Guest's own game says the same from its view.</summary>
    [Fact]
    public void TheClosedWayIsOpenThereOnlyAndEverythingElseWaitsForTheTierOfTheColony()
    {
        Match match = Begin(out EntityId second);
        Assert.Equal(OrderRejection.NeedsSecondHq, Found(match, TestColonies.HqOf(match), _closedWay));
        Assert.Equal(OrderRejection.InvalidOrder, Found(match, second, new DefinitionId("convoys")));
        Assert.Equal(OrderRejection.None, Found(match, second, _closedWay));
        Assert.Equal(OrderRejection.NeedsSecondHq, Found(match, second, null));

        MatchView seen = SeenOverTheWire(match);
        BuildRights rights = match.RightsOf(SideId.Cyan);
        foreach ((DefinitionId building, Vector3 at, LockReason expected) in new[]
        {
            (_wheel, _there, LockReason.None), (_wheel, _home, LockReason.NeedsTechnology), (_brickworks, _there, LockReason.NeedsTier), (_brickworks, _home, LockReason.None),
        })
        {
            Assert.Equal(expected, match.MayMake(SideId.Cyan, building, isBuilding: true, at).Lock);
            Assert.Equal(expected, rights.Of(building, seen.ProgressAt(seen.SideOf(SideId.Cyan)!, rights, at), isBuilding: true).Lock);
        }

        Assert.True(seen.Buildings.Single(building => building.Id == second).KnowHow!.IsColony);
        Assert.Null(TestTiers.SideAsSeenBy(match, SideId.Orange).Tier!.Colony!.OpenHere);
    }

    /// <summary>It pays its own Bill and needs meals of its own, though there are enough at home; the Tier of the main HQ stays as it is.</summary>
    [Fact]
    public void ItGrowsByItsOwnBillAndItsOwnNeeds()
    {
        Match match = Begin(out EntityId second);
        match.StageSafeStorms(SideId.Cyan, 1);
        Assert.Equal(OrderRejection.None, Found(match, second, null));
        Assert.Equal(OrderRejection.None, TestTiers.Start(match, second));
        match.StageGoods(second, StoreRole.Bill, [.. match.RightsOf(SideId.Cyan).Tiers[LongTiers.Settlement].Bill.Select(line => line.Choices[0])]);
        TestTiers.Feed(match);
        TestMatches.RunTicks(match, 3 * TickRate.TicksPerSecond);
        Assert.Equal([TierNeedKind.Meals], Colony(match).Upgrade!.Needs.Where(need => !need.IsMet).Select(need => need.Kind));

        EntityId granary = match.AddBuilding(SideId.Cyan, new DefinitionId("granary"), new Vector3(-28f, 0f, 26f));
        match.StageGoods(granary, StoreRole.Larder, [new GoodAmount(new DefinitionId("rations"), 40)]);
        Assert.True(TestMatches.RunUntil(match, () => Colony(match).ClosedSeconds > 0f, 5f));
        Assert.Equal(0f, TestTiers.SideAsSeenBy(match, SideId.Cyan).Tier!.ClosedSeconds);
        Assert.True(TestMatches.RunUntil(match, () => Colony(match).Tier == LongTiers.Settlement, 100f));
        Assert.Equal(LongTiers.Capital, TestTiers.TierOf(match));
        Assert.True(match.MayMake(SideId.Cyan, _brickworks, isBuilding: true, _there).IsAllowed);
    }

    /// <summary>A lost colony leaves nothing behind but what was built. When the main HQ is lost, the colony takes over, with the higher Tier of the two.</summary>
    [Fact]
    public void TheColonyTakesOverWhenTheMainHqIsLost()
    {
        Match match = Begin(out EntityId second);
        Assert.Equal(OrderRejection.None, Found(match, second, _closedWay));
        TestTiers.Destroy(match, second);
        TestMatches.RunTicks(match, 2);
        Assert.Null(TestTiers.SideAsSeenBy(match, SideId.Cyan).Tier!.Colony);
        Assert.False(match.MayMake(SideId.Cyan, _wheel, isBuilding: true, _there).IsAllowed);

        EntityId third = TestTiers.SecondHq(match);
        Assert.Equal(OrderRejection.None, Found(match, third, null));
        TestTiers.Destroy(match, TestColonies.HqOf(match));
        TestMatches.RunTicks(match, 2);
        SideTierView tier = TestTiers.SideAsSeenBy(match, SideId.Cyan).Tier!;
        Assert.Equal((third, LongTiers.Capital - 1, null), (tier.Upgrade!.Hq, tier.Tier, tier.Colony));
    }

    /// <summary>Everybody hears what a Side does about all others, but nobody learns from it where an HQ stands that they never saw. Whoever knows it, or watches the match, is told.</summary>
    [Fact]
    public void ARivalHearsTheNewsButNotWhereItComesFromBeforeItKnowsThePlace()
    {
        Match match = Begin(out EntityId second, fogOfWar: true);
        match.Submit(SideId.Cyan, MatchOrder.FoundColony(SideId.Cyan, second, null));
        StatecraftNews founded = Assert.Single(match.Step().Events.OfType<StatecraftNews>());
        Vector3 at = match.GetBuilding(second).Position;
        Vector3 home = match.GetBuilding(TestColonies.HqOf(match)).Position;
        TickEvent[] news = [founded, new LevyCalled(match.Tick, SideId.Cyan, at, 3), new TierUpgradeBegan(match.Tick, SideId.Cyan, at, second, 1, 90), new TierUpgradeBegan(match.Tick, SideId.Cyan, home, TestColonies.HqOf(match), 1, 90)];
        Assert.Equal([default, default, default, home], HeardBy(SideId.Orange));
        Assert.Equal([at, at, at, home], HeardBy(SideId.Cyan));
        Assert.Equal([at, at, at, home], HeardBy(null));

        EntityId scout = match.SpawnUnit(SideId.Orange, TestColonies.WorkerOf(match), at + new Vector3(4f, 0f, 0f));
        TestMatches.RunTicks(match, 2);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Orange, MatchOrder.DebugDestroy(SideId.Orange, scout)).Rejection);
        TestMatches.RunTicks(match, 2);
        Assert.Equal([at, at, at, home], HeardBy(SideId.Orange));

        Vector3[] HeardBy(SideId? side) => [.. Observer.FilterEvents(news, null, match, side is SideId seat ? Viewer.Of(seat) : Viewer.Spectator).Select(heard => heard.Position)];
    }

    private static Match Begin(out EntityId second, bool fogOfWar = false)
    {
        Match match = TestColonies.Begin(fogOfWar: fogOfWar);
        match.StageTechnologies(SideId.Cyan, new DefinitionId("daughter_colony"), new DefinitionId("boiler_houses"));
        second = TestTiers.SecondHq(match);
        TestMatches.RunTicks(match, 2);
        return match;
    }

    private static OrderRejection Found(Match match, EntityId hq, DefinitionId? open) => TestTiers.Give(match, MatchOrder.FoundColony(SideId.Cyan, hq, open));

    private static SideTierView Colony(Match match) => TestTiers.SideAsSeenBy(match, SideId.Cyan).Tier!.Colony!;

    private static MatchView SeenOverTheWire(Match match)
    {
        using PacketWriter writer = new();
        MatchViewCodec.Write(writer, Observer.Observe(match, Viewer.Of(SideId.Cyan)));
        using PacketReader reader = new(writer.ToArray());
        return MatchViewCodec.Read(reader);
    }
}
