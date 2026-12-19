using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Systems.Lan;
using NexusClash.World;
using NexusClash.Tests.Shared;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Net;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>
/// The Host sends only the Map seed and the Shape and size; the Guest generates the same Map from
/// them (ADR 0008), and a Solo match on the same settings builds that Map too.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LanMapAgreementTests
{
    private static readonly MatchSettings _hostSettings = MatchSettings.Default with
    {
        Seats = MatchSeats.HostVsGuest,
        Map = TestMapSettings.Standard(MapShape.Hourglass, 88, 120),
        MapSeed = 90017
    };

    [TestCase]
    public void GuestBuildsTheHostsMapFromTheReceivedSettings()
    {
        using PacketWriter writer = new();
        LanMessages.WriteMatchSettings(writer, _hostSettings);
        using PacketReader reader = new(writer.ToArray());
        MatchSettings received = LanMessages.ReadMatchSettings(reader);

        GeneratedMap hostMap = BuildMap(NetworkRole.LanHost, _hostSettings);
        GeneratedMap guestMap = BuildMap(NetworkRole.LanGuest, received);
        GeneratedMap soloMap = BuildMap(NetworkRole.Solo, _hostSettings with { Seats = MatchSeats.HostVsBot });

        AssertThat(received.MapSeed).IsEqual(90017);
        AssertThat(received.Map).IsEqual(_hostSettings.Map);
        AssertThat(guestMap.Fingerprint).IsEqual(hostMap.Fingerprint);
        AssertThat(guestMap.PlayerHq).IsEqual(hostMap.PlayerHq);
        AssertThat(guestMap.OrangeHq).IsEqual(hostMap.OrangeHq);
        AssertThat(soloMap.Fingerprint).IsEqual(hostMap.Fingerprint);
        AssertThat(hostMap.Settings.Shape).IsEqual(MapShape.Hourglass);
    }

    private static GeneratedMap BuildMap(NetworkRole mode, MatchSettings settings)
    {
        Node3D? host = null;
        try
        {
            SceneRoutes.UseMatchSettings(settings);
            NavSceneRoot nav = mode == NetworkRole.Solo
                ? UiTestHelper.CreateMatchScene(out host)
                : LanTestHelper.CreateLanMatchScene(mode, out host);
            GeneratedMap map = nav.MatchController.Map!;
            AssertThat(nav.Arena!.PlayerHq.GlobalPosition).IsEqual(map.PlayerHq.ToGodot());
            AssertThat(nav.Arena.OrangeHq.GlobalPosition).IsEqual(map.OrangeHq.ToGodot());
            return map;
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(host);
        }
    }
}
