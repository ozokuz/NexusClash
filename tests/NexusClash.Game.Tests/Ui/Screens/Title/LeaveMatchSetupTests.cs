using System;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Screens.Title;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Screens.Title;

/// <summary>
/// Leaving Match setup in a LAN match never drops a connected player by surprise: the Host's
/// Cancel, and the Guest's Leave, ask for confirmation while someone is connected, and
/// the other side is told why. The other machine is an isolated stand-in LanSession over 127.0.0.1.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LeaveMatchSetupTests
{
    private const string TestSettingsPath = "user://test_settings_leave_match_setup_96.cfg";
    private const int TimeoutMs = 4000;

    private Node3D? _titleHost;
    private LanSession? _standIn;
    private Node3D? _standInRoot;
    private IDisposable? _isolatedSettings;
    private readonly List<string> _loads = new();

    [BeforeTest]
    public void SetUp()
    {
        _isolatedSettings = UiTestHelper.UseIsolatedSettings(TestSettingsPath);
        _loads.Clear();
        SceneRoutes.SceneChanger = _loads.Add;
        _standIn = LanTestHelper.CreateStandInSession(out Node3D created);
        _standInRoot = created;
    }

    [AfterTest]
    public void TearDown()
    {
        LanTestHelper.FreeStandInSession(_standIn, _standInRoot);
        LanTestHelper.CleanupLanAndUi(_titleHost);
        _titleHost = null;
        _isolatedSettings?.Dispose();
        _isolatedSettings = null;
    }

    private static LanSession Session => LanSession.From(null)!;

    private TitleScreenController OpenTitle()
    {
        TitleSceneRoot scene = UiTestHelper.CreateTitleScene(out Node3D created);
        _titleHost = created;
        SceneRoutes.SceneChanger = _loads.Add;
        return scene.TitleController;
    }

    private static MatchSetupPanel HostInLanMode(TitleScreenController title, ushort port)
    {
        title.CreateMatchButton.InvokeClick();
        MatchSetupPanel setup = title.MatchSetup;
        setup.LanPort = port;
        setup.ChooseSeat(SideId.Orange, SeatOccupant.Guest);
        return setup;
    }

    /// <summary>The title is the Host in LAN Mode, and the stand-in has joined as Guest.</summary>
    private MatchSetupPanel HostWithGuest(TitleScreenController title, ushort port)
    {
        MatchSetupPanel setup = HostInLanMode(title, port);
        AssertThat(_standIn!.StartGuest($"127.0.0.1:{port}")).IsTrue();
        bool joined = LanTestHelper.PumpUntil(
            () => _standIn.Phase == LanSessionPhase.InMatchSetup && Session.HasGuest, TimeoutMs, Session, _standIn);
        AssertThat(joined).IsTrue();
        AssertThat(LanTestHelper.TakeSeat(Session, _standIn, SideId.Orange)).IsTrue();
        return setup;
    }

    [TestCase]
    public void HostGivingTheLastGuestSeatToABotKeepsHostingWithTheGuestSpectating()
    {
        ushort port = LanTestHelper.FreePort();
        TitleScreenController title = OpenTitle();
        MatchSetupPanel setup = HostWithGuest(title, port);

        setup.ChooseSeat(SideId.Orange, SeatOccupant.Bot);
        AssertThat(setup.IsConfirmOpen).IsFalse();
        AssertThat(setup.IsLan).IsTrue();
        AssertThat(setup.OrangeSeatLabel.Text).IsEqual("Bot");
        AssertThat(Session.IsListening).IsTrue();
        AssertThat(setup.HostAddressLabel.IsVisibleInTree()).IsTrue();
        AssertThat(LanTestHelper.PumpUntil(() => _standIn!.LocalSeat == null, TimeoutMs, Session, _standIn!)).IsTrue();
        AssertThat(_standIn!.Phase).IsEqual(LanSessionPhase.InMatchSetup);

        // Host against a Bot, watched by the Guest: Start loads the arena for both.
        setup.Preview.WaitForMap();
        AssertThat(setup.StartButton.Interactable).IsTrue();
        setup.StartButton.InvokeClick();
        AssertThat(Session.Phase).IsEqual(LanSessionPhase.LoadingArena);
        AssertThat(LanTestHelper.PumpUntil(() => _standIn.Phase == LanSessionPhase.LoadingArena, TimeoutMs, Session, _standIn)).IsTrue();
    }

    [TestCase]
    public void HostCancellingWithAGuestAsksFirstAndConfirmingClosesTheMatchOnTheGuest()
    {
        ushort port = LanTestHelper.FreePort();
        TitleScreenController title = OpenTitle();
        MatchSetupPanel setup = HostWithGuest(title, port);
        MatchClosedReason? closedReason = null;
        _standIn!.MatchClosed += reason => closedReason = reason;

        setup.CancelButton.InvokeClick();
        AssertThat(setup.IsConfirmOpen).IsTrue();
        AssertThat(title.IsMatchSetupOpen).IsTrue();

        setup.Confirm.CancelButton.InvokeClick();
        AssertThat(title.IsMatchSetupOpen).IsTrue();
        AssertThat(Session.HasGuest).IsTrue();

        // Escape dismisses the confirmation rather than asking again.
        setup.CancelButton.InvokeClick();
        title._UnhandledInput(new InputEventKey { Keycode = Key.Escape, Pressed = true });
        AssertThat(setup.IsConfirmOpen).IsFalse();
        AssertThat(title.IsMatchSetupOpen).IsTrue();

        setup.CancelButton.InvokeClick();
        setup.Confirm.ActionButton.InvokeClick();
        AssertThat(title.IsMatchSetupOpen).IsFalse();

        bool told = LanTestHelper.PumpUntil(
            () => closedReason != null && Session.Mode == NetworkRole.Solo, TimeoutMs, Session, _standIn);
        AssertThat(told).IsTrue();
        AssertThat(closedReason).IsEqual(MatchClosedReason.HostClosed);
        AssertThat(Session.IsListening).IsFalse();
    }

    /// <summary>The title is the Guest, joined to the stand-in Host's Match setup.</summary>
    private TitleScreenController GuestInMatchSetup(ushort port)
    {
        AssertThat(_standIn!.StartHost(port)).IsTrue();
        TitleScreenController title = OpenTitle();
        title.JoinMatchButton.InvokeClick();
        title.JoinMatch.AddressInput.Text = $"127.0.0.1:{port}";
        title.JoinMatch.ConnectButton.InvokeClick();
        bool joined = LanTestHelper.PumpUntil(() => title.IsMatchSetupOpen && _standIn.HasGuest, TimeoutMs, Session, _standIn);
        AssertThat(joined).IsTrue();
        return title;
    }

    [TestCase]
    public void GuestIsSentToTheTitleWithTheReasonWhenTheHostClosesTheMatch()
    {
        ushort port = LanTestHelper.FreePort();
        TitleScreenController title = GuestInMatchSetup(port);
        AssertThat(title.NoticeLabel.Visible).IsFalse();

        _standIn!.CloseMatch(MatchClosedReason.HostClosed);
        bool closed = LanTestHelper.PumpUntil(() => !title.IsMatchSetupOpen, TimeoutMs, Session, _standIn);
        AssertThat(closed).IsTrue();

        AssertThat(Session.Mode).IsEqual(NetworkRole.Solo);
        AssertThat(title.NoticeLabel.Visible).IsTrue();
        AssertThat(title.NoticeLabel.Text).IsEqual("Host closed the match");
        AssertThat(title.CreateMatchButton.Interactable).IsTrue();
        AssertThat(_loads).IsEmpty();

        // The notice goes away once the player moves on.
        title.CreateMatchButton.InvokeClick();
        AssertThat(title.NoticeLabel.Visible).IsFalse();
    }

    [TestCase]
    public void GuestLeavingAsksFirstThenReturnsToTheTitleWhileTheHostWaitsAgain()
    {
        ushort port = LanTestHelper.FreePort();
        TitleScreenController title = GuestInMatchSetup(port);
        MatchSetupPanel setup = title.MatchSetup;
        AssertThat(setup.CancelButton.Text).IsEqual("Leave");

        setup.CancelButton.InvokeClick();
        AssertThat(setup.IsConfirmOpen).IsTrue();
        setup.Confirm.CancelButton.InvokeClick();
        AssertThat(title.IsMatchSetupOpen).IsTrue();
        AssertThat(Session.IsConnectedClient).IsTrue();

        setup.CancelButton.InvokeClick();
        setup.Confirm.ActionButton.InvokeClick();
        AssertThat(title.IsMatchSetupOpen).IsFalse();

        bool hostWaiting = LanTestHelper.PumpUntil(
            () => _standIn!.Phase == LanSessionPhase.HostingWaiting && Session.Mode == NetworkRole.Solo, TimeoutMs, Session, _standIn!);
        AssertThat(hostWaiting).IsTrue();
        AssertThat(_standIn!.HasGuest).IsFalse();
        AssertThat(_standIn.IsListening).IsTrue();
        AssertThat(title.NoticeLabel.Visible).IsFalse();
    }

    [TestCase]
    public void HostIsToldWhenTheGuestLeavesWaitsAgainAndAcceptsASecondGuest()
    {
        ushort port = LanTestHelper.FreePort();
        TitleScreenController title = OpenTitle();
        MatchSetupPanel setup = HostWithGuest(title, port);

        _standIn!.LeaveAsGuest();
        bool waiting = LanTestHelper.PumpUntil(
            () => Session.Phase == LanSessionPhase.HostingWaiting && _standIn.Mode == NetworkRole.Solo, TimeoutMs, Session, _standIn);
        AssertThat(waiting).IsTrue();

        AssertThat(title.IsMatchSetupOpen).IsTrue();
        AssertThat(setup.IsLan).IsTrue();
        AssertThat(setup.OrangeSeatLabel.Text).IsEqual("Open");
        AssertThat(setup.OpponentStatusLabel.Text).IsEqual("WAITING");
        AssertThat(setup.HostAddressLabel.IsVisibleInTree()).IsTrue();
        AssertThat(setup.StartButton.Interactable).IsFalse();
        AssertThat(setup.LanStatusLabel.Visible).IsTrue();
        AssertThat(setup.LanStatusLabel.Text).IsEqual("Guest left Match setup.");

        AssertThat(_standIn.StartGuest($"127.0.0.1:{port}")).IsTrue();
        bool rejoined = LanTestHelper.PumpUntil(
            () => _standIn.Phase == LanSessionPhase.InMatchSetup && Session.HasGuest, TimeoutMs, Session, _standIn);
        AssertThat(rejoined).IsTrue();
        AssertThat(LanTestHelper.TakeSeat(Session, _standIn, SideId.Orange)).IsTrue();
        AssertThat(setup.OrangeSeatLabel.Text).IsEqual("Guest 1");
        setup.Preview.WaitForMap();
        AssertThat(setup.StartButton.Interactable).IsTrue();
        AssertThat(setup.LanStatusLabel.Visible).IsFalse();
    }

    [TestCase]
    public void NoConfirmationInSoloModeOrInLanModeWithoutAGuest()
    {
        ushort port = LanTestHelper.FreePort();
        TitleScreenController title = OpenTitle();
        title.CreateMatchButton.InvokeClick();
        MatchSetupPanel setup = title.MatchSetup;
        setup.CancelButton.InvokeClick();
        AssertThat(setup.IsConfirmOpen).IsFalse();
        AssertThat(title.IsMatchSetupOpen).IsFalse();

        setup = HostInLanMode(title, port);
        setup.ChooseSeat(SideId.Orange, SeatOccupant.Bot);
        AssertThat(setup.IsConfirmOpen).IsFalse();
        AssertThat(setup.IsLan).IsFalse();
        AssertThat(Session.IsListening).IsFalse();

        setup.ChooseSeat(SideId.Orange, SeatOccupant.Guest);
        AssertThat(Session.IsListening).IsTrue();
        setup.CancelButton.InvokeClick();
        AssertThat(setup.IsConfirmOpen).IsFalse();
        AssertThat(title.IsMatchSetupOpen).IsFalse();
        AssertThat(Session.IsListening).IsFalse();
        AssertThat(title.NoticeLabel.Visible).IsFalse();
    }

    [TestCase]
    public void AnUnexpectedGuestDisconnectAlsoReturnsTheHostToWaiting()
    {
        ushort port = LanTestHelper.FreePort();
        TitleScreenController title = OpenTitle();
        MatchSetupPanel setup = HostWithGuest(title, port);

        _standIn!.ShutdownSession(silent: true);
        bool waiting = LanTestHelper.PumpUntil(() => Session.Phase == LanSessionPhase.HostingWaiting, TimeoutMs, Session);
        AssertThat(waiting).IsTrue();

        AssertThat(title.IsMatchSetupOpen).IsTrue();
        AssertThat(setup.OrangeSeatLabel.Text).IsEqual("Open");
        AssertThat(setup.OpponentStatusLabel.Text).IsEqual("WAITING");
        AssertThat(setup.StartButton.Interactable).IsFalse();
        AssertThat(setup.LanStatusLabel.Text).IsEqual("Guest disconnected.");
    }
}
