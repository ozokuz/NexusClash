using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades;

/// <summary>What Sides build on emptied Glades: where it goes, and that whoever brings it down has it.</summary>
public sealed class WokenRuinTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;
    private static readonly DefinitionId _well = new("ruin_well");
    private static readonly DefinitionId _waking = new("waking_the_ruins");

    /// <summary>In the middle, where the stove was, and only once; the preview says the same as the Host.</summary>
    [Fact]
    public void ARuinWakesOnlyInAnEmptiedGladeOfItsDanger()
    {
        Match match = TestGlades.Begin();
        Assert.Equal(OrderRejection.NeedsTechnology, TestMatches.Place(match, Cyan, _well, TestGlades.Middle).Rejection);
        match.StageTechnologies(Cyan, _waking);
        Assert.Equal(OrderRejection.NeedsEmptiedGlade, Rejected(match, _well, new Vector3(-10f, 0f, 10f)));
        TestGlades.CutIn(match, Cyan, TestGlades.Workers(match, Cyan, 3));
        Assert.Equal(OrderRejection.NeedsEmptiedGlade, Rejected(match, _well, TestGlades.Middle));

        GladeChoiceRecord gift = match.ContentOf(match.Glades[0]).Find(TestGlades.Gift)!;
        EntityId camp = TestGlades.AddCamp(match, Cyan);
        Assert.Equal(OrderRejection.None, TestGlades.Choose(match, Cyan, camp, gift.Id));
        foreach (GoodAmount price in match.PriceOf(gift))
        {
            TestGlades.Bring(match, camp, price.Good, price.Amount);
        }

        TestGlades.Crew(match, Cyan, camp, TestGlades.Workers(match, Cyan, SimMath.Max(1, gift.Crew)));
        Assert.True(TestMatches.RunUntil(match, () => match.Glades[0].IsOver, 200f), "The stove was never answered.");
        TestMatches.SetGoods(match, Cyan, [new GoodAmount(TestColonies.Planks, 200), new GoodAmount(TestColonies.Stone, 200)]);
        Assert.Equal(OrderRejection.NeedsEmptiedGlade, Rejected(match, new DefinitionId("ruin_fort"), TestGlades.Middle));
        Assert.Equal(OrderRejection.None, Rejected(match, _well, TestGlades.Middle));
        Assert.Equal(OrderRejection.NeedsEmptiedGlade, Rejected(match, _well, TestGlades.Middle + new Vector3(0f, 0f, -3f)));
    }

    /// <summary>It gives Water for nobody's work, and for the Side that shot it down as well.</summary>
    [Fact]
    public void WhoBringsARuinDownHasIt()
    {
        Match match = TestGlades.Begin();
        match.StageTechnologies(Cyan, _waking);
        EntityId well = match.AddBuilding(Cyan, _well, TestGlades.Middle);
        DefinitionId water = new("water");
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.In(match, well, StoreRole.OutTray)[water] > 0, 40f), "It gave nothing.");

        EntityId[] rivals = [.. Enumerable.Range(0, 6).Select(i => match.SpawnUnit(Orange, new DefinitionId("guard"), TestGlades.Middle + new Vector3(4f, 0f, i - 3f)))];
        TestMatches.Order(match, Orange, MatchOrder.ForUnits(MatchOrderKind.Attack, Orange, rivals, well));
        Assert.True(TestMatches.RunUntil(match, () => match.GetBuilding(well).Side == Orange, 90f), "It never fell.");
        BuildingState taken = match.GetBuilding(well);
        Assert.Equal((Orange, true), (taken.Side, taken.IsOperational));
        int left = TestColonies.In(match, well, StoreRole.OutTray)[water];
        Assert.InRange(taken.Hp, 1, taken.MaxHp - 1);
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.In(match, well, StoreRole.OutTray)[water] > left, 40f), "It gave its new Side nothing.");
        Assert.Null(match.FindGoodsError());
    }

    private static OrderRejection Rejected(Match match, DefinitionId building, Vector3 at)
    {
        MatchView seen = TestDeals.Seen(match, Cyan);
        PlacementRejection preview = PlacementPreview.Check(seen, match.Definitions, match.Settings, Cyan, building, at).Rejection;
        OrderRejection told = TestMatches.Place(match, Cyan, building, at).Rejection;
        Assert.Equal(told, OrderRejections.From(preview));
        return told;
    }
}
