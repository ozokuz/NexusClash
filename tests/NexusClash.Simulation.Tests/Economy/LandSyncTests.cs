using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>What everybody knows of stakes and sales, what only the Side itself knows, and that a view alone gives the match's answers.</summary>
public sealed class LandSyncTests
{
    private static readonly Vector3 _spot = new(0.5f, 0f, 0.5f);

    [Fact]
    public void EverybodySeesStakesAndOffersThroughTheFogButOnlyTheSideItselfItsClaims()
    {
        Match match = TestLand.OnFlatGround(fogOfWar: true);
        TestMatches.SetGoods(match, SideId.Cyan, []);
        EntityId store = match.AddBuilding(SideId.Cyan, TestLand.Warehouse, new Vector3(-10f, 0f, 0f));
        TestLand.Stake(match, TestLand.WorkerAt(match, SideId.Cyan, _spot), TestMatches.Station, _spot);
        TestMatches.Order(match, SideId.Cyan, MatchOrder.OfferBuilding(SideId.Cyan, store, 250));

        MatchView own = Decoded(match, SideId.Cyan);
        MatchView rival = Decoded(match, SideId.Orange);

        Assert.Empty(rival.Buildings);
        StakeView stake = Assert.Single(rival.Land!.Stakes);
        Assert.Equal((SideId.Cyan, null, own.Land!.Stakes[0].Position), (stake.Side, stake.Building, stake.Position));
        Assert.Equal(TestMatches.Station, own.Land.Stakes[0].Building);
        OfferView offer = Assert.Single(rival.Land.ForSale);
        Assert.Equal((store, TestLand.Warehouse, 250), (offer.Building, offer.Definition, offer.Price));
        Assert.Equal(new SideLandView(TestLand.OpeningClaims, 2, 0, TestEconomy.Room + TestLand.WarehouseRoom), own.SideOf(SideId.Cyan)!.Land);
        Assert.Null(rival.SideOf(SideId.Cyan)!.Land);
    }

    [Fact]
    public void AViewAloneAnswersPlacementsAndFreightAsTheMatchDoes()
    {
        Match match = TestLand.OnFlatGround(size: 24);
        match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(-9f, 0f, 0f));
        match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(9f, 0f, 0f));
        for (int z = -10; z <= 2; z += 4)
        {
            match.AddBuilding(SideId.Orange, TestLand.Warehouse, new Vector3(0f, 0f, z));
        }

        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(5.5f, 0f, -5.5f));
        TestMatches.SetGoods(match, SideId.Cyan, []);
        TestLand.Stake(match, TestLand.WorkerAt(match, SideId.Cyan, new Vector3(-4.5f, 0f, 9.5f)), TestMatches.Station, new Vector3(-4.5f, 0f, 9.5f));
        TestLand.Stake(match, TestLand.WorkerAt(match, SideId.Orange, new Vector3(-4.5f, 0f, -8.5f)), TestMatches.Station, new Vector3(-4.5f, 0f, -8.5f));
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 60));
        MatchView view = Decoded(match, SideId.Cyan);

        HashSet<PlacementRejection> answers = [];
        foreach (PlacementPurpose purpose in (PlacementPurpose[])[PlacementPurpose.Site, PlacementPurpose.Stake])
        {
            for (int x = 0; x < 24; x++)
            {
                for (int z = 0; z < 24; z++)
                {
                    BuildPlacement at = new(x, z);
                    PlacementRejection answer = purpose == PlacementPurpose.Site
                        ? match.CheckPlacement(SideId.Cyan, TestLand.Warehouse, at).Rejection
                        : match.CheckStake(SideId.Cyan, TestLand.Warehouse, at).Rejection;
                    Assert.Equal(answer, PlacementPreview.Check(view, match.Definitions, match.Settings, SideId.Cyan, TestLand.Warehouse, at, purpose).Rejection);
                    answers.Add(answer);
                }
            }
        }

        Assert.Superset(new HashSet<PlacementRejection> { PlacementRejection.None, PlacementRejection.Staked, PlacementRejection.NeedsStake }, answers);
        BuildPlacement place = match.GetBuilding(station).Placement;
        Credits freight = LandPreview.FreightAt(view, match.Definitions, match.Settings, SideId.Cyan, TestMatches.Station, place)!.Value;
        Assert.True(freight > default(Credits));
        Assert.Equal(match.FreightOf(station), freight);
    }

    private static MatchView Decoded(Match match, SideId side) => MatchSnapshot.Decode(MatchSnapshot.Encode(Observer.Observe(match, Viewer.Of(side)), [])).View;
}
