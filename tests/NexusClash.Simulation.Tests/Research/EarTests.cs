using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Statecraft;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>Ears (<see cref="BuyEars"/>): a rival's building tells what goes on in it for as long as somebody pays, and what its owner wants once that has found out.</summary>
public sealed class EarTests
{
    private static readonly DefinitionId _ears = new("paid_ears");

    [Fact]
    public void AnEarTellsWhatGoesOnOutOfSightUntilNobodyPays()
    {
        (Match match, EntityId mill) = Begin();
        LookAway(match, mill);
        match.StageGoods(mill, StoreRole.OutTray, [new GoodAmount(TestColonies.Planks, 3)]);

        EarView ear = Assert.Single(EarsOf(match, SideId.Cyan));

        Assert.True(SeenBy(match, SideId.Cyan).Buildings.Single(building => building.Id == mill).IsRemembered);
        Assert.Equal(3, ear.News!.Stores[TestColonies.Planks]);
        Assert.Equal(match.GetBuilding(mill).AutomaticFactory!.Recipe, ear.News.Makes);
        Assert.Empty(EarsOf(match, SideId.Orange));

        TakeAll(match, TestColonies.Planks);
        TestResearch.Run(match, Rule(match).EverySeconds + 1);
        Assert.Empty(EarsOf(match, SideId.Cyan));
    }

    /// <summary>What its owner has it say comes from that alone, so neither the truth nor the lie gives itself away, not to a Guest either.</summary>
    [Fact]
    public void AFoundEarSaysWhatItsOwnerWantsAndNobodyIsTold()
    {
        (Match match, EntityId mill) = Begin();
        LookAway(match, mill);
        match.StageGoods(mill, StoreRole.OutTray, [new GoodAmount(TestColonies.Planks, 3)]);
        EarView before = Assert.Single(EarsOf(match, SideId.Cyan));

        Assert.True(TestMatches.Order(match, SideId.Orange, MatchOrder.SearchForEars(SideId.Orange, mill)).Succeeded);
        Assert.Equal(before, Assert.Single(EarsOf(match, SideId.Cyan)));
        Assert.Null(Assert.Single(EarsOf(match, SideId.Orange)).News);

        Assert.True(TestMatches.Order(match, SideId.Orange, MatchOrder.TellEar(SideId.Orange, mill, SideId.Cyan, new EarStory(EarStoryKind.Good, TestColonies.Stone, 40))).Succeeded);

        EarView lied = Assert.Single(EarsOf(match, SideId.Cyan));
        Assert.Equal([new GoodAmount(TestColonies.Stone, 40)], lied.News!.Stores);
        Assert.Null(lied.Story);
        Assert.Equal(EarStoryKind.Good, Assert.Single(EarsOf(match, SideId.Orange)).Story!.Kind);
    }

    /// <summary>Who buys or takes a building finds nobody in it by that, and what the last owner had an ear say is forgotten.</summary>
    [Fact]
    public void AFoundEarIsHiddenAgainFromTheNextOwner()
    {
        (Match match, EntityId mill) = Begin();
        Assert.True(TestMatches.Order(match, SideId.Orange, MatchOrder.SearchForEars(SideId.Orange, mill)).Succeeded);
        Assert.True(TestMatches.Order(match, SideId.Orange, MatchOrder.TellEar(SideId.Orange, mill, SideId.Cyan, new EarStory(EarStoryKind.Nothing))).Succeeded);

        match.ChangeOwner(match.GetBuilding(mill), SideId.Cyan);
        match.ChangeOwner(match.GetBuilding(mill), SideId.Orange);

        Assert.Empty(EarsOf(match, SideId.Orange));
        Assert.Equal(match.GetBuilding(mill).AutomaticFactory!.Recipe, Assert.Single(EarsOf(match, SideId.Cyan)).News!.Makes);
    }

    [Fact]
    public void ASideBuysAnEarOnlyWhereItSeesARivalAtWork()
    {
        (Match match, EntityId mill) = Begin();
        EntityId own = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(-10f, 0f, 20f));
        LookAway(match, mill);

        Assert.Equal(OrderRejection.TargetNotVisible, Buy(match, mill));
        Assert.NotEqual(OrderRejection.None, Buy(match, own));
    }

    /// <summary>A match in which Cyan has bought an ear in a sawmill of Orange's.</summary>
    private static (Match Match, EntityId Mill) Begin()
    {
        Match match = TestColonies.Begin(fogOfWar: true);
        match.StageTechnologies(SideId.Cyan, _ears);
        match.AddBuilding(SideId.Orange, match.FactionOf(SideId.Orange).Hq, new Vector3(22f, 0f, -22f));
        EntityId mill = match.AddBuilding(SideId.Orange, TestColonies.Sawmill, new Vector3(22f, 0f, 14f));
        match.StageGoods(match.StartingHqOf(SideId.Orange), StoreRole.Depot, [new GoodAmount(TestColonies.Planks, 50)]);
        match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), new Vector3(16f, 0f, 14f));
        TestMatches.RunTicks(match, 2);
        Assert.Equal(OrderRejection.None, Buy(match, mill));
        return (match, mill);
    }

    private static OrderRejection Buy(Match match, EntityId building) => TestMatches.Order(match, SideId.Cyan, MatchOrder.BuyEar(SideId.Cyan, building)).Rejection;

    private static BuyEars Rule(Match match) => match.Mode.Research!.Technologies.Single(technology => technology.Id == _ears).Effects.OfType<BuyEars>().Single();

    /// <summary>Whoever of Cyan's stands near it is gone.</summary>
    private static void LookAway(Match match, EntityId mill)
    {
        foreach (EntityId near in match.Units.Where(unit => unit.Side == SideId.Cyan && Vector3.Distance(unit.Position, match.GetBuilding(mill).Position) < 20f).Select(unit => unit.Id).ToArray())
        {
            TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, near));
        }

        TestMatches.RunTicks(match, 2);
    }

    private static void TakeAll(Match match, DefinitionId good) =>
        match.Goods.TryCharge(SideId.Cyan, GoodsContext.SideWide, good, match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, good));

    private static ValueList<EarView> EarsOf(Match match, SideId side) => SeenBy(match, side).Ears;

    /// <summary>What a Guest who plays <paramref name="side"/> gets sent.</summary>
    private static MatchView SeenBy(Match match, SideId side)
    {
        var writer = new PacketWriter();
        MatchViewCodec.Write(writer, Observer.Observe(match, Viewer.Of(side)));
        return MatchViewCodec.Read(new PacketReader(writer.ToArray()));
    }
}
