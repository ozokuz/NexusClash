using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.World.MapGeneration;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>
/// The LAN session in Match setup (ADR 0007): a Guest joining receives the Host's Match settings
/// and every later change, a join no longer loads the arena, and the Host's Start loads it for both
/// through the existing load-arena handshake. Host and an isolated stand-in Guest talk over 127.0.0.1.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LanMatchSetupSessionTests
{
    private const int TimeoutMs = 4000;

    private static readonly MatchSettings _chosen = new(StartingResourcesLevel.Plentiful, DepositYieldLevel.Poor) { Seats = MatchSeats.HostVsGuest };

    private LanSession _host = null!;
    private LanSession? _guest;
    private Node3D? _guestRoot;
    private readonly List<string> _loads = new();

    [BeforeTest]
    public void SetUp()
    {
        _host = LanSession.From(null)!;
        _loads.Clear();
        SceneRoutes.SetLoaderForTesting(_loads.Add);
        _guest = LanTestHelper.CreateStandInSession(out Node3D created);
        _guestRoot = created;
    }

    [AfterTest]
    public void TearDown()
    {
        LanTestHelper.FreeStandInSession(_guest, _guestRoot);
        _host.ShutdownSession(silent: true);
        SceneRoutes.SetLoaderForTesting(null);
        SceneRoutes.ResetMatchSettingsForTesting();
    }

    private void Join(ushort port)
    {
        AssertThat(_host.StartHost(port)).IsTrue();
        AssertThat(_guest!.StartGuest($"127.0.0.1:{port}")).IsTrue();
        bool joined = LanTestHelper.PumpUntil(() => _guest.Phase == LanSessionPhase.InMatchSetup && _host.HasGuest, TimeoutMs, _host, _guest);
        AssertThat(joined).IsTrue();
        AssertThat(LanTestHelper.TakeSeat(_host, _guest, SideId.Orange)).IsTrue();
    }

    [TestCase]
    public void GuestJoiningReceivesTheHostsSettingsWithoutLoadingTheArena()
    {
        _host.UpdateMatchSettings(_chosen);
        Join(17841);

        AssertThat(_guest!.HostMatchSettings).IsEqual(_chosen);
        AssertThat(_host.Phase).IsEqual(LanSessionPhase.InMatchSetup);
        AssertThat(_loads).IsEmpty();
    }

    [TestCase]
    public void EveryHostChangeReachesTheGuest()
    {
        _host.UpdateMatchSettings(_chosen);
        Join(17842);

        MatchSettings changed = _chosen with { DepositYield = DepositYieldLevel.Rich };
        _host.UpdateMatchSettings(changed);
        bool updated = LanTestHelper.PumpUntil(() => _guest!.HostMatchSettings == changed, TimeoutMs, _host, _guest!);

        AssertThat(updated).IsTrue();
        AssertThat(_loads).IsEmpty();
    }

    [TestCase]
    public void StartLoadsTheArenaForBothWithTheHostsSettings()
    {
        _host.UpdateMatchSettings(_chosen);
        Join(17843);

        _host.BeginMatch();
        AssertThat(_loads).ContainsExactly(SceneRoutes.MatchSceneName);
        AssertThat(SceneRoutes.CurrentMatchSettings).IsEqual(_chosen);
        AssertThat(_host.Phase).IsEqual(LanSessionPhase.LoadingArena);

        bool guestLoading = LanTestHelper.PumpUntil(() => _guest!.Phase == LanSessionPhase.LoadingArena, TimeoutMs, _host, _guest!);
        AssertThat(guestLoading).IsTrue();
        AssertThat(_loads).ContainsExactly(SceneRoutes.MatchSceneName, SceneRoutes.MatchSceneName);
    }

    [TestCase]
    public void GuestGeneratesTheHostsMapAtJoinAfterAChangeAndAtStart()
    {
        MatchSettings obstacles = _chosen with
        {
            HiddenMap = true,
            MapSeed = 424243,
            MapPresetName = "Maze",
            MatchPresetName = "Friday night",
            Map = TestMapSettings.Standard(MapShape.Rectangle, 104, 88) with { ObstacleDensity = 70, ObstacleBias = 85 }
        };
        _host.UpdateMatchSettings(obstacles);
        Join(17846);

        AssertThat(_guest!.HostMatchSettings).IsEqual(obstacles);
        AssertThat(GuestFingerprint()).IsEqual(Fingerprint(obstacles));
        AssertThat(Fingerprint(obstacles)).IsNotEqual(Fingerprint(obstacles with { Map = obstacles.Map with { ObstacleDensity = 0, ObstacleBias = 0 } }));

        MatchSettings changed = obstacles with { HiddenMap = false, Map = obstacles.Map with { ObstacleBias = 10 } };
        _host.UpdateMatchSettings(changed);
        bool updated = LanTestHelper.PumpUntil(() => _guest.HostMatchSettings == changed, TimeoutMs, _host, _guest);
        AssertThat(updated).IsTrue();
        AssertThat(GuestFingerprint()).IsEqual(Fingerprint(changed));
        AssertThat(Fingerprint(changed)).IsNotEqual(Fingerprint(obstacles));

        _host.BeginMatch();
        SceneRoutes.ResetMatchSettingsForTesting();
        bool guestLoading = LanTestHelper.PumpUntil(() => _guest.Phase == LanSessionPhase.LoadingArena, TimeoutMs, _host, _guest);
        AssertThat(guestLoading).IsTrue();
        AssertThat(SceneRoutes.CurrentMatchSettings).IsEqual(changed);
    }

    private string GuestFingerprint() => Fingerprint(_guest!.HostMatchSettings);

    private static string Fingerprint(MatchSettings settings)
    {
        var rules = MapGenerationRules.FromConfig(MatchConfig.FromRules(MatchConfig.LoadDefaultRules()));
        return MapGenerator.Generate(settings.Map, settings.MapSeed, rules).Map!.Fingerprint;
    }

    [TestCase]
    public void BeginMatchDoesNothingWithoutAGuest()
    {
        AssertThat(_host.StartHost(17844)).IsTrue();
        _host.BeginMatch();

        AssertThat(_loads).IsEmpty();
        AssertThat(_host.Phase).IsEqual(LanSessionPhase.HostingWaiting);
    }

    [TestCase]
    public void AGuestJoinsAsASpectatorAndStartWaitsUntilItTakesTheOpenSeat()
    {
        _host.UpdateMatchSettings(_chosen);
        AssertThat(_host.StartHost(17847)).IsTrue();
        AssertThat(_guest!.StartGuest("127.0.0.1:17847")).IsTrue();
        bool joined = LanTestHelper.PumpUntil(() => _guest.Phase == LanSessionPhase.InMatchSetup && _host.Roster.Count == 1 && _guest.Roster.Count == 1, TimeoutMs, _host, _guest);

        AssertThat(joined).IsTrue();
        AssertThat(_guest.LocalSeat).IsNull();
        AssertThat(_guest.LocalGuestNumber).IsEqual(1);
        AssertThat(_host.CanBeginMatch).IsFalse();
        _host.BeginMatch();
        AssertThat(_loads).IsEmpty();

        AssertThat(LanTestHelper.TakeSeat(_host, _guest, SideId.Orange)).IsTrue();
        AssertThat(_host.CanBeginMatch).IsTrue();
    }

    [TestCase]
    public void HostWaitsAgainWhenTheGuestDropsDuringMatchSetup()
    {
        Join(17845);

        _guest!.ShutdownSession(silent: true);
        bool waiting = LanTestHelper.PumpUntil(() => !_host.HasGuest, TimeoutMs, _host);

        AssertThat(waiting).IsTrue();
        AssertThat(_host.Phase).IsEqual(LanSessionPhase.HostingWaiting);
        AssertThat(_host.IsListening).IsTrue();
    }
}
