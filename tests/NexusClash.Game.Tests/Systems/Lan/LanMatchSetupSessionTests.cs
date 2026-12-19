using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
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

    private static readonly MatchSettings chosen = new(StartingResourcesLevel.Plentiful, DepositYieldLevel.Poor) { Seats = MatchSeats.HostVsGuest };

    private LanSession host = null!;
    private LanSession? guest;
    private Node3D? guestRoot;
    private readonly List<string> loads = new();

    [BeforeTest]
    public void SetUp()
    {
        host = LanSession.From(null)!;
        loads.Clear();
        SceneRoutes.SetLoaderForTesting(loads.Add);
        guest = LanTestHelper.CreateStandInSession(out Node3D created);
        guestRoot = created;
    }

    [AfterTest]
    public void TearDown()
    {
        LanTestHelper.FreeStandInSession(guest, guestRoot);
        host.ShutdownSession(silent: true);
        SceneRoutes.SetLoaderForTesting(null);
        SceneRoutes.ResetMatchSettingsForTesting();
    }

    private void Join(ushort port)
    {
        AssertThat(host.StartHost(port)).IsTrue();
        AssertThat(guest!.StartGuest($"127.0.0.1:{port}")).IsTrue();
        bool joined = LanTestHelper.PumpUntil(() => guest.Phase == LanSessionPhase.InMatchSetup && host.HasGuest, TimeoutMs, host, guest);
        AssertThat(joined).IsTrue();
        AssertThat(LanTestHelper.TakeSeat(host, guest, SideId.Orange)).IsTrue();
    }

    [TestCase]
    public void GuestJoiningReceivesTheHostsSettingsWithoutLoadingTheArena()
    {
        host.UpdateMatchSettings(chosen);
        Join(17841);

        AssertThat(guest!.HostMatchSettings).IsEqual(chosen);
        AssertThat(host.Phase).IsEqual(LanSessionPhase.InMatchSetup);
        AssertThat(loads).IsEmpty();
    }

    [TestCase]
    public void EveryHostChangeReachesTheGuest()
    {
        host.UpdateMatchSettings(chosen);
        Join(17842);

        MatchSettings changed = chosen with { DepositYield = DepositYieldLevel.Rich };
        host.UpdateMatchSettings(changed);
        bool updated = LanTestHelper.PumpUntil(() => guest!.HostMatchSettings == changed, TimeoutMs, host, guest!);

        AssertThat(updated).IsTrue();
        AssertThat(loads).IsEmpty();
    }

    [TestCase]
    public void StartLoadsTheArenaForBothWithTheHostsSettings()
    {
        host.UpdateMatchSettings(chosen);
        Join(17843);

        host.BeginMatch();
        AssertThat(loads).ContainsExactly(SceneRoutes.MatchSceneName);
        AssertThat(SceneRoutes.CurrentMatchSettings).IsEqual(chosen);
        AssertThat(host.Phase).IsEqual(LanSessionPhase.LoadingArena);

        bool guestLoading = LanTestHelper.PumpUntil(() => guest!.Phase == LanSessionPhase.LoadingArena, TimeoutMs, host, guest!);
        AssertThat(guestLoading).IsTrue();
        AssertThat(loads).ContainsExactly(SceneRoutes.MatchSceneName, SceneRoutes.MatchSceneName);
    }

    [TestCase]
    public void GuestGeneratesTheHostsMapAtJoinAfterAChangeAndAtStart()
    {
        MatchSettings obstacles = chosen with
        {
            HiddenMap = true,
            MapSeed = 424243,
            MapPresetName = "Maze",
            MatchPresetName = "Friday night",
            Map = TestMapSettings.Standard(MapShape.Rectangle, 104, 88) with { ObstacleDensity = 70, ObstacleBias = 85 }
        };
        host.UpdateMatchSettings(obstacles);
        Join(17846);

        AssertThat(guest!.HostMatchSettings).IsEqual(obstacles);
        AssertThat(GuestFingerprint()).IsEqual(Fingerprint(obstacles));
        AssertThat(Fingerprint(obstacles)).IsNotEqual(Fingerprint(obstacles with { Map = obstacles.Map with { ObstacleDensity = 0, ObstacleBias = 0 } }));

        MatchSettings changed = obstacles with { HiddenMap = false, Map = obstacles.Map with { ObstacleBias = 10 } };
        host.UpdateMatchSettings(changed);
        bool updated = LanTestHelper.PumpUntil(() => guest.HostMatchSettings == changed, TimeoutMs, host, guest);
        AssertThat(updated).IsTrue();
        AssertThat(GuestFingerprint()).IsEqual(Fingerprint(changed));
        AssertThat(Fingerprint(changed)).IsNotEqual(Fingerprint(obstacles));

        host.BeginMatch();
        SceneRoutes.ResetMatchSettingsForTesting();
        bool guestLoading = LanTestHelper.PumpUntil(() => guest.Phase == LanSessionPhase.LoadingArena, TimeoutMs, host, guest);
        AssertThat(guestLoading).IsTrue();
        AssertThat(SceneRoutes.CurrentMatchSettings).IsEqual(changed);
    }

    private string GuestFingerprint() => Fingerprint(guest!.HostMatchSettings);

    private static string Fingerprint(MatchSettings settings)
    {
        MapGenerationRules rules = MapGenerationRules.FromConfig(MatchConfig.FromRules(MatchConfig.LoadDefaultRules()));
        return MapGenerator.Generate(settings.Map, settings.MapSeed, rules).Map!.Fingerprint;
    }

    [TestCase]
    public void BeginMatchDoesNothingWithoutAGuest()
    {
        AssertThat(host.StartHost(17844)).IsTrue();
        host.BeginMatch();

        AssertThat(loads).IsEmpty();
        AssertThat(host.Phase).IsEqual(LanSessionPhase.HostingWaiting);
    }

    [TestCase]
    public void AGuestJoinsAsASpectatorAndStartWaitsUntilItTakesTheOpenSeat()
    {
        host.UpdateMatchSettings(chosen);
        AssertThat(host.StartHost(17847)).IsTrue();
        AssertThat(guest!.StartGuest("127.0.0.1:17847")).IsTrue();
        bool joined = LanTestHelper.PumpUntil(() => guest.Phase == LanSessionPhase.InMatchSetup && host.Roster.Count == 1 && guest.Roster.Count == 1, TimeoutMs, host, guest);

        AssertThat(joined).IsTrue();
        AssertThat(guest.LocalSeat).IsNull();
        AssertThat(guest.LocalGuestNumber).IsEqual(1);
        AssertThat(host.CanBeginMatch).IsFalse();
        host.BeginMatch();
        AssertThat(loads).IsEmpty();

        AssertThat(LanTestHelper.TakeSeat(host, guest, SideId.Orange)).IsTrue();
        AssertThat(host.CanBeginMatch).IsTrue();
    }

    [TestCase]
    public void HostWaitsAgainWhenTheGuestDropsDuringMatchSetup()
    {
        Join(17845);

        guest!.ShutdownSession(silent: true);
        bool waiting = LanTestHelper.PumpUntil(() => !host.HasGuest, TimeoutMs, host);

        AssertThat(waiting).IsTrue();
        AssertThat(host.Phase).IsEqual(LanSessionPhase.HostingWaiting);
        AssertThat(host.IsListening).IsTrue();
    }
}
