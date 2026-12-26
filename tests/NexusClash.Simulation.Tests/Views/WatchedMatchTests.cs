using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Views;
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

    private static bool HasCrossed(Match match) => match.Dealings!.Of(SideId.Cyan, SideId.Orange).HasCrossed;

    private static void SendOver(Match match, EntityId unit) =>
        match.Submit(SideId.Orange, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Orange, [unit], new Vector3(-9f, 0f, 6f), 1f, 0f));
}
