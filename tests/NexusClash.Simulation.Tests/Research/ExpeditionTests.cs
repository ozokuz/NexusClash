using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Research;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using Xunit;
using static NexusClash.Simulation.Tests.Shared.TestResearch;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>Strange places, and the Field Laboratory that is carried from one to the next.</summary>
public sealed class ExpeditionTests
{
    [Fact]
    public void AUsedUpDepositIsStrangeAndPaysTheFirstSideThatLooksAtItOnce()
    {
        Match match = Begin(Three());
        StrangePlace place = UseUpDeposit(match, new Vector3(-8f, 0f, 12f));
        EntityId laboratory = AddLaboratory(match, new Vector3(-8f, 0f, 9f));
        TestColonies.Crew(match, laboratory);

        Run(match, 7);
        int found = Samples(match, laboratory);
        Run(match, 7);

        Assert.Equal(match.StrangePlaceOf(place.Kind)!.Samples, found);
        Assert.Equal(found, Samples(match, laboratory));
        Assert.True(match.StrangePlaces.Single(each => each.Number == place.Number).IsTaken);
        Assert.Null(match.FindGoodsError());
    }

    [Fact]
    public void ItsCrewCarriesItOnWithTheSamplesAndGoesOnWithItsWork()
    {
        Match match = Begin(Three());
        EntityId laboratory = AddLaboratory(match, new Vector3(-8f, 0f, 9f));
        var to = new BuildPlacement(12, 6);
        Assert.Equal(OrderRejection.NeedsWholeCrew, Give(match, MatchOrder.MoveLaboratory(SideId.Cyan, laboratory, to)));
        EntityId[] crew = TestColonies.Crew(match, laboratory);
        match.StageGoods(laboratory, StoreRole.OutTray, [new(Sample, 3)]);

        Assert.Equal(OrderRejection.None, Give(match, MatchOrder.MoveLaboratory(SideId.Cyan, laboratory, to)));
        Run(match, 3);
        Assert.False(match.TryGetBuilding(laboratory, out _));
        Assert.Null(match.FindGoodsError());

        Assert.True(TestMatches.RunUntil(match, () => LaboratoryIn(match) is BuildingState there && TestColonies.AreInside(match, there.Id, crew), 60f));
        BuildingState laid = LaboratoryIn(match)!;
        Assert.Equal(to, laid.Placement);
        Assert.Equal(3, Samples(match, laid.Id));
        Assert.Null(match.FindGoodsError());
    }

    [Fact]
    public void WhenOneOfTheTwoDiesItIsSetUpThereAndTheSamplesLieOnTheRoad()
    {
        Match match = Begin(Three());
        EntityId laboratory = AddLaboratory(match, new Vector3(-8f, 0f, 9f));
        EntityId[] crew = TestColonies.Crew(match, laboratory);
        match.StageGoods(laboratory, StoreRole.OutTray, [new(Sample, 3)]);
        Give(match, MatchOrder.MoveLaboratory(SideId.Cyan, laboratory, new BuildPlacement(24, 6)));
        Run(match, 6);
        Vector3 at = match.GetUnit(crew[0]).Position;
        TestKeyframes.AssertPlaysOn(match, () => Begin(Three()), each => Run(each, 1));

        Give(match, MatchOrder.DebugDestroy(SideId.Cyan, crew[0]));
        Run(match, 1);

        Assert.InRange(Vector3.Distance(LaboratoryIn(match)!.Position, at), 0f, 8f);
        Assert.Equal(0, Samples(match, LaboratoryIn(match)!.Id));
        Assert.Null(match.FindGoodsError());
    }

    private static EntityId AddLaboratory(Match match, Vector3 at) => match.AddBuilding(SideId.Cyan, Laboratory, at);

    private static BuildingState? LaboratoryIn(Match match) => match.Buildings.SingleOrDefault(building => building.Definition == Laboratory);

    private static int Samples(Match match, EntityId laboratory) => TestColonies.In(match, laboratory, StoreRole.OutTray)[Sample];

    private static StrangePlace UseUpDeposit(Match match, Vector3 at)
    {
        EntityId deposit = match.AddDeposit(ShippedGoods.Ore, at, 5);
        match.ExtractFromDeposit(deposit, 5);
        return match.StrangePlaces.Single(place => place.Kind == StrangePlaceKind.EmptyDeposit);
    }
}
