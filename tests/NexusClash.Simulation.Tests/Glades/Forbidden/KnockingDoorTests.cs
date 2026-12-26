using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Glades.Perils;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades.Forbidden;

/// <summary>The Door That Knocks: one place with one of three things behind it.</summary>
public sealed class KnockingDoorTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;

    /// <summary>Let out politely, a Warden goes to a building of whoever did that and attacks others there, but not them.</summary>
    [Fact]
    public void AWardenGuardsWhoeverLetItOut()
    {
        Match match = TestPerils.Closed("door_warden");
        TestGlades.Answer(match, new("knock"));
        UnitState warden = TestPerils.TheOnly(match, "warden");
        Vector3 home = match.Buildings.First(building => building.Side == Cyan && !match.IsCamp(building.Definition)).Position;
        Assert.True(TestMatches.RunUntil(match, () => Vector3.Distance(warden.Position, home) < 7f, 60f), "It never got there.");
        UnitState own = match.GetUnit(match.SpawnUnit(Cyan, TestColonies.WorkerOf(match), warden.Position + new Vector3(2f, 0f, 0f)));
        TestMatches.RunTicks(match, 5 * TickRate.TicksPerSecond);
        Assert.Equal(own.MaxHp, own.Hp);
        UnitState rival = match.GetUnit(match.SpawnUnit(Orange, TestColonies.WorkerOf(match), warden.Position + new Vector3(2f, 0f, 0f)));
        Assert.True(TestMatches.RunUntil(match, () => rival.Hp < rival.MaxHp, 15f), "It let a rival be.");
    }

    /// <summary>Whoever leaves the door alone has what comes out at the nearest base, whoever's that is.</summary>
    [Fact]
    public void HusksGoToTheNearestBase()
    {
        Match match = TestPerils.Opened("door_husks");
        match.Glades[0].ClockEndsAt -= 580 * TickRate.TicksPerSecond;
        TestPerils.WaitForClock(match);
        Vector3 orange = match.Buildings.First(building => building.Side == Orange).Position;
        UnitState worker = match.GetUnit(match.SpawnUnit(Orange, TestColonies.WorkerOf(match), orange + new Vector3(-6f, 0f, 0f)));
        Assert.True(TestMatches.RunUntil(match, () => !worker.IsAlive, 60f), "They hurt nobody there.");
    }

    /// <summary>Whom the prisoner tells sees a rival's Relic in the Fog.</summary>
    [Fact]
    public void ThePrisonerKnowsWhereRelicsAre()
    {
        Match match = TestPerils.Closed("door_prisoner", fogOfWar: true);
        match.AddGlade(new Vector3(-24f, 0f, -22f), new("empty_court"), TestGlades.Thicket);
        ((IEventHost)match).HandOutRelic(new ContestResult([new ContestStanding(Orange, 1, 1)]) { Glade = match.Glades[1] }, match.ContentOf(match.Glades[1]).Find(new("bench"))!.Effects.OfType<NexusClash.Simulation.Events.Effects.HandOutRelic>().First().Relics);
        Assert.Empty(TestDeals.Seen(match, Cyan).Glades!.Burdens);
        TestGlades.Answer(match, new("knock"));
        Assert.Single(TestDeals.Seen(match, Cyan).Glades!.Burdens);
    }

    /// <summary>Nobody gets anything for a lock until the last one opens, and that one is worth most.</summary>
    [Fact]
    public void ThreeCartsOpenThreeLocks()
    {
        Match match = TestGlades.BeginShort(new("knocking_door"));
        DefinitionId metal = new("metal");
        int before = match.Goods.Available(Orange, GoodsContext.SideWide, metal);
        TestGlades.AnswerShort(match, new("unlock"), Cyan, Orange);
        Assert.Equal(before, match.Goods.Available(Orange, GoodsContext.SideWide, metal));
        Assert.False(match.Glades[0].IsOver);
        ((IEventHost)match).OpenLock(new ContestResult([new ContestStanding(Cyan, 1, 1)]) { Glade = WithThirdLock(match) }, match.ContentOf(match.Glades[0]).AllEffects.OfType<NexusClash.Simulation.Events.Effects.OpenLock>().First());
        Assert.True(match.Goods.Available(Orange, GoodsContext.SideWide, metal) > before);
        Assert.Equal(0, match.Goods.Available(Orange, GoodsContext.SideWide, new("parts")));
        Assert.True(match.Goods.Available(Cyan, GoodsContext.SideWide, new("parts")) > 0);
    }

    /// <summary>Of Glades that are one place only one is in a hand, and it isn't always the same.</summary>
    [Fact]
    public void ADeckHasOneOfEachCentre()
    {
        GladeRecord Glade(string id, string? centre = null) => new() { Id = new(id), Centre = centre == null ? null : new DefinitionId(centre) };
        GladeRecord[] all = [Glade("star"), Glade("quick", "door"), Glade("slow", "door"), Glade("uneven", "door")];
        GladeDeck deck = new(all, MatchRandom.ForGlades(3));
        DefinitionId[] drawn = [.. Enumerable.Range(0, 40).Select(_ => deck.Draw())];
        Assert.Equal(20, drawn.Count(id => id == new DefinitionId("star")));
        Assert.Equal(4, drawn.Distinct().Count());
    }

    private static GladeState WithThirdLock(Match match)
    {
        match.Glades[0].Answers.Add(new GladeAnswer(new("unlock"), Cyan, null));
        return match.Glades[0];
    }
}
