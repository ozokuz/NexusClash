using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using Xunit;
using static NexusClash.Simulation.Tests.Shared.TestResearch;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>Papers: copied where people study, carried like any other Goods, and worth something only to who hasn't written them.</summary>
public sealed class PaperTests
{
    [Fact]
    public void ACrewCopiesWhatItsSideKnowsOrHasNotesOnThereInsteadOfStudying()
    {
        Match match = Begin(Three());
        match.StageTechnologies(SideId.Cyan, First);
        EntityId hall = CrewedHall(match);
        Study(match, hall, Second);
        Assert.Equal(OrderRejection.NothingToCopy, Copy(match, hall, Third));
        Assert.Equal(OrderRejection.None, Copy(match, hall, First));

        Run(match, 6);

        Assert.Equal(1, TestColonies.In(match, hall, StoreRole.OutTray)[PaperOn(First)]);
        Assert.InRange(StudyOf(match, Second)!.Knowledge, 0f, 2f);
        Assert.Null(match.FindGoodsError());

        Run(match, 3);
        Assert.Equal(OrderRejection.None, Copy(match, hall, Second));
    }

    /// <summary>Orange gets a paper of Cyan's into its HQ, by whatever way, and its haulers bring it to its hall.</summary>
    [Fact]
    public void APaperFromSomebodyElseIsCarriedToTheHallAndMakesItsTechnologyCheaperOnce()
    {
        Match match = Begin([Technology(First, Granary) with { Knowledge = 100 }]);
        CrewedHall(match, x: -11f);
        EntityId hq = TestColonies.HqOf(match);
        match.Stores!.At(hq)!.Haulers = 1;
        match.StageGoods(hq, StoreRole.Depot, [new(PaperOn(First), 2)]);

        Assert.True(TestMatches.RunUntil(match, () => NoteOf(match, First).Price < 100, 40f));
        Run(match, 10);

        Assert.Equal((75, 1), (NoteOf(match, First).Price, NoteOf(match, First).HeardFrom));
        Assert.Equal(1, match.Goods.Available(SideId.Cyan, GoodsContext.SideWide)[PaperOn(First)]);
        Assert.Null(match.FindGoodsError());
    }

    [Fact]
    public void ASideLearnsNothingFromWhatItMayHaveWrittenItself()
    {
        Match match = Begin([Technology(First, Granary) with { Knowledge = 100 }]);
        EntityId hall = CrewedHall(match);
        Study(match, hall, First);
        Run(match, 5);
        Copy(match, hall, First);
        Run(match, 6);
        match.StageGoods(hall, StoreRole.InTray, [new(PaperOn(First), 1)]);

        Run(match, 5);

        Assert.Equal(0, NoteOf(match, First).HeardFrom);
    }

    private static DefinitionId PaperOn(DefinitionId technology) => MatchDefinitions.PaperOn(technology);

    private static OrderRejection Copy(Match match, EntityId hall, DefinitionId? technology) => Give(match, MatchOrder.CopyPaper(SideId.Cyan, hall, technology));
}
