using GdUnit4;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Victory;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>
/// A LAN Guest's own match (ADR 0010): it plays the Seat it took, or spectates without one; it
/// plays each defeat and the end from the Host's snapshots, so its placings match the Host's results screen, and a
/// Spectator's snapshot carries every Side's Stockpile.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LanGuestPlacingsTests
{
    private static readonly MatchSettings _freeForAll = MatchSettings.Default with
    {
        Format = MatchFormat.FreeForAllThree,
        Seats = MatchSeats.Of(SeatOccupant.Host, SeatOccupant.Guest, SeatOccupant.Guest),
        MapSeed = 5150,
    };

    private Node3D? _root;

    [AfterTest]
    public void TearDown()
    {
        LanTestHelper.CleanupLanAndUi(_root);
        _root = null;
    }

    [TestCase]
    public void AGuestHearsEachDefeatSoItsPlacingsMatchTheHosts()
    {
        NavSceneRoot nav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out Node3D created, _freeForAll, SideId.Lime);
        _root = created;
        MatchController match = nav.Arena!.MatchController;

        AssertThat(match.LocalSide).IsEqual(SideId.Lime);
        AssertThat(match.IsSpectating).IsFalse();
        AssertThat(match.LocalHq).IsNotNull();

        MatchOutcome orangeOut = MatchOutcome.Ongoing with { DefeatGroups = [[SideId.Orange]] };
        match.LanSync!.ApplyGuestSnapshot(LanTestHelper.OutcomeSnapshot(
            Viewer.Of(SideId.Lime), 10, orangeOut, new SideDefeated(10, SideId.Orange, default, 3, MatchEndReason.HqDestroyed)));
        AssertThat(match.IsDefeated(SideId.Orange)).IsTrue();
        AssertThat(match.HasMatchEnded).IsFalse();

        MatchOutcome over = orangeOut with
        {
            IsOver = true,
            WinningTeam = match.TeamOf(SideId.Cyan),
            EndReason = MatchEndReason.HqDestroyed,
            DefeatGroups = [[SideId.Orange], [SideId.Lime]],
            FinalTick = 20,
        };
        match.LanSync.ApplyGuestSnapshot(LanTestHelper.OutcomeSnapshot(
            Viewer.Spectator, 20, over,
            new SideDefeated(20, SideId.Lime, default, 2, MatchEndReason.HqDestroyed),
            new MatchEnded(20, SideId.Lime, default, over)));
        AssertThat(match.IsSpectating).IsTrue();

        AssertThat(match.Result).IsEqual(MatchResult.Defeat);
        AssertThat(match.Placings.Count).IsEqual(3);
        AssertThat(match.Placings[0]).ContainsExactly(SideId.Cyan);
        AssertThat(match.Placings[1]).ContainsExactly(SideId.Lime);
        AssertThat(match.Placings[2]).ContainsExactly(SideId.Orange);
        AssertThat(match.LosingSide).IsEqual(SideId.Lime);
    }

    [TestCase]
    public void ASpectatingGuestControlsNothingAndSeesEveryStockpile()
    {
        NavSceneRoot nav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out Node3D created, _freeForAll, null);
        _root = created;
        MatchController match = nav.Arena!.MatchController;

        AssertThat(match.HoldsSeat).IsFalse();
        AssertThat(match.IsSpectating).IsTrue();
        AssertThat(match.ControlledSide).IsNull();
        AssertThat(match.FogOfWar!.SpectatorView).IsNotNull();

        MatchView view = new(
            1,
            0,
            Viewer.Spectator,
            [
                new SideView(SideId.Cyan, new TeamId(0), new DefinitionId("clankers"), false, ShippedGoods.Of(1, 2, 3, 4, 5), 0, 50),
                new SideView(SideId.Lime, new TeamId(2), new DefinitionId("clankers"), false, ShippedGoods.Of(9, 8, 7, 6, 5), 1, 50),
            ],
            [],
            [],
            [],
            null,
            MatchOutcome.Ongoing);
        var decoded = MatchSnapshot.Decode(MatchSnapshot.Encode(view, []));
        match.LanSync!.ApplyGuestSnapshot(decoded);

        AssertThat(match.GoodsOf(SideId.Cyan)).IsEqual(ShippedGoods.Of(1, 2, 3, 4, 5));
        AssertThat(match.GoodsOf(SideId.Lime)).IsEqual(ShippedGoods.Of(9, 8, 7, 6, 5));

        MatchOutcome over = MatchOutcome.Ongoing with
        {
            IsOver = true,
            WinningTeam = match.TeamOf(SideId.Orange),
            EndReason = MatchEndReason.HqDestroyed,
            DefeatGroups = [[SideId.Cyan, SideId.Lime]],
            FinalTick = 5,
        };
        match.LanSync.ApplyGuestSnapshot(LanTestHelper.OutcomeSnapshot(Viewer.Spectator, 5, over, new MatchEnded(5, SideId.Cyan, default, over)));
        AssertThat(match.Result).IsEqual(MatchResult.Spectated);
    }
}
