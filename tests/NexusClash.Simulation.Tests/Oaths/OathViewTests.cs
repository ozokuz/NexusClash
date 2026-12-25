using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Oaths;

/// <summary>What the Side itself, an ally, an enemy and a Spectator see of a Side's Oaths, on the Host and over LAN.</summary>
public sealed class OathViewTests
{
    // In 2v2 Cyan and Orange are one Team; Lime and Magenta the other.
    private static readonly Viewer _owner = Viewer.Of(SideId.Cyan);
    private static readonly Viewer _ally = Viewer.Of(SideId.Orange);
    private static readonly Viewer _enemy = Viewer.Of(SideId.Lime);
    private static readonly Viewer[] _everyone = [_owner, _ally, _enemy, Viewer.Spectator];

    private static Match NewMatch(params OathRecord[] oaths) => TestSwearers.OnFlatGround(MatchFormat.TwoVsTwo, fogOfWar: true, oaths: oaths);

    /// <summary>Cyan's Rule state as <paramref name="viewer"/> sees it; a Guest gets just the same.</summary>
    private static ValueList<RuleStateView> See(Match match, Viewer viewer)
    {
        MatchView view = Observer.Observe(match, viewer);
        Assert.Equal(view with { Fog = null }, MatchSnapshot.Decode(MatchSnapshot.Encode(view, [])).View);
        Assert.All(view.Sides.Where(side => side.Side != SideId.Cyan), side => Assert.Empty(side.RuleStates));
        return view.SideOf(SideId.Cyan)!.RuleStates;
    }

    private static void SeenOnlyByTheOwnerAndSpectators(Match match, RuleStateView expected)
    {
        Assert.Equal([expected], See(match, _owner));
        Assert.Equal([expected], See(match, Viewer.Spectator));
        Assert.Empty(See(match, _ally));
        Assert.Empty(See(match, _enemy));
    }

    [Fact]
    public void OnlyTheSideAndSpectatorsSeeThatItHasNoStoneAndWhatItIsOffered()
    {
        Match match = NewMatch();
        TestMatches.RunTicks(match, 1);
        SeenOnlyByTheOwnerAndSpectators(match, new RuleStateView(OathsRecord.Rule, OathStatus.NoPlace) { IsPrivate = true });

        EntityId stone = TestSwearers.RaiseStone(match);
        RuleStateView offered = new(OathsRecord.Rule, OathStatus.Offered)
        {
            Choices = [.. TestSwearers.OathsOf(match).Offers],
            CanChoose = true,
            IsPrivate = true,
        };
        SeenOnlyByTheOwnerAndSpectators(match, offered);

        TestDamage.Destroy(match, stone);
        SeenOnlyByTheOwnerAndSpectators(match, offered with { CanChoose = false });
    }

    [Fact]
    public void EveryoneSeesTheSwornOathItsProgressAndTimeLeft()
    {
        OathRecord oath = TestSwearers.OathOf(OathTask.HoldGround) with { Seconds = 20f, HoldSeconds = 10f };
        Match match = NewMatch(oath);
        TestSwearers.Spawn(match, SideId.Cyan, TestSwearers.Brawler, new Vector3(3f, 0f, 0f), 4);
        TestSwearers.RaiseStone(match);
        TestSwearers.Swear(match, oath.Id);
        TestMatches.RunTicks(match, (5 * TickRate.TicksPerSecond) - 1);

        foreach (Viewer viewer in _everyone)
        {
            RuleStateView state = Assert.Single(See(match, viewer));
            Assert.Equal((OathsRecord.Rule, OathStatus.Sworn, oath.Id), (state.Rule, state.Status, state.Subject));
            Assert.Equal(15f, state.SecondsLeft!.Value, 0.001f);
            Assert.Equal([new RuleMeasure(new("forward"), 4, 4), new RuleMeasure(OathStatus.Held, 5, 10)], state.Measures);
            Assert.Empty(state.Choices);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EveryoneSeesHowTheLastOneEndedAndTheWeakness(bool kept)
    {
        OathRecord oath = TestSwearers.OathOf(OathTask.DestroyBuildings) with { Seconds = 1f };
        Match match = NewMatch(oath);
        EntityId station = match.AddBuilding(SideId.Lime, TestMatches.Station, new Vector3(6f, 0f, 8f));
        TestSwearers.RaiseStone(match);
        TestSwearers.Swear(match, oath.Id);
        if (kept)
        {
            TestDamage.Destroy(match, station, by: SideId.Cyan);
        }
        else
        {
            TestMatches.RunTicks(match, TickRate.TicksPerSecond - 1);
        }

        foreach (Viewer viewer in _everyone)
        {
            ValueList<RuleStateView> states = See(match, viewer);
            Assert.Equal((kept ? OathStatus.Kept : OathStatus.Broken, oath.Id), (states[0].Status, states[0].Subject));
            Assert.Equal(TestSwearers.RestSeconds, states[0].SecondsLeft!.Value, 0.001f);
            Assert.Equal(kept ? [] : new List<DefinitionId> { OathStatus.Weakened }, states.Skip(1).Select(state => state.Status));
        }
    }
}
