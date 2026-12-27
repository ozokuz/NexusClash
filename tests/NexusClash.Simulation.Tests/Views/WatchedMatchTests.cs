using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Glades.Perils;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Views;

/// <summary>
/// A match goes on the same whether anybody looks at it or not. What rules and views both keep instead of working it out again may go stale for the one when the other asked first, and then a Host,
/// a Guest and a Replay part ways.
/// </summary>
public sealed class WatchedMatchTests
{
    /// <summary>A second and a half of every kind of building and work there is in Long Combined, with all that research opens.</summary>
    [Fact]
    public void ALargeMatchWithResearchPlaysTheSameWatchedOrNot()
    {
        StagedMatch watched = LargeLongMatch.Declare(MatchFormat.FreeForAllFour, StageScenarios.DefaultSeed, new LargeLongMatchSize { Units = 24, Carts = 4, HasPower = true, HasResearch = true }).Build();
        StagedMatch alone = watched.RestoredTwin();
        AssertAlike(watched.Match, alone.Match, 45, () =>
        {
            watched.Step();
            alone.Step();
        });
    }

    /// <summary>A stone closes a line in the very tick in which a fighter steps over it: too late to count for whoever still has the line as a view saw it.</summary>
    [Fact]
    public void ABorderIsFinishedInTheTickInWhichSomebodyCrossesItWatchedOrNot()
    {
        (Match timed, EntityId stone, EntityId walker) = Bordered();
        long begin = timed.Tick;
        int finished = 0;
        for (; timed.GetBuilding(stone).IsUnderConstruction; finished++)
        {
            timed.Step();
        }

        int crossing = 0;
        SendOver(timed, walker);
        for (; !HasCrossed(timed); crossing++)
        {
            timed.Step();
        }

        (Match watched, _, _) = Bordered();
        (Match alone, _, _) = Bordered();
        AssertAlike(watched, alone, finished, () =>
        {
            foreach (Match match in new[] { watched, alone })
            {
                if (match.Tick == begin + finished - crossing)
                {
                    SendOver(match, walker);
                }

                match.Step();
            }
        });
        Assert.True(HasCrossed(alone), "Nobody crossed it in that tick.");
    }

    /// <summary>A star breaks its last chain, a Weaver wakes and goes for whoever stands beside her, a spark that makes power comes home, and a Storm ends after which peoples judge everybody, all in the two seconds in which one of the two is watched.</summary>
    [Fact]
    public void GladesAtWorkPlayTheSameWatchedOrNot()
    {
        Match watched = WithGlades();
        Match alone = WithGlades();
        int cycle = watched.WeatherCycle;
        AssertAlike(watched, alone, 2 * TickRate.TicksPerSecond, () =>
        {
            watched.Step();
            alone.Step();
        });
        Assert.All(alone.Glades, glade => Assert.True(glade.HasClockRun, $"The clock of {glade.Content} never ran out."));
        Assert.True(alone.IsAtWork(Assert.Single(alone.Burdens)), "The spark never came home.");
        Assert.Contains(alone.StarsInSight(), star => star.Kind == StarKind.Adrift);
        Assert.Contains(alone.Units, unit => unit.Side == SideId.Orange && unit.Hp < unit.MaxHp);
        Assert.True(alone.WeatherCycle > cycle, "The peoples never made up their minds.");
    }

    private static void AssertAlike(Match watched, Match alone, int ticks, System.Action step)
    {
        for (int i = 0; i < ticks; i++)
        {
            Observer.Observe(watched, Viewer.Spectator);
            foreach (SideId side in MatchFormats.Sides(watched.Settings.Format))
            {
                Observer.Observe(watched, Viewer.Of(side));
            }

            step();
            Assert.True(watched.ComputeStateHash() == alone.ComputeStateHash(), $"They part in tick {alone.Tick - 1}.");
        }
    }

    /// <summary>Two stones of a line of Cyan's stand, its people build the third, and a fighter of Orange's waits beside it.</summary>
    private static (Match Match, EntityId Stone, EntityId Walker) Bordered()
    {
        DefinitionId stone = new("border_stone");
        Match match = TestColonies.Begin();
        match.AddBuilding(SideId.Orange, match.FactionOf(SideId.Orange).Hq, new Vector3(24f, 0f, 0f));
        match.AddBuilding(SideId.Cyan, stone, new Vector3(-5.5f, 0f, 12f));
        EntityId site = match.AddBuilding(SideId.Cyan, stone, new Vector3(-5.5f, 0f, 0.5f), underConstruction: true);
        match.StageGoods(site, StoreRole.Site, match.BillOf(match.GetBuilding(site)));
        TestOrders.For(match, MatchOrderKind.Build, TestColonies.WorkersOf(match), site);
        return (match, site, match.SpawnUnit(SideId.Orange, TestWatches.FighterOf(match), new Vector3(-4f, 0f, 6f)));
    }

    /// <summary>A Forbidden and a Perilous Glade whose clocks are about to run out, a rival beside the creature of that one, and a Worker of Cyan's with a Relic almost at its HQ.</summary>
    private static Match WithGlades()
    {
        Match match = TestPerils.Closed("chained_star");
        EntityId lair = match.AddGlade(TestGlades.Middle + new Vector3(0f, 0f, -22f), new("weaver"), TestGlades.Thicket);
        match.StageOpenGlade(match.Glades[0].Id, new("chained_star"));
        match.StageOpenGlade(lair, new("weaver"));
        BurdenRecord spark = match.Mode.Glades!.Catalogue.SelectMany(glade => glade.AllEffects).SelectMany(effect => effect.Burdens).First(burden => burden.Id == new DefinitionId("pocket_star"));
        ((IEventHost)match).HandOutRelic(new ContestResult([new ContestStanding(SideId.Cyan, 1, 1)]) { Glade = match.Glades[0] }, new NexusClash.Simulation.Events.Effects.HandOutRelic([spark]));
        EntityId carrier = TestGlades.Workers(match, SideId.Cyan, 1)[0];
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Cyan, MatchOrder.CarryBurden(SideId.Cyan, [carrier], match.Burdens[0].Id)).Rejection);
        BuildingState home = match.Buildings.First(building => building.Side == SideId.Cyan);
        Assert.True(TestMatches.RunUntil(match, () => match.Burdens[0].IsHeld && Vector3.Distance(match.GetUnit(carrier).Position, home.Position) < (home.Footprint.X * 0.5f) + 2.5f, 120f), "Nobody carried it home.");

        match.SpawnUnit(SideId.Orange, TestColonies.WorkerOf(match), TestPerils.TheOnly(match, "weaver").Position + new Vector3(1.5f, 0f, 0f));
        foreach (GladeState glade in match.Glades)
        {
            glade.ClockEndsAt = match.Tick + (TickRate.TicksPerSecond / 2);
        }

        // One with lamps and lights, and one with a river and people who haul, who fly a flag.
        Assert.False(match.StagePeople(new("long_wicks"), new Vector3(-14f, 0f, 22f)).IsNone);
        EntityId ferry = match.StagePeople(new("dry_ferry"), new Vector3(12f, 0f, 24f));
        Assert.False(ferry.IsNone);
        match.StageLiking(ferry, SideId.Cyan, 3);
        match.StageWeather(WeatherPhase.Storm, 1f);
        return match;
    }

    private static bool HasCrossed(Match match) => match.Dealings!.Of(SideId.Cyan, SideId.Orange).HasCrossed;

    private static void SendOver(Match match, EntityId unit) =>
        match.Submit(SideId.Orange, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Orange, [unit], new Vector3(-9f, 0f, 6f), 1f, 0f));
}
