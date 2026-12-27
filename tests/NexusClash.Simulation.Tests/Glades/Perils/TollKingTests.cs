using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades.Perils;

/// <summary>The King of Here: a toll, and a way in behind him.</summary>
public sealed class TollKingTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;

    /// <summary>He is paid after each Storm. With nothing to pay with, his people attack.</summary>
    [Fact]
    public void WhoCannotPayTheTollIsAtWar()
    {
        Match match = TestPerils.Opened("toll_king");
        TestPerils.Begin(match, "toll", 1);
        int deposits = match.Deposits.Count;
        TestPerils.WaitForAnswer(match, "toll", 20f);
        Assert.Equal(deposits + 2, match.Deposits.Count);
        EntityId hq = TestColonies.HqOf(match);
        TestColonies.Empty(match, hq);
        match.StageWeather(WeatherPhase.Storm, 1f, number: 3);
        TestMatches.RunTicks(match, 2 * TickRate.TicksPerSecond);

        UnitState near = match.GetUnit(match.SpawnUnit(Cyan, TestColonies.WorkerOf(match), TestGlades.Middle + new Vector3(4f, 0f, 0f)));
        int hp = near.Hp;
        Assert.True(TestMatches.RunUntil(match, () => near.Hp < hp, 10f));
    }

    /// <summary>Whoever takes his store has every people on the Map against it, for as long as after an attack.</summary>
    [Fact]
    public void WhoeverRobsHimIsWelcomeNowhere()
    {
        Match match = TestPerils.Opened("toll_king");
        PeoplesRecord rules = match.Mode.Events!.Peoples!;
        EntityId people = match.StagePeople(rules.Catalogue[0].Id, new Vector3(-14f, 0f, 26f));
        Assert.False(people.IsNone);
        int fighters = match.ContentOf(match.Glades[0]).Find(new("gate"))!.Fighters;
        EntityId[] force = [.. Enumerable.Range(0, fighters).Select(i => match.SpawnUnit(Cyan, TestPerils.Guard, TestGlades.Edge(Cyan) + new Vector3(-1f, 0f, i - 2f)))];
        Assert.True(TestMatches.Order(match, Cyan, MatchOrder.ForceGlade(Cyan, force, match.Glades[0].Id, new("gate"))).Succeeded);
        TestPerils.WaitForAnswer(match, "gate", 80f);
        Assert.Equal((LikingReason.TookStore, 0), (TestPeoples.Liking(match, Cyan).Notes[^1].Reason, TestPeoples.Liking(match, Orange).GrudgeCycles));
        Assert.True(TestPeoples.Liking(match, Cyan).GrudgeCycles >= rules.GrudgeCycles);
    }

    /// <summary>His people can only be fed through a lane he doesn't look at.</summary>
    [Fact]
    public void HisPeopleLeaveThroughASecondLane()
    {
        Match match = TestPerils.Opened("toll_king");
        EntityId camp = TestGlades.AddCamp(match, Cyan);
        Assert.Equal(OrderRejection.NeedsSecondLane, TestGlades.Choose(match, Cyan, camp, new("feed")));
        TestGlades.CutIn(match, Orange, TestGlades.Workers(match, Orange, 3));
        Assert.Equal(OrderRejection.None, TestGlades.Choose(match, Cyan, camp, new("feed")));
        TestGlades.Bring(match, camp, new("rations"), 15);
        TestGlades.Crew(match, Cyan, camp, TestGlades.Workers(match, Cyan, 2));
        int before = TestPerils.PeopleOf(match, Cyan);
        TestPerils.WaitForAnswer(match, "feed", 50f);
        Assert.Equal(before + 12, TestPerils.PeopleOf(match, Cyan));
        Assert.Equal("king", Assert.Single(match.Units, unit => unit.Side == SideId.Neutral).Definition.Value);
    }
}
