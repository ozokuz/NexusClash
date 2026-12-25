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
        SceneRoutes.SceneChanger = _loads.Add;
        _guest = LanTestHelper.CreateStandInSession(out Node3D created);
        _guestRoot = created;
    }

    [AfterTest]
    public void TearDown()
    {
        LanTestHelper.FreeStandInSession(_guest, _guestRoot);
        _host.ShutdownSession(silent: true);
        SceneRoutes.SceneChanger = null;
        TestSceneRoutes.Reset();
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
        ushort port = LanTestHelper.FreePort();
        _host.UpdateMatchSettings(_chosen);
        Join(port);

        AssertThat(_guest!.HostMatchSettings).IsEqual(_chosen);
        AssertThat(_host.Phase).IsEqual(LanSessionPhase.InMatchSetup);
        AssertThat(_loads).IsEmpty();
    }

    [TestCase]
    public void EveryHostChangeReachesTheGuest()
    {
        ushort port = LanTestHelper.FreePort();
        _host.UpdateMatchSettings(_chosen);
        Join(port);

        MatchSettings changed = _chosen with { DepositYield = DepositYieldLevel.Rich };
        _host.UpdateMatchSettings(changed);
        bool updated = LanTestHelper.PumpUntil(() => _guest!.HostMatchSettings == changed, TimeoutMs, _host, _guest!);

        AssertThat(updated).IsTrue();
        AssertThat(_loads).IsEmpty();
    }

    [TestCase]
    public void StartLoadsTheArenaForBothWithTheHostsSettings()
    {
        ushort port = LanTestHelper.FreePort();
        _host.UpdateMatchSettings(_chosen);
        Join(port);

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
        ushort port = LanTestHelper.FreePort();
        MatchSettings obstacles = _chosen with
        {
            HiddenMap = true,
            MapSeed = 424243,
            MapPresetName = "Maze",
            MatchPresetName = "Friday night",
            Map = TestMapSettings.Standard(MapShape.Rectangle, 104, 88) with { ObstacleDensity = 70, ObstacleBias = 85 }
        };
        _host.UpdateMatchSettings(obstacles);
        Join(port);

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
        TestSceneRoutes.Reset();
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
        ushort port = LanTestHelper.FreePort();
        AssertThat(_host.StartHost(port)).IsTrue();
        _host.BeginMatch();

        AssertThat(_loads).IsEmpty();
        AssertThat(_host.Phase).IsEqual(LanSessionPhase.HostingWaiting);
    }

    [TestCase]
    public void AGuestJoinsAsASpectatorAndStartWaitsUntilItTakesTheOpenSeat()
    {
        ushort port = LanTestHelper.FreePort();
        _host.UpdateMatchSettings(_chosen);
        AssertThat(_host.StartHost(port)).IsTrue();
        AssertThat(_guest!.StartGuest($"127.0.0.1:{port}")).IsTrue();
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
        ushort port = LanTestHelper.FreePort();
        Join(port);

        _guest!.ShutdownSession(silent: true);
        bool waiting = LanTestHelper.PumpUntil(() => !_host.HasGuest, TimeoutMs, _host);

        AssertThat(waiting).IsTrue();
        AssertThat(_host.Phase).IsEqual(LanSessionPhase.HostingWaiting);
        AssertThat(_host.IsListening).IsTrue();
    }

    /// <summary>Loading an arena blocks the main thread, so a slow computer answers nobody for longer than a dropped player may in a match.</summary>
    [TestCase]
    public void AnArenaThatLoadsSlowlyDoesNotDropTheGuest()
    {
        _host.UpdateMatchSettings(_chosen);
        Join(LanTestHelper.FreePort());

        _host.BeginMatch();
        AssertThat(LanTestHelper.PumpUntil(() => _guest!.Phase == LanSessionPhase.LoadingArena, TimeoutMs, _host, _guest!)).IsTrue();
        _host.NotifyLocalArenaLoaded();
        // Only the Host goes on; the Guest is still loading.
        LanTestHelper.PumpUntil(() => !_host.HasGuest, 7500, _host);
        _guest!.NotifyLocalArenaLoaded();

        AssertThat(LanTestHelper.PumpUntil(() => _host.Phase == LanSessionPhase.Playing && _guest.Phase == LanSessionPhase.Playing,
            TimeoutMs, _host, _guest)).IsTrue();
    }
}
