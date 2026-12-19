using GdUnit4;
using Godot;
using NexusClash.Match;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Screens.Title;
using NexusClash.World.MapGeneration;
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

    private LanSession host = null!;
    private LanSession? guest;
    private Node3D? guestRoot;

    [BeforeTest]
    public void SetUp()
    {
        host = LanSession.From(null)!;
        guest = LanTestHelper.CreateStandInSession(out Node3D created);
        guestRoot = created;
    }

    [AfterTest]
    public void TearDown()
    {
        LanTestHelper.FreeStandInSession(guest, guestRoot);
        host.SetBuildVersionForTesting(null);
        host.ShutdownSession(silent: true);
    }

    [TestCase]
    public void GuestOnAnotherGameVersionIsTurnedAwayWithTheReason()
    {
        host.SetBuildVersionForTesting(new LanBuildVersion("2.0.0", 4));
        guest!.SetBuildVersionForTesting(new LanBuildVersion("1.9.0", 4));
        host.UpdateMatchSettings(MatchSettings.Default with { Seats = MatchSeats.HostVsGuest });

        AssertThat(host.StartHost(17861)).IsTrue();
        AssertThat(guest.StartGuest("127.0.0.1:17861")).IsTrue();
        bool rejected = LanTestHelper.PumpUntil(() => guest.Phase == LanSessionPhase.Idle, TimeoutMs, host, guest);

        AssertThat(rejected).IsTrue();
        AssertThat(guest.LastError).IsEqual(
            "Host is running a different version: v2.0.0 (Map generator 4). You have v1.9.0 (Map generator 4).");
        AssertThat(guest.StatusMessage).IsEqual(guest.LastError);
        AssertThat(guest.Mode).IsEqual(MatchMode.Solo);
        AssertThat(guest.HostMatchSettings).IsEqual(MatchSettings.Default);
        AssertThat(host.HasGuest).IsFalse();
        AssertThat(host.Phase).IsEqual(LanSessionPhase.HostingWaiting);
        AssertThat(host.IsListening).IsTrue();
    }

    [TestCase]
    public void GuestOnAnotherMapGeneratorVersionIsTurnedAway()
    {
        guest!.SetBuildVersionForTesting(new LanBuildVersion(LanBuildVersion.Current.GameVersion, MapGenerator.Version + 1));

        AssertThat(host.StartHost(17862)).IsTrue();
        AssertThat(guest.StartGuest("127.0.0.1:17862")).IsTrue();
        bool rejected = LanTestHelper.PumpUntil(() => guest.Phase == LanSessionPhase.Idle, TimeoutMs, host, guest);

        AssertThat(rejected).IsTrue();
        AssertThat(guest.LastError).StartsWith("Host is running a different version");
        AssertThat(guest.LastError).Contains($"(Map generator {MapGenerator.Version + 1})");
        AssertThat(host.HasGuest).IsFalse();
    }

    [TestCase]
    public void ANewGuestOnAHostWithoutTheVersionCheckIsToldWhyInsteadOfReadingItsSettings()
    {
        using PreHandshakeLanPeer oldHost = PreHandshakeLanPeer.Host(17864);
        AssertThat(guest!.StartGuest("127.0.0.1:17864")).IsTrue();

        bool rejected = PumpWith(oldHost, () => guest.Phase == LanSessionPhase.Idle, guest);

        AssertThat(rejected).IsTrue();
        AssertThat(guest.LastError).IsEqual(
            $"Host is running an older version without the version check. You have {guest.BuildVersion}.");
        AssertThat(guest.StatusMessage).IsEqual(guest.LastError);
        AssertThat(guest.Mode).IsEqual(MatchMode.Solo);
        AssertThat(guest.HostMatchSettings).IsEqual(MatchSettings.Default);
    }

    [TestCase]
    public void TheJoinMatchDialogExplainsAHostWithoutTheVersionCheck()
    {
        using PreHandshakeLanPeer oldHost = PreHandshakeLanPeer.Host(17866);
        TitleSceneRoot scene = UiTestHelper.CreateTitleScene(out Node3D titleHost);
        try
        {
            TitleScreenController title = scene.TitleController;
            title.JoinMatchButton.InvokeClick();
            title.JoinMatch.AddressInput.Text = "127.0.0.1:17866";
            title.JoinMatch.ConnectButton.InvokeClick();

            bool rejected = PumpWith(oldHost, () => host.Phase == LanSessionPhase.Idle, host);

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
        host.GuestTurnedAway += notice => hostNotice = notice;
        AssertThat(host.StartHost(17865)).IsTrue();
        using PreHandshakeLanPeer oldGuest = PreHandshakeLanPeer.Guest(17865);

        // The old Guest never sends its version; once the join wait runs out the Host answers with
        // the one closing message that build understands, then drops it.
        bool dropped = PumpWith(oldGuest, () => oldGuest.IsDisconnected, host, stepSeconds: 0.25);

        AssertThat(dropped).IsTrue();
        AssertThat(oldGuest.Received).Contains("NexusClash.MatchClosed");
        AssertThat(oldGuest.TitleNotice).IsEqual("Host closed the match");
        AssertThat(hostNotice).IsEqual($"A Guest on an older version without the version check was turned away. You have {host.BuildVersion}.");
        AssertThat(host.HasGuest).IsFalse();
        AssertThat(host.Phase).IsEqual(LanSessionPhase.HostingWaiting);
        AssertThat(host.IsListening).IsTrue();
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
                return true;
            OS.DelayMsec(5);
        }

        return condition();
    }

    [TestCase]
    public void HostStillAcceptsAMatchingGuestAfterTurningOneAway()
    {
        guest!.SetBuildVersionForTesting(new LanBuildVersion("0.0.1", MapGenerator.Version));
        AssertThat(host.StartHost(17863)).IsTrue();
        AssertThat(guest.StartGuest("127.0.0.1:17863")).IsTrue();
        AssertThat(LanTestHelper.PumpUntil(() => guest.Phase == LanSessionPhase.Idle, TimeoutMs, host, guest)).IsTrue();

        guest.SetBuildVersionForTesting(null);
        AssertThat(guest.StartGuest("127.0.0.1:17863")).IsTrue();
        bool joined = LanTestHelper.PumpUntil(() => guest.Phase == LanSessionPhase.InMatchSetup && host.HasGuest, TimeoutMs, host, guest);

        AssertThat(joined).IsTrue();
        AssertThat(host.Phase).IsEqual(LanSessionPhase.InMatchSetup);
    }
}
