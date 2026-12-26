using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.MapEvents;

/// <summary>The Auditor's kind of contest: one Good is counted in public, and whoever has most pays whoever has least.</summary>
public sealed class AuditorTests
{
    private const int CloseAt = TestMapEvents.FirstCall + TestMapEvents.Stay;

    private static readonly MapEventsRecord _events = TestMapEvents.With(new MapEventRecord
    {
        Id = new("test_auditor"),
        RumourSeconds = TestMapEvents.Rumour,
        StaySeconds = TestMapEvents.Stay,
        Contest = new HoldLeast(LeastPrice: 5, MostPrice: 11, TestMatches.Worker),
        Rewards = [new LevyGoods(250)],
    });

    /// <summary>In 2v2 a Team counts as one, so what is hidden with a partner is counted as well, and each partner pays a quarter of its own.</summary>
    [Fact]
    public void TheTeamWithMostPaysAQuarterToTheTeamWithLeast()
    {
        Match match = Audited(MatchFormat.TwoVsTwo);
        SideId[] sides = [.. MatchFormats.Sides(MatchFormat.TwoVsTwo)];
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + 1);
        Give(match, sides, 41, 20, 7, 30);
        UnitView auditor = Assert.Single(TestDeals.Seen(match, sides[0]).Units, unit => unit.Side == SideId.Neutral);
        HoldLeastView shown = Assert.IsType<HoldLeastView>(TestMapEvents.Seen(match, sides[0]).Current!.Contest);
        Assert.Equal(ShippedGoods.Wood, shown.Good);
        Assert.Equal([41, 20, 7, 30], shown.Sides.Select(side => side.Amount));

        TestMapEvents.RunTo(match, CloseAt + 1);

        Assert.Equal([31, 15, 15, 37], sides.Select(side => WoodOf(match, side)));
        Assert.Equal([1, 1, 2, 2], TestMapEvents.Seen(match, sides[0]).Last!.Sides.Select(share => share.Rank));
        Assert.DoesNotContain(match.Units, unit => unit.Id == auditor.Id);
    }

    [Fact]
    public void NobodyPaysWhenAllHaveTheSameAndTwoThatHaveLeastShareIt()
    {
        SideId[] sides = [.. MatchFormats.Sides(MatchFormat.FreeForAllThree)];
        Match even = Audited(MatchFormat.FreeForAllThree);
        TestMapEvents.RunTo(even, CloseAt + 1);
        Assert.Equal([40, 40, 40], sides.Select(side => WoodOf(even, side)));

        Match shared = Audited(MatchFormat.FreeForAllThree);
        Give(shared, sides, 10, 52, 10);
        TestMapEvents.RunTo(shared, CloseAt + 1);
        Assert.Equal([17, 39, 16], sides.Select(side => WoodOf(shared, side)));
    }

    /// <summary>Without a building that has to do with the Good one has no claim to modesty.</summary>
    [Fact]
    public void ASideThatHasNothingToDoWithTheGoodIsLeftInPeace()
    {
        SideId[] sides = [.. MatchFormats.Sides(MatchFormat.FreeForAllThree)];
        Match match = Audited(MatchFormat.FreeForAllThree, working: 2);
        Give(match, sides, 20, 40, 0);
        TestMapEvents.RunTo(match, CloseAt + 1);
        Assert.Equal([30, 30, 0], sides.Select(side => WoodOf(match, side)));
    }

    [Fact]
    public void AMatchGoesOnTheSameFromAKeyframeDuringTheCount()
    {
        Match match = Audited(MatchFormat.OneVsOne);
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + 2);
        TestKeyframes.AssertPlaysOn(match, () => TestMapEvents.OnFlatGround(_events), each => TestMatches.RunTicks(each, TestMapEvents.Every * TickRate.TicksPerSecond));
    }

    /// <summary>A match in which the first <paramref name="working"/> Sides have a Wood Station.</summary>
    private static Match Audited(MatchFormat format, int working = 4)
    {
        Match match = TestMapEvents.OnFlatGround(_events, format);
        SideId[] sides = [.. MatchFormats.Sides(format)];
        for (int i = 0; i < sides.Length; i++)
        {
            Vector3 place = new(-24f + (i * 14f), 0f, -24f);
            match.AddBuilding(sides[i], TestMatches.Hq, place);
            if (i < working)
            {
                match.AddBuilding(sides[i], TestMatches.Station, place + new Vector3(0f, 0f, 8f));
            }
        }

        return match;
    }

    private static void Give(Match match, SideId[] sides, params int[] wood)
    {
        for (int i = 0; i < sides.Length; i++)
        {
            TestMatches.SetGoods(match, sides[i], ShippedGoods.Of(wood: wood[i]));
        }
    }

    private static int WoodOf(Match match, SideId side) => match.Goods.Available(side, GoodsContext.SideWide, ShippedGoods.Wood);
}
