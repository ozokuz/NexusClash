using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Peoples.Gifts;
using NexusClash.Simulation.Peoples.Wishes;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Peoples;

/// <summary>The kind of people that lives in the dark and sees ahead.</summary>
public sealed class MothAbbeyTests
{
    private static readonly NeutralPeopleRecord _abbey = TestPeoples.Plain with
    {
        Id = new("moth_folk"),
        Wishes = [new BringGoods([TestLongEvents.Planks], 5, 5), new KeepDark(14f)],
        Gifts = [new SeeAhead(2)],
    };

    [Fact]
    public void OneLightInSightIsAGrudgeAgainstItsOwner()
    {
        (Match match, EntityId people) = TestPeoples.Settle(_abbey);
        match.StageLiking(people, SideId.Cyan, 2);
        match.StageLiking(people, SideId.Orange, 2);
        match.AddBuilding(SideId.Cyan, TestPeoples.Lamp, new Vector3(-20f, 0f, 0f));
        match.AddBuilding(SideId.Orange, TestPeoples.Lamp, new Vector3(12f, 0f, 0f));
        TestPeoples.EndCycle(match);
        Assert.Equal((2, 0), (TestPeoples.Liking(match, SideId.Cyan).Liking, TestPeoples.Liking(match, SideId.Cyan).GrudgeCycles));
        Assert.Equal((0, 3), (TestPeoples.Liking(match, SideId.Orange).Liking, TestPeoples.Liking(match, SideId.Orange).GrudgeCycles));

        // A clamp has no chimney, but it glows for days.
        Assert.True(ShippedDefinitions.Create().GetBuilding(new("charcoal_clamp")).IsBright);
    }

    [Fact]
    public void OnlyTheSideWithTheFlagHearsWhatComesAndItDoes()
    {
        Match match = TestLongEvents.Begin(TestPeoples.Events(_abbey) with { Catalogue = [.. Enumerable.Range(1, 6).Select(i => TestLongEvents.Barge with { Id = new($"barge_{i}") })] });
        EntityId people = match.StagePeople(_abbey.Id, TestPeoples.Home);
        match.StageLiking(people, SideId.Cyan, 3);
        TestMatches.RunTicks(match, 2);
        Assert.Equal(2, TestDeals.Seen(match, SideId.Cyan).Weather!.Coming.Count);
        Assert.Empty(TestDeals.Seen(match, SideId.Orange).Weather!.Coming);
        DefinitionId foreseen = Assert.NotNull(TestPeoples.Seen(match, SideId.Cyan).Foreseen);
        Assert.Null(TestPeoples.Seen(match, SideId.Orange).Foreseen);
        Assert.Null(TestPeoples.Seen(match, null).Foreseen);

        TestLongEvents.Call(match);
        Assert.NotEqual(foreseen, match.CurrentEvent!.Event);
        Assert.True(TestMatches.RunUntil(match, () => match.PlayedEvents.Count == 1, 200f));
        TestLongEvents.Call(match);
        Assert.Equal(foreseen, match.CurrentEvent!.Event);
    }
}
