using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>Borders (<see cref="BorderRecord"/>): a line everybody knows, a warning for whoever drew it, and who was the first to send fighters over one.</summary>
public sealed class BorderTests
{
    private static readonly DefinitionId _stone = new("border_stone");

    [Fact]
    public void EverybodyKnowsTheLineAndOnlyItsSideHearsWhoCrossesIt()
    {
        Match match = Begin();
        Lay(match, SideId.Cyan, -6f);
        BorderView border = Assert.Single(Observer.Observe(match, Viewer.Of(SideId.Orange)).Borders);
        Assert.Equal((SideId.Cyan, 2), (border.Side, border.Stretches.Count));

        // Its own people come and go.
        Assert.Empty(Cross(match, SideId.Cyan, TestColonies.WorkerOf(match), -9f, -4f));

        BorderCrossed crossed = Assert.Single(Cross(match, SideId.Orange, TestColonies.WorkerOf(match), -4f, -9f));
        Assert.Equal((SideId.Cyan, SideId.Orange, false, false), (crossed.Side, crossed.By, crossed.IsArmed, crossed.IsFirst));
        Assert.Single(Observer.FilterEvents([crossed], null, match, Viewer.Of(SideId.Cyan)));
        Assert.Empty(Observer.FilterEvents([crossed], null, match, Viewer.Of(SideId.Orange)));
    }

    /// <summary>Whoever sends fighters over a line first is remembered for it, also by every neutral people, and can't blame the other afterwards.</summary>
    [Fact]
    public void OnlyTheFirstOfTwoToSendFightersOverALineIsRememberedForIt()
    {
        Match match = Begin();
        Lay(match, SideId.Cyan, -6f);
        Lay(match, SideId.Orange, 10f);
        EntityId people = match.StagePeople(match.Mode.Events!.Peoples!.Catalogue.First(each => each.River == null).Id, new Vector3(0f, 0f, 20f));
        match.StageLiking(people, SideId.Cyan, 2);
        match.StageLiking(people, SideId.Orange, 2);
        DefinitionId fighter = match.Definitions.Units.First(unit => unit is { Weapon: not null, Gathering: null, Hero: null }).Id;
        Assert.True(Assert.Single(Cross(match, SideId.Orange, fighter, -4f, -9f)).IsFirst);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.True(TestResearch.NotesOf(match).Broken.Contains(TestResearch.NumberOf(match, new DefinitionId("border_stones"))));
        Assert.False(Assert.Single(Cross(match, SideId.Cyan, fighter, 8f, 13f)).IsFirst);
        Assert.True(Partner(SideId.Cyan).HasCrossed);
        Assert.True(Partner(SideId.Orange).WasCrossed);
        Assert.False(Partner(SideId.Orange).HasCrossed);
        Assert.Equal([2, 1], Observer.Observe(match, Viewer.Of(SideId.Orange)).Peoples.Single().Likings.Select(liking => liking.Liking));

        PartnerView Partner(SideId of) => Observer.Observe(match, Viewer.Of(of)).Sides.Single(side => side.Side == of).Offers!.Partners.Single();
    }

    [Fact]
    public void ALineByTheHomeOfWhoeverCrossesItMeansNothing()
    {
        Match match = Begin();
        Lay(match, SideId.Cyan, 14f);
        Assert.Empty(Cross(match, SideId.Orange, TestColonies.WorkerOf(match), 17f, 11f));
    }

    private static Match Begin()
    {
        Match match = TestColonies.Begin();
        match.AddBuilding(SideId.Orange, match.FactionOf(SideId.Orange).Hq, new Vector3(24f, 0f, 0f));
        return match;
    }

    private static void Lay(Match match, SideId side, float x)
    {
        foreach (float z in new[] { -12f, 0.5f, 12f })
        {
            match.AddBuilding(side, _stone, new Vector3(x + 0.5f, 0f, z));
        }
    }

    private static List<BorderCrossed> Cross(Match match, SideId side, DefinitionId who, float from, float to)
    {
        EntityId unit = match.SpawnUnit(side, who, new Vector3(from, 0f, 6f));
        List<TickEvent> events = [];
        match.Submit(side, MatchOrder.GroupMove(MatchOrderKind.Move, side, [unit], new Vector3(to, 0f, 6f), 1f, 0f));
        Assert.True(TestMatches.RunUntil(match, () => System.MathF.Abs(match.GetUnit(unit).Position.X - to) < 1f, 30f, events), "It never got there.");
        return [.. events.OfType<BorderCrossed>()];
    }
}
