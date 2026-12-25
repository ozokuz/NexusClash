using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Production;

/// <summary>Units that take half a place of the Unit cap: two fit where one did, and no half is ever lost or gained.</summary>
public sealed class HalfPlaceTests
{
    private const SideId Cyan = SideId.Cyan;
    private static readonly Vector3 _at = new(-8f, 0f, 0f);

    /// <summary>A match where Cyan has a Tinker HQ (4 places), a Pit and all the Scrap and Ore it needs.</summary>
    private static Match WithPit(out EntityId pit)
    {
        Match match = TestTinkers.OnFlatGround();
        match.AddBuilding(Cyan, TestTinkers.Hq, new Vector3(12f, 0f, 12f));
        pit = match.AddBuilding(Cyan, TestTinkers.Pit, _at);
        TestMatches.SetGoods(match, Cyan, TestTinkers.Goods(ore: 500, scrap: 500));
        return match;
    }

    private static EntityId[] Spawn(Match match, DefinitionId unit, int count) =>
        [.. Enumerable.Range(0, count).Select(i => match.SpawnUnit(Cyan, unit, new Vector3(-12f + (i * 0.8f), 0f, 4f)))];

    private static void Retrain(Match match, EntityId pit, DefinitionId to, params EntityId[] units) =>
        Assert.True(TestMatches.Order(match, Cyan, MatchOrder.Retrain(Cyan, units, pit, to)).Succeeded);

    private static int CountOf(Match match, DefinitionId unit) => match.Units.Count(each => each.Definition == unit);

    [Fact]
    public void TwoHalfPlaceUnitsLeaveRoomWhereTwoWholeOnesDont()
    {
        Match match = WithPit(out EntityId pit);
        Spawn(match, TestTinkers.Tinker, 2);
        EntityId[] shivs = Spawn(match, TestTinkers.Shiv, 2);
        Assert.Equal(6, match.HalfPlacesUsedBy(Cyan));

        TestOrders.Enqueue(match, Cyan, pit, TestTinkers.Bruiser);
        TestOrders.Enqueue(match, Cyan, pit, TestTinkers.Bruiser);
        TestMatches.RunTicks(match, 10 * TickRate.TicksPerSecond);

        Assert.Equal(1, CountOf(match, TestTinkers.Bruiser));
        Assert.Equal(ProductionBlock.UnitCap, match.GetBuilding(pit).ProductionBuilding!.Block);
        Assert.Equal(8, match.HalfPlacesUsedBy(Cyan));

        // One half free is not enough for a whole one; two are.
        TestDamage.Destroy(match, shivs[0]);
        TestMatches.RunTicks(match, 5 * TickRate.TicksPerSecond);
        Assert.Equal(1, CountOf(match, TestTinkers.Bruiser));
        TestDamage.Destroy(match, shivs[1]);
        TestMatches.RunTicks(match, 5 * TickRate.TicksPerSecond);
        Assert.Equal(2, CountOf(match, TestTinkers.Bruiser));
    }

    [Fact]
    public void AnArrivalWaitsForAWholePlace()
    {
        Match match = TestTinkers.OnFlatGround();
        EntityId shack = match.AddBuilding(Cyan, TestTinkers.Shack, _at); // Housing 2.
        EntityId[] shivs = Spawn(match, TestTinkers.Shiv, 3);

        TestMatches.RunTicks(match, 8 * TickRate.TicksPerSecond);
        Assert.Equal(0, CountOf(match, TestTinkers.Tinker));
        Assert.True(Arrivals().IsAtUnitCap);

        TestDamage.Destroy(match, shivs[0]);
        Assert.False(Arrivals().IsAtUnitCap);
        TestMatches.RunTicks(match, 7 * TickRate.TicksPerSecond);
        Assert.Equal(1, CountOf(match, TestTinkers.Tinker));
        Assert.Equal(4, match.HalfPlacesUsedBy(Cyan));

        ArrivalView Arrivals()
        {
            Assert.True(Observer.Observe(match, Viewer.Of(Cyan)).TryGetBuilding(shack, out BuildingView view));
            return view.Detail!.Arrivals!;
        }
    }

    [Fact]
    public void GoingBackToALargerJobWaitsForRoomAndHoldsItWhileTraining()
    {
        Match match = WithPit(out EntityId pit);
        Spawn(match, TestTinkers.Tinker, 3);
        EntityId[] shivs = Spawn(match, TestTinkers.Shiv, 2); // 4 of 4 places.

        Retrain(match, pit, TestTinkers.Tinker, shivs[0]);
        TestMatches.RunTicks(match, 6 * TickRate.TicksPerSecond);
        Assert.Equal(TestTinkers.Shiv, match.GetUnit(shivs[0]).Definition);
        Assert.Empty(match.UnitsInside);

        // The other's half is what it needs: from the moment it goes in, that is taken.
        TestDamage.Destroy(match, shivs[1]);
        Assert.True(TestMatches.RunUntil(match, () => match.UnitsInside.Count == 1, 3f));
        Assert.Equal(8, match.HalfPlacesUsedBy(Cyan));
        TestMatches.RunTicks(match, 3 * TickRate.TicksPerSecond);
        Assert.Equal(TestTinkers.Tinker, match.GetUnit(shivs[0]).Definition);
        Assert.Equal(8, match.HalfPlacesUsedBy(Cyan));
    }

    [Fact]
    public void ASmallerJobIsOpenEvenWithNoRoomAndFreesItsHalfWhenDone()
    {
        Match match = WithPit(out EntityId pit);
        EntityId[] tinkers = Spawn(match, TestTinkers.Tinker, 5); // One over the cap.

        Retrain(match, pit, TestTinkers.Shiv, tinkers[0]);
        Assert.True(TestMatches.RunUntil(match, () => match.UnitsInside.Count == 1, 10f));
        Assert.Equal(10, match.HalfPlacesUsedBy(Cyan));
        Assert.True(TestMatches.RunUntil(match, () => match.UnitsInside.Count == 0, 5f));

        Assert.Equal(9, match.HalfPlacesUsedBy(Cyan));
    }

    [Fact]
    public void ManyChangesAtOnceNeverPassTheCap()
    {
        Match match = WithPit(out EntityId pit);
        EntityId shack = match.AddBuilding(Cyan, TestTinkers.Shack, new Vector3(-2f, 0f, -8f));
        EntityId[] shivs = Spawn(match, TestTinkers.Shiv, 7);
        TestOrders.Enqueue(match, Cyan, pit, TestTinkers.Bruiser);
        Retrain(match, pit, TestTinkers.Tinker, shivs);
        for (int tick = 0; tick < 40 * TickRate.TicksPerSecond; tick++)
        {
            TestMatches.RunTicks(match, 1);
            Assert.InRange(match.HalfPlacesUsedBy(Cyan), 0, 2 * match.UnitCapOf(Cyan));
        }

        // 7 halves and 6 places: filled to the last half that a whole Unit fits.
        Assert.InRange(match.HalfPlacesUsedBy(Cyan), 11, 12);
        Assert.True(match.TryGetBuilding(shack, out _));
    }

    [Fact]
    public void TheOwnerSeesTheHalvesAndAnEnemyDoesnt()
    {
        Match match = WithPit(out _);
        Spawn(match, TestTinkers.Shiv, 3);

        Assert.Equal((3, 3), Counts(Viewer.Of(Cyan)));
        Assert.Equal((3, 3), Counts(Viewer.Spectator));
        Assert.Equal((null, null), Counts(Viewer.Of(SideId.Orange)));

        (int? Units, int? Halves) Counts(Viewer viewer)
        {
            SideView side = Observer.Observe(match, viewer).SideOf(Cyan)!;
            return (side.UnitCount, side.HalfPlacesUsed);
        }
    }
}
