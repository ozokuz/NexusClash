using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Reasons;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>A pit under a used-up Deposit (<see cref="PitRecord"/>). Conservation of Goods is checked after every tick here, as in all of these colonies.</summary>
public sealed class DeepPitTests
{
    private static readonly DefinitionId _pit = new("deep_pit");
    private static readonly DefinitionId _ore = new("ore");
    private static readonly Vector3 _place = new(0f, 0f, 12f);

    [Fact]
    public void APitGoesOnlyOverADepositThatIsUsedUp()
    {
        Match match = TestColonies.Begin();
        match.StageTechnologies(SideId.Cyan, [new("second_seam")]);
        EntityId deposit = match.AddDeposit(_ore, _place, 10);
        Vector3 over = match.Deposits.Single().Position;
        Assert.Equal(OrderRejection.BlockedByDeposit, TestMatches.Place(match, SideId.Cyan, _pit, over).Rejection);
        Assert.Equal(OrderRejection.NeedsUsedUpDeposit, TestMatches.Place(match, SideId.Cyan, _pit, new Vector3(0f, 0f, -12f)).Rejection);
        match.ExtractFromDeposit(deposit, 10);
        TestMatches.RunTicks(match, 1);

        Assert.Equal(PlacementRejection.None, PreviewAt(match, over));
        TestColonies.Construct(match, _pit, over, TestColonies.WorkersOf(match));
    }

    /// <summary>Nobody finds a used-up Deposit by ordering pits: one that was empty before the Side came by isn't on its Map, and is as good as none.</summary>
    [Fact]
    public void AnOrderForAPitTellsNothingOfADepositThatIsNotOnTheMap()
    {
        Match match = TestColonies.Begin(fogOfWar: true);
        match.StageTechnologies(SideId.Cyan, [new("second_seam")]);
        match.ExtractFromDeposit(match.AddDeposit(_ore, new Vector3(24f, 0f, 24f), 10), 10);
        Vector3 unseen = match.Deposits.Single().Position;
        match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), unseen + new Vector3(5f, 0f, 0f));
        TestMatches.RunTicks(match, 1);
        Assert.Equal(PlacementRejection.NeedsUsedUpDeposit, PreviewAt(match, unseen));
        Assert.Equal(OrderRejection.NeedsUsedUpDeposit, TestMatches.Place(match, SideId.Cyan, _pit, unseen).Rejection);

        EntityId watched = match.AddDeposit(_ore, _place, 10);
        Vector3 seen = match.Deposits.Single(deposit => deposit.Id == watched).Position;
        match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), seen + new Vector3(5f, 0f, 0f));
        TestMatches.RunTicks(match, 1);
        match.ExtractFromDeposit(watched, 10);
        TestMatches.RunTicks(match, 1);

        Assert.Equal(PlacementRejection.None, PreviewAt(match, seen));
        Assert.True(TestMatches.Place(match, SideId.Cyan, _pit, seen).Succeeded);
    }

    /// <summary>It gives the Good of the Deposit for as long as Planks come. Without any it stands for a minute, and what comes in that minute saves it.</summary>
    [Fact]
    public void WithoutPlanksAPitFallsInForGood()
    {
        Match match = TestColonies.Begin();
        match.StageTechnologies(SideId.Cyan, [new("second_seam")]);
        match.ExtractFromDeposit(match.AddDeposit(_ore, _place, 10), 10);
        Vector3 over = match.Deposits.Single().Position;
        EntityId pit = match.AddBuilding(SideId.Cyan, _pit, over);
        EntityId[] crew = TestColonies.Crew(match, pit);
        int patience = match.Definitions.GetBuilding(_pit).KnowHow!.Pit!.FallsInAfterSeconds;
        TestResearch.Run(match, patience + 5);
        Assert.True(match.GetBuilding(pit).IsAlive); // Nobody loses one before its first Planks came.

        Prop(match, pit);
        Assert.True(TestMatches.RunUntil(match, () => ShownPit(match, pit).KnowHow?.SecondsToFallIn < patience / 2, 120f));
        Assert.Equal(_ore, Assert.Single(TestColonies.In(match, pit, StoreRole.OutTray)).Good);
        Assert.Equal(ReasonKind.FallsIn, match.WhyStopped(match.GetBuilding(pit))!.Steps[0].Kind);
        Prop(match, pit);
        TestMatches.RunTicks(match, 1);
        Assert.Null(ShownPit(match, pit).KnowHow);

        Assert.True(TestMatches.RunUntil(match, () => !match.TryGetBuilding(pit, out _), 180f));
        Assert.All(crew, worker => Assert.True(match.GetUnit(worker).IsAlive));
        Assert.True(match.Piles.Sum(pile => pile.Amount) > 0);
        Assert.Equal(PlacementRejection.NeedsUsedUpDeposit, PreviewAt(match, over));
        Assert.Equal(OrderRejection.NeedsUsedUpDeposit, TestMatches.Place(match, SideId.Cyan, _pit, over).Rejection);
    }

    private static void Prop(Match match, EntityId pit) => match.StageGoods(pit, StoreRole.InTray, [new GoodAmount(TestColonies.Planks, 1)]);

    private static BuildingView ShownPit(Match match, EntityId pit) => Observer.Observe(match, Viewer.Of(SideId.Cyan)).Buildings.Single(each => each.Id == pit);

    private static PlacementRejection PreviewAt(Match match, Vector3 position) =>
        PlacementPreview.Check(Observer.Observe(match, Viewer.Of(SideId.Cyan)), match.Definitions, match.Settings, SideId.Cyan, _pit, position).Rejection;
}
