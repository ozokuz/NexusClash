using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.MapEvents;

/// <summary>The Cracked Dam: two rivals mend it together, or the water comes.</summary>
public sealed class CrackedDamTests
{
    private static readonly DefinitionId _water = new("water");
    private static readonly DefinitionId _berries = new("berries");
    private static readonly MendDam _dam = new(
        Cracks: 2, Apart: 5f, TestColonies.Stone, Amount: 5, PerTrip: 5, LeastHelp: 5, MendRenown: 1, Lake: _water, FloodRadius: 4f, Damage: 40, MudSeconds: 10, MudFactor: 0.5f, Fresh: _berries, FreshCount: 1);

    [Fact]
    public void OneTeamMendsOneCrackAndTheOtherNeedsARival()
    {
        Match match = Open(120);
        TestLongEvents.Depot(match, SideId.Cyan, new Vector3(-14f, 0f, 0f), new GoodAmount(TestColonies.Stone, 20));
        TestLongEvents.Depot(match, SideId.Orange, new Vector3(24f, 0f, 0f), new GoodAmount(TestColonies.Stone, 20));
        Assert.Equal(OrderRejection.None, Bring(match, SideId.Cyan, new Vector3(-9f, 0f, 0f)));
        Assert.True(TestMatches.RunUntil(match, () => Seen(match).Parts.Count(part => part.State == 1) == 1, 40f));
        Assert.Equal(OrderRejection.EventHasEnough, Bring(match, SideId.Cyan, new Vector3(-9f, 0f, 0f)));

        Assert.Equal(OrderRejection.None, Bring(match, SideId.Orange, new Vector3(19f, 0f, 0f)));
        Assert.True(TestMatches.RunUntil(match, () => match.CurrentEvent?.Contest == null, 40f));
        Assert.Equal((1, 1), (match.RenownOf(SideId.Cyan), match.RenownOf(SideId.Orange)));
        Assert.Contains(match.Deposits, deposit => deposit.Good == _water);
        Assert.Null(match.LeftOpenEvent);
    }

    [Fact]
    public void WithoutThemTheWaterTakesRoadsAndCratesHurtsBuildingsAndLeavesGoodGround()
    {
        Match match = Open(20);
        ValueList<Vector3> way = Seen(match).Way;
        var wet = Vector3.Lerp(way[0], way[1], 0.5f);
        EntityId hut = match.AddBuilding(SideId.Cyan, TestColonies.Depot, wet);
        Assert.True(match.BuildGrid.TryCellAt(wet + new Vector3(3.2f, 0f, 0f), out int x, out int z));
        match.StageRoad(RoadKind.Dirt, (x, z), (x, z));
        match.AddPile(TestColonies.Stone, wet + new Vector3(-3.2f, 0f, 0f), 7, 300f);
        float whole = match.Buildings.Single(building => building.Id == hut).Hp;
        TestLongEvents.Run(match, 21f);
        EntityId walker = TestLongEvents.Units(match, SideId.Cyan, 1, wet + new Vector3(0f, 0f, 3.4f))[0];
        TestLongEvents.Run(match, 2f);

        Assert.Equal(whole - 40f, match.Buildings.Single(building => building.Id == hut).Hp);
        Assert.Equal(RoadKind.None, match.Roads!.At(match.Roads.IndexOf(x, z)).Kind);
        Assert.Equal(0, TestLongEvents.OnGround(match)[TestColonies.Stone]);
        Assert.Equal(0.5f, match.Units.Single(unit => unit.Id == walker).Conditions.MoveFactor);
        TestLongEvents.Run(match, 12f);
        Assert.Contains(match.Deposits, deposit => deposit.Good == _berries);
        Assert.Null(match.LeftOpenEvent);
        Assert.Equal(7, match.Stores!.Ledger[GoodsFlow.WashedAway, match.Stores.IndexOf(TestColonies.Stone)]);
    }

    [Fact]
    public void TheCrackOfASideThatIsOutIsThereForAnotherWithWhatIsInIt()
    {
        Match match = TestLongEvents.Open(TestLongEvents.Of(_dam with { PerTrip = 2 }), format: MatchFormat.FreeForAllThree);
        TestLongEvents.Depot(match, SideId.Cyan, new Vector3(-14f, 0f, 0f), new GoodAmount(TestColonies.Stone, 20));
        Assert.Equal(OrderRejection.None, Bring(match, SideId.Cyan, new Vector3(-9f, 0f, 0f)));
        Assert.True(TestMatches.RunUntil(match, () => Seen(match).Parts.Any(part => part is { Side: SideId.Cyan, Count: > 0 }), 40f));

        TestTiers.Destroy(match, match.StartingHqOf(SideId.Cyan));
        TestLongEvents.Run(match, 0.2f);
        Assert.True(match.IsDefeated(SideId.Cyan));
        Assert.Contains(Seen(match).Parts, part => part is { Side: null, Count: > 0 });
    }

    private static Match Open(int seconds) => TestLongEvents.Open(TestLongEvents.Of(_dam, seconds) with { StaysOpen = true });

    private static OrderRejection Bring(Match match, SideId side, Vector3 from) => TestLongEvents.Deliver(match, side, TestColonies.Stone, TestLongEvents.Units(match, side, 1, from));

    private static FieldView Seen(Match match) => TestLongEvents.Seen<FieldView>(match, null);
}
