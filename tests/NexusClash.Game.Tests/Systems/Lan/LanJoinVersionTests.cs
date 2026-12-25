using GdUnit4;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Screens.Title;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>
/// The join handshake checks the game and Map generator versions (ADR 0008): a Guest on a different
/// version is turned away with the reason and the Host keeps waiting for another Guest. Host and an
/// isolated stand-in Guest talk over 127.0.0.1; <see cref="PreHandshakeLanPeer"/> stands in for the
/// shipped build that has no handshake, in both directions.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LanJoinVersionTests
{
    private const int TimeoutMs = 4000;

    private LanSession _host = null!;
    private LanSession? _guest;
    private Node3D? _guestRoot;

    [BeforeTest]
    public void SetUp()
    {
        _host = LanSession.From(null)!;
        _guest = LanTestHelper.CreateStandInSession(out Node3D created);
        _guestRoot = created;
    }

    [AfterTest]
    public void TearDown()
    {
        LanTestHelper.FreeStandInSession(_guest, _guestRoot);
        _host.UseBuildVersion(null);
        _host.ShutdownSession(silent: true);
        _host.UpdateMatchSettings(MatchSettings.Default);
    }

    [TestCase]
    public void GuestOnAnotherGameVersionIsTurnedAwayWithTheReason()
    {
        _host.UseBuildVersion(new LanBuildVersion("2.0.0", 4));
        _guest!.UseBuildVersion(new LanBuildVersion("1.9.0", 4));
        _host.UpdateMatchSettings(MatchSettings.Default with { Seats = MatchSeats.HostVsGuest });

        ushort port = LanTestHelper.HostOnFreePort(_host);
        AssertThat(_guest.StartGuest($"127.0.0.1:{port}")).IsTrue();
        bool rejected = LanTestHelper.PumpUntil(() => _guest.Phase == LanSessionPhase.Idle, TimeoutMs, _host, _guest);

        AssertThat(rejected).IsTrue();
        AssertThat(_guest.LastError).IsEqual(
            "Host is running a different version: v2.0.0 (Map generator 4). You have v1.9.0 (Map generator 4).");
        AssertThat(_guest.StatusMessage).IsEqual(_guest.LastError);
        AssertThat(_guest.Mode).IsEqual(NetworkRole.Solo);
        AssertThat(_guest.HostMatchSettings).IsEqual(MatchSettings.Default);
        AssertThat(_host.HasGuest).IsFalse();
        AssertThat(_host.Phase).IsEqual(LanSessionPhase.HostingWaiting);
        AssertThat(_host.IsListening).IsTrue();
    }

    [TestCase]
    public void GuestOnAnotherMapGeneratorVersionIsTurnedAway()
    {
        _guest!.UseBuildVersion(new LanBuildVersion(LanBuildVersion.Current.GameVersion, MapGenerator.Version + 1));

        ushort port = LanTestHelper.HostOnFreePort(_host);
        AssertThat(_guest.StartGuest($"127.0.0.1:{port}")).IsTrue();
        bool rejected = LanTestHelper.PumpUntil(() => _guest.Phase == LanSessionPhase.Idle, TimeoutMs, _host, _guest);

        AssertThat(rejected).IsTrue();
        AssertThat(_guest.LastError).StartsWith("Host is running a different version");
        AssertThat(_guest.LastError).Contains($"(Map generator {MapGenerator.Version + 1})");
        AssertThat(_host.HasGuest).IsFalse();
    }

    [TestCase("gone", "forest_world", "The Host picked a Match mode this game doesn't have (gone).")]
    [TestCase("short_combat", "gone", "The Host picked an Environment this game doesn't have (gone).")]
    public void AGuestWithoutTheHostsMatchModeOrEnvironmentIsTurnedAwayWithTheReason(string mode, string environment, string reason)
    {
        _host.UpdateMatchSettings(MatchSettings.Default with { Seats = MatchSeats.HostVsGuest, Mode = new DefinitionId(mode), Environment = new DefinitionId(environment) });

        ushort port = LanTestHelper.HostOnFreePort(_host);
        AssertThat(_guest!.StartGuest($"127.0.0.1:{port}")).IsTrue();
        bool rejected = LanTestHelper.PumpUntil(() => _guest.Phase == LanSessionPhase.Idle, TimeoutMs, _host, _guest);

        AssertThat(rejected).IsTrue();
        AssertThat(_guest.LastError).IsEqual(reason);
        AssertThat(LanTestHelper.PumpUntil(() => !_host.HasGuest, TimeoutMs, _host, _guest)).IsTrue();
    }

    [TestCase]
    public void ANewGuestOnAHostWithoutTheVersionCheckIsToldWhyInsteadOfReadingItsSettings()
    {
        ushort port = LanTestHelper.FreePort();
        using var oldHost = PreHandshakeLanPeer.Host(port);
        AssertThat(_guest!.StartGuest($"127.0.0.1:{port}")).IsTrue();

        bool rejected = PumpWith(oldHost, () => _guest.Phase == LanSessionPhase.Idle, _guest);

        AssertThat(rejected).IsTrue();
        AssertThat(_guest.LastError).IsEqual(
            $"Host is running an older version without the version check. You have {_guest.BuildVersion}.");
        AssertThat(_guest.StatusMessage).IsEqual(_guest.LastError);
        AssertThat(_guest.Mode).IsEqual(NetworkRole.Solo);
        AssertThat(_guest.HostMatchSettings).IsEqual(MatchSettings.Default);
    }

    [TestCase]
    public void TheJoinMatchDialogExplainsAHostWithoutTheVersionCheck()
    {
        ushort port = LanTestHelper.FreePort();
        using var oldHost = PreHandshakeLanPeer.Host(port);
        TitleSceneRoot scene = UiTestHelper.CreateTitleScene(out Node3D titleHost);
        try
        {
            TitleScreenController title = scene.TitleController;
            title.JoinMatchButton.InvokeClick();
            title.JoinMatch.AddressInput.Text = $"127.0.0.1:{port}";
            title.JoinMatch.ConnectButton.InvokeClick();

            bool rejected = PumpWith(oldHost, () => _host.Phase == LanSessionPhase.Idle, _host);

            AssertThat(rejected).IsTrue();
            AssertThat(title.JoinMatch.IsOpen).IsTrue();
            AssertThat(title.IsMatchSetupOpen).IsFalse();
            AssertThat(title.JoinMatch.StatusLabel.Text).StartsWith("Host is running an older version without the version check.");
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(titleHost);
        }
    }

    [TestCase]
    public void AGuestWithoutTheVersionCheckIsToldTheMatchIsClosedInsteadOfDroppedSilently()
    {
        string? hostNotice = null;
        _host.GuestTurnedAway += notice => hostNotice = notice;
        ushort port = LanTestHelper.HostOnFreePort(_host);
        using var oldGuest = PreHandshakeLanPeer.Guest(port);

        // The old Guest never sends its version; once the join wait runs out the Host answers with
        // the one closing message that build understands, then drops it.
        bool dropped = PumpWith(oldGuest, () => oldGuest.IsDisconnected, _host, stepSeconds: 0.25);

        AssertThat(dropped).IsTrue();
        AssertThat(oldGuest.Received).Contains("NexusClash.MatchClosed");
        AssertThat(oldGuest.TitleNotice).IsEqual("Host closed the match");
        AssertThat(hostNotice).IsEqual($"A Guest on an older version without the version check was turned away. You have {_host.BuildVersion}.");
        AssertThat(_host.HasGuest).IsFalse();
        AssertThat(_host.Phase).IsEqual(LanSessionPhase.HostingWaiting);
        AssertThat(_host.IsListening).IsTrue();
    }

    /// <summary>Pumps <paramref name="sessions"/> and the old build's stand-in until <paramref name="condition"/> holds.</summary>
    private static bool PumpWith(PreHandshakeLanPeer old, System.Func<bool> condition, LanSession session, double stepSeconds = 0.005)
    {
        ulong deadline = Time.GetTicksMsec() + TimeoutMs;
        while (Time.GetTicksMsec() < deadline)
        {
            old.Poll();
            session._Process(stepSeconds);
            if (condition())
            {
                return true;
            }

            OS.DelayMsec(1);
        }

        return condition();
    }

    [TestCase]
    public void HostStillAcceptsAMatchingGuestAfterTurningOneAway()
    {
        _guest!.UseBuildVersion(new LanBuildVersion("0.0.1", MapGenerator.Version));
        ushort port = LanTestHelper.HostOnFreePort(_host);
        AssertThat(_guest.StartGuest($"127.0.0.1:{port}")).IsTrue();
        AssertThat(LanTestHelper.PumpUntil(() => _guest.Phase == LanSessionPhase.Idle, TimeoutMs, _host, _guest)).IsTrue();

        _guest.UseBuildVersion(null);
        AssertThat(_guest.StartGuest($"127.0.0.1:{port}")).IsTrue();
        bool joined = LanTestHelper.PumpUntil(() => _guest.Phase == LanSessionPhase.InMatchSetup && _host.HasGuest, TimeoutMs, _host, _guest);

        AssertThat(joined).IsTrue();
        AssertThat(_host.Phase).IsEqual(LanSessionPhase.InMatchSetup);
    }
}
