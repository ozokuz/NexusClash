using GdUnit4;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Views;
using NexusClash.Systems.FogOfWar;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>
/// A LAN Guest that spectates a Team's view (a Defeated 2v2 Guest whose ally plays on, or a
/// Spectator who picks a Team) draws that Team's fog from the views the Host sent, as its own fog
/// is drawn: it runs no match whose fog it could read.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LanSpectatorFogTests
{
    private static readonly MatchSettings _twoVsTwo = MatchSettings.Default with
    {
        Format = MatchFormat.TwoVsTwo,
        Seats = MatchSeats.Of(SeatOccupant.Host, SeatOccupant.Guest, SeatOccupant.Bot, SeatOccupant.Bot),
    };

    private Node3D? _root;

    [AfterTest]
    public void TearDown()
    {
        LanTestHelper.CleanupLanAndUi(_root);
        _root = null;
    }

    /// <summary>What the Host sent after Orange surrendered, and where the Teams' starting HQs stand.</summary>
    private sealed record HostSent(byte[] OrangeSnapshot, byte[] SpectatorSnapshot, Vector3 CyanHq, Vector3 LimeHq);

    private HostSent SurrenderOrangeOnTheHost()
    {
        NavSceneRoot nav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out Node3D root, _twoVsTwo, SideId.Orange);
        _root = root;
        MatchController host = nav.Arena!.MatchController;
        host.Surrender(SideId.Orange);
        AssertThat(host.IsDefeated(SideId.Orange)).IsTrue();
        AssertThat(host.HasMatchEnded).IsFalse();

        NexusClash.Simulation.Matches.Match simulation = host.Simulation!;
        byte[] Snapshot(Viewer viewer) => MatchSnapshot.Encode(
            Observer.Observe(simulation, viewer),
            [.. Observer.FilterEvents(host.LastTick!.Events, null, simulation, viewer)]);

        HostSent sent = new(
            Snapshot(Viewer.Of(SideId.Orange)),
            Snapshot(Viewer.Spectator),
            host.GetHq(SideId.Cyan)!.GlobalPosition,
            host.GetHq(SideId.Lime)!.GlobalPosition);
        LanTestHelper.CleanupLanAndUi(root);
        _root = null;
        return sent;
    }

    private MatchController StartGuest(SideId? seat)
    {
        NavSceneRoot nav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out Node3D root, _twoVsTwo, seat);
        _root = root;
        return nav.Arena!.MatchController;
    }

    [TestCase]
    public void ADefeatedGuestWhoseAllyPlaysOnDrawsTheTeamsFog()
    {
        HostSent sent = SurrenderOrangeOnTheHost();
        MatchController guest = StartGuest(SideId.Orange);
        FogOfWarSystem fog = guest.FogOfWar!;

        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, sent.OrangeSnapshot);

        AssertThat(guest.IsSpectating).IsTrue();
        AssertThat(fog.SpectatorView).IsEqual(FogView.Of(SideId.Cyan, SideId.Orange));
        AssertThat(fog.GetPlayerVisibilityAt(sent.CyanHq)).IsEqual(VisibilityState.Visible);
        AssertThat(fog.GetPlayerVisibilityAt(sent.LimeHq)).IsEqual(VisibilityState.Unexplored);
    }

    [TestCase]
    public void ASpectatorGuestDrawsTheFogOfTheTeamItPicks()
    {
        HostSent sent = SurrenderOrangeOnTheHost();
        MatchController guest = StartGuest(null);
        FogOfWarSystem fog = guest.FogOfWar!;

        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, sent.SpectatorSnapshot);
        AssertThat(fog.SpectatorView).IsEqual(FogView.FullReveal);
        AssertThat(guest.GetHq(SideId.Lime)!.IsVisibleToPlayer).IsTrue();

        fog.ShowSpectatorView(FogView.Of(SideId.Cyan, SideId.Orange));
        AssertThat(fog.GetPlayerVisibilityAt(sent.CyanHq)).IsEqual(VisibilityState.Visible);
        AssertThat(fog.GetPlayerVisibilityAt(sent.LimeHq)).IsEqual(VisibilityState.Unexplored);
        AssertThat(guest.GetHq(SideId.Lime)!.IsVisibleToPlayer).IsFalse();

        fog.ShowSpectatorView(FogView.Of(SideId.Lime, SideId.Magenta));
        AssertThat(fog.GetPlayerVisibilityAt(sent.LimeHq)).IsEqual(VisibilityState.Visible);
        AssertThat(fog.GetPlayerVisibilityAt(sent.CyanHq)).IsEqual(VisibilityState.Unexplored);
        AssertThat(guest.GetHq(SideId.Lime)!.IsVisibleToPlayer).IsTrue();
        AssertThat(guest.GetHq(SideId.Cyan)!.IsVisibleToPlayer).IsFalse();
    }
}
