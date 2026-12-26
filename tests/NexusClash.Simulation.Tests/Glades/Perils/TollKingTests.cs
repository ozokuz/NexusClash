using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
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
