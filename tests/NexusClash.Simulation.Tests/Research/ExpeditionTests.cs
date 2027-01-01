using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Research;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Views;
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

    /// <summary>In a wood something is felled all the time, and nobody has to go far for it.</summary>
    [Fact]
    public void AUsedUpPieceOfAFillIsNotStrange()
    {
        FillRecord wood = new() { Id = new("wood"), Good = ShippedGoods.Wood, FootprintCells = 3, Light = new(30, 30), Medium = new(45, 30), Dense = new(60, 30), UsualDensity = FillDensity.Dense, SecondsToRemove = 24f };
        Match match = TestColonies.BeginWith(whole =>
        {
            MatchDefinitions learning = With(whole, Three());
            return learning.With(environments: [.. learning.Environments.Select(world => world with { Fills = [wood], Modes = [.. world.Modes.Select(mode => mode with { Fills = [wood], Places = [] })] })]);
        });

        match.ExtractFromDeposit(match.AddFill(wood.Id, new Vector3(-8f, 0f, 12f), FillDensity.Dense), 30);

        Assert.DoesNotContain(match.StrangePlaces, place => place.Kind == StrangePlaceKind.EmptyDeposit);
        UseUpDeposit(match, new Vector3(-8f, 0f, 20f));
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

    /// <summary>A place is on the Map of who has seen it, and it stays there as good as new until they see that somebody has been.</summary>
    [Fact]
    public void ASideSeesOnlyTheStrangePlacesItFoundAndWhoCarriesALaboratoryPastIt()
    {
        Match match = Begin(Three(), fogOfWar: true);
        UseUpDeposit(match, new Vector3(-8f, 0f, 12f));
        EntityId laboratory = AddLaboratory(match, new Vector3(-8f, 0f, 9f));
        EntityId[] crew = TestColonies.Crew(match, laboratory);
        EntityId scout = match.SpawnUnit(SideId.Orange, TestColonies.WorkerOf(match), new Vector3(-12f, 0f, 12f));
        Run(match, 2);
        TestMatches.Order(match, SideId.Orange, MatchOrder.DebugDestroy(SideId.Orange, scout));
        Run(match, 7);

        Assert.True(Seen(match, SideId.Cyan).StrangePlaces.Single().IsTaken);
        Assert.False(Seen(match, SideId.Orange).StrangePlaces.Single().IsTaken);

        Give(match, MatchOrder.DebugExploreMap(SideId.Cyan));
        Assert.Equal(OrderRejection.None, Give(match, MatchOrder.MoveLaboratory(SideId.Cyan, laboratory, new BuildPlacement(24, 6))));
        Run(match, 3);
        Assert.Empty(Seen(match, SideId.Orange).CarriedBuildings);
        match.SpawnUnit(SideId.Orange, TestColonies.WorkerOf(match), match.GetUnit(crew[0]).Position + new Vector3(0f, 0f, 4f));
        Run(match, 1);

        CarriedBuildingView own = Seen(match, SideId.Cyan).CarriedBuildings.Single();
        CarriedBuildingView rival = Seen(match, SideId.Orange).CarriedBuildings.Single();
        Assert.Equal((new BuildPlacement(24, 6), (BuildPlacement?)null), (own.To, rival.To));
        Assert.Contains(rival.First, crew);
    }

    private static MatchView Seen(Match match, SideId side)
    {
        MatchView view = Observer.Observe(match, Viewer.Of(side));
        MatchView sent = MatchSnapshot.Decode(MatchSnapshot.Encode(view, [])).View;
        Assert.Equal(view.StrangePlaces, sent.StrangePlaces);
        return sent;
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
