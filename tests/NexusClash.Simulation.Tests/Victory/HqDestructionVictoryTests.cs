using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Victory;

namespace NexusClash.Simulation.Tests.Victory;

/// <summary>The HQ destruction victory rule: Defeat, placings, Draw, Surrender and the second-HQ rule.</summary>
public sealed class HqDestructionVictoryTests
{
    private static Match MatchWithHqs(MatchFormat format, out Dictionary<SideId, EntityId> hqs)
    {
        Match match = new(new MatchStartSettings(format, 7), TestMatches.Definitions(), new DotRecastPathfinder(MapTerrain.CreateFlat(64, 64)));
        hqs = new();
        float x = -24f;
        foreach (SideId side in MatchFormats.Sides(format))
        {
            hqs[side] = match.AddBuilding(side, TestMatches.Hq, new Vector3(x, 0f, 0f));
            x += 14f;
        }

        return match;
    }

    private static void Destroy(Match match, EntityId building) => match.DamageBuilding(building, match.GetBuilding(building).Hp);

    [Fact]
    public void LosingTheLastHqDefeatsTheSideAndTheOtherTeamWins()
    {
        Match match = MatchWithHqs(MatchFormat.OneVsOne, out Dictionary<SideId, EntityId> hqs);
        EntityId worker = match.SpawnRobot(SideId.Orange, TestMatches.Worker, new Vector3(-10f, 0f, 5f));
        TestMatches.RunTicks(match, 3);
        Destroy(match, hqs[SideId.Orange]);

        match.RunSidePhase(matchEnded: false);

        Assert.True(match.Outcome.IsOver);
        Assert.Equal(MatchFormats.TeamOf(MatchFormat.OneVsOne, SideId.Cyan), match.Outcome.WinningTeam);
        Assert.False(match.Outcome.IsDraw);
        Assert.Equal(MatchEndReason.HqDestroyed, match.Outcome.EndReason);
        Assert.Equal(3, match.Outcome.FinalTick);
        Assert.True(match.IsDefeated(SideId.Orange));
        Assert.False(match.TryGetRobot(worker, out RobotState doomed) && doomed.IsAlive);
        SideDefeated defeated = Assert.Single(match.TickEvents.OfType<SideDefeated>());
        Assert.Equal((SideId.Orange, 2), (defeated.Side, defeated.Placing));
        Assert.Equal(match.Outcome, Assert.Single(match.TickEvents.OfType<MatchEnded>()).Outcome);
        Assert.DoesNotContain(match.Buildings, b => b.Side == SideId.Orange);

        match.RunMovementPhase();
        Assert.False(match.TryGetRobot(worker, out _));
    }

    [Fact]
    public void ASecondFinishedHqKeepsTheSideIn()
    {
        Match match = MatchWithHqs(MatchFormat.OneVsOne, out Dictionary<SideId, EntityId> hqs);
        EntityId second = match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(20f, 0f, 20f));
        Destroy(match, hqs[SideId.Orange]);
        TestMatches.RunTicks(match, 1);
        Assert.False(match.IsDefeated(SideId.Orange));

        Destroy(match, second);
        TestMatches.RunTicks(match, 1);
        Assert.True(match.IsDefeated(SideId.Orange));
    }

    [Fact]
    public void AnHqConstructionSiteDoesNotKeepTheSideIn()
    {
        Match match = MatchWithHqs(MatchFormat.OneVsOne, out Dictionary<SideId, EntityId> hqs);
        match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(20f, 0f, 20f), underConstruction: true);
        Destroy(match, hqs[SideId.Orange]);
        TestMatches.RunTicks(match, 1);

        Assert.True(match.IsDefeated(SideId.Orange));
    }

    [Fact]
    public void SidesFallingInTheSameTickShareAPlacing()
    {
        Match match = MatchWithHqs(MatchFormat.FreeForAllFour, out Dictionary<SideId, EntityId> hqs);
        Destroy(match, hqs[SideId.Orange]);
        Destroy(match, hqs[SideId.Lime]);
        TestMatches.RunTicks(match, 1);

        Assert.False(match.Outcome.IsOver);
        ValueListAssert(match.Outcome.DefeatGroups, [SideId.Orange, SideId.Lime]);
        List<SideDefeated> events = DefeatEvents(match);
        Assert.All(events, e => Assert.Equal(3, e.Placing));
    }

    [Fact]
    public void LosingTheLastHqsTogetherIsADraw()
    {
        Match match = MatchWithHqs(MatchFormat.OneVsOne, out Dictionary<SideId, EntityId> hqs);
        Destroy(match, hqs[SideId.Cyan]);
        Destroy(match, hqs[SideId.Orange]);
        match.RunSidePhase(matchEnded: false);

        Assert.True(match.Outcome.IsOver);
        Assert.True(match.Outcome.IsDraw);
        Assert.Null(match.Outcome.WinningTeam);
        Assert.Single(match.Outcome.DefeatGroups);
    }

    [Fact]
    public void SurrenderDefeatsAtOnceButAnAllyKeepsTheTeamIn()
    {
        Match match = MatchWithHqs(MatchFormat.TwoVsTwo, out _);
        match.Surrender(SideId.Cyan);

        Assert.True(match.IsDefeated(SideId.Cyan));
        Assert.False(match.Outcome.IsOver);
        Assert.Equal(MatchEndReason.Surrendered, Assert.Single(match.TickEvents.OfType<SideDefeated>()).Reason);

        match.Surrender(SideId.Orange);
        Assert.True(match.Outcome.IsOver);
        Assert.Equal(MatchFormats.TeamOf(MatchFormat.TwoVsTwo, SideId.Lime), match.Outcome.WinningTeam);
        Assert.Equal(MatchEndReason.Surrendered, match.Outcome.EndReason);
    }

    [Fact]
    public void ASideWithoutAnHqIsNotDefeatedUntilItLosesOne()
    {
        Match match = TestMatches.OnFlatGround();
        match.SpawnRobot(SideId.Cyan, TestMatches.Worker, Vector3.Zero);
        TestMatches.RunTicks(match, 2);

        Assert.Empty(match.Outcome.DefeatGroups);
    }

    [Fact]
    public void TheOutcomeIsHashedAndKeyframed()
    {
        Match match = MatchWithHqs(MatchFormat.OneVsOne, out _);
        SimulationKeyframe before = match.CaptureKeyframe();
        match.Surrender(SideId.Orange);
        ulong ended = match.ComputeStateHash();
        Assert.NotEqual(before.StateHash, ended);
        SimulationKeyframe after = match.CaptureKeyframe();

        match.RestoreKeyframe(before);
        Assert.Equal(MatchOutcome.Ongoing, match.Outcome);
        Assert.Equal(before.StateHash, match.ComputeStateHash());

        match.RestoreKeyframe(after);
        Assert.True(match.Outcome.IsOver);
        Assert.True(match.IsDefeated(SideId.Orange));
        Assert.Equal(ended, match.ComputeStateHash());
    }

    [Fact]
    public void ADefeatedSideCannotSurrenderAgainOrBeDefeatedTwice()
    {
        Match match = MatchWithHqs(MatchFormat.TwoVsTwo, out _);
        match.Surrender(SideId.Lime);
        match.Surrender(SideId.Lime);

        Assert.Equal(SideId.Lime, Assert.Single(DefeatEvents(match)).Side);
        ValueListAssert(match.Outcome.DefeatGroups, [SideId.Lime]);
        Assert.False(match.Outcome.IsOver);
    }

    [Fact]
    public void FreeForAllPlacingsFollowTheOrderOfDefeat()
    {
        Match match = MatchWithHqs(MatchFormat.FreeForAllFour, out Dictionary<SideId, EntityId> hqs);
        Destroy(match, hqs[SideId.Orange]);
        TestMatches.RunTicks(match, 1);
        match.Surrender(SideId.Cyan);
        Assert.False(match.Outcome.IsOver);
        Destroy(match, hqs[SideId.Lime]);
        TestMatches.RunTicks(match, 1);

        Assert.True(match.Outcome.IsOver);
        Assert.Equal(MatchFormats.TeamOf(MatchFormat.FreeForAllFour, SideId.Magenta), match.Outcome.WinningTeam);
        Assert.Equal(
            [[SideId.Orange], [SideId.Cyan], [SideId.Lime]],
            match.Outcome.DefeatGroups.Select(group => group.ToArray()).ToArray());
    }

    [Fact]
    public void IdleRobotsRecoverBesideAFinishedSecondHqButNotBesideItsSite()
    {
        Match match = MatchWithHqs(MatchFormat.OneVsOne, out _);
        EntityId secondHq = match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(20f, 0f, 20f), underConstruction: true);
        EntityId robot = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(24f, 0f, 20f));

        Assert.False(match.IsWithinOwnHqHealRange(match.GetRobot(robot)));

        match.FinishConstruction(secondHq);

        Assert.True(match.IsWithinOwnHqHealRange(match.GetRobot(robot)));
    }

    private static List<SideDefeated> DefeatEvents(Match match) => match.TickEvents.OfType<SideDefeated>().ToList();

    private static void ValueListAssert(IReadOnlyList<ValueList<SideId>> groups, SideId[] expected)
    {
        Assert.Equal(expected, Assert.Single(groups).ToArray());
    }
}
