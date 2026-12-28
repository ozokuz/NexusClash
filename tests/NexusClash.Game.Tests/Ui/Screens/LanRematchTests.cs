using System;
using System.Collections.Generic;
using GdUnit4;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;
using NexusClash.Ui.Screens.Title;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Victory;
using NexusClash.Simulation.Net;

namespace NexusClash.Tests.Ui.Screens;

/// <summary>
/// A LAN session survives the match (ADR 0007): the Host's result screen offers Back to Match setup
/// (both players return, still connected) and Quit to title (confirmed, the Guest is told); the
/// Guest's shows "Waiting for Host…" and a confirmed Leave. The other machine is an isolated stand-in
/// LanSession over 127.0.0.1; scene loads are captured and followed by building the next scene.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LanRematchTests
{
    private const string TestSettingsPath = "user://test_settings_lan_rematch_97.cfg";
    private const int TimeoutMs = 4000;

    private Node3D? _sceneHost;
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
        // The stand-in Guest runs no match: it does what a Guest's match does with the snapshot that ends it.
        LanSession standIn = _standIn;
        SnapshotInbox inbox = new();
        standIn.StateSnapshotReceived += (_, reader) =>
        {
            if (standIn.IsLanGuest && inbox.Read(reader.ReadBytes(reader.Remaining)).View.Outcome.IsOver)
            {
                standIn.NotifyMatchEnded();
            }
        };
    }

    [AfterTest]
    public void TearDown()
    {
        LanTestHelper.FreeStandInSession(_standIn, _standInRoot);
        LanTestHelper.CleanupLanAndUi(_sceneHost);
        _sceneHost = null;
        _isolatedSettings?.Dispose();
        _isolatedSettings = null;
    }

    private static LanSession Session => LanSession.From(null)!;

    private void Pump(Func<bool> condition)
    {
        bool reached = LanTestHelper.PumpUntil(condition, TimeoutMs, Session, _standIn!);
        AssertThat(reached).IsTrue();
    }

    /// <summary>Frees the current scene without resetting the routed Match settings, as a scene change would.</summary>
    private void FreeCurrentScene()
    {
        if (_sceneHost != null && GodotObject.IsInstanceValid(_sceneHost))
        {
            _sceneHost.GetParent()?.RemoveChild(_sceneHost);
            _sceneHost.Free();
        }

        _sceneHost = null;
    }

    private TitleScreenController OpenTitle()
    {
        FreeCurrentScene();
        TitleSceneRoot scene = UiTestHelper.CreateTitleScene(out Node3D created);
        _sceneHost = created;
        return scene.TitleController;
    }

    private MatchFlowController OpenMatch()
    {
        FreeCurrentScene();
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _sceneHost = created;
        SceneRoutes.SceneChanger = _loads.Add;
        return nav.MatchFlow!;
    }

    private static MatchController MatchOf(MatchFlowController flow) =>
        flow.GetParent<NavSceneRoot>().Arena!.MatchController;

    /// <summary>The title is the Host in LAN Mode with the stand-in joined as Guest.</summary>
    private MatchSetupPanel HostWithGuest(ushort port)
    {
        TitleScreenController title = OpenTitle();
        title.CreateMatchButton.InvokeClick();
        MatchSetupPanel setup = title.MatchSetup;
        setup.LanPort = port;
        setup.ChooseSeat(SideId.Orange, SeatOccupant.Guest);
        AssertThat(_standIn!.StartGuest($"127.0.0.1:{port}")).IsTrue();
        Pump(() => _standIn.Phase == LanSessionPhase.InMatchSetup && Session.HasGuest);
        AssertThat(LanTestHelper.TakeSeat(Session, _standIn, SideId.Orange)).IsTrue();
        return setup;
    }

    /// <summary>The Host starts the match from Match setup; both arenas load and play begins.</summary>
    private MatchFlowController HostStartsMatch(MatchSetupPanel setup)
    {
        setup.Preview.WaitForMap();
        setup.StartButton.InvokeClick();
        AssertThat(_loads).Contains(SceneRoutes.MatchSceneName);
        Pump(() => _standIn!.Phase == LanSessionPhase.LoadingArena);
        MatchFlowController flow = OpenMatch();
        _standIn!.NotifyLocalArenaLoaded();
        Pump(() => Session.Phase == LanSessionPhase.Playing && _standIn.Phase == LanSessionPhase.Playing);
        return flow;
    }

    /// <summary>The title is the Host, the stand-in Guest is connected, and the Host has just won.</summary>
    private MatchFlowController HostOnResultScreen(ushort port)
    {
        MatchFlowController flow = HostStartsMatch(HostWithGuest(port));
        MatchOf(flow).Surrender(SideId.Orange);
        AssertThat(flow.CurrentScreen).IsEqual(MatchFlowScreen.Victory);
        Pump(() => _standIn!.Phase == LanSessionPhase.OnResultScreen);
        _loads.Clear();
        return flow;
    }

    [TestCase]
    public void HostResultScreenOffersBackToMatchSetupAndQuitToTitle()
    {
        ushort port = LanTestHelper.FreePort();
        MatchFlowController flow = HostOnResultScreen(port);

        AssertThat(Session.Phase).IsEqual(LanSessionPhase.OnResultScreen);
        AssertThat(flow.VictoryRestartButton!.Visible).IsFalse();
        AssertThat(flow.VictoryBackToMatchSetupButton!.Visible).IsTrue();
        AssertThat(flow.VictoryQuitToTitleButton!.Visible).IsTrue();
        AssertThat(flow.VictoryQuitToTitleButton.Text).IsEqual("Quit to title");
        AssertThat(flow.VictoryStatusText!.Visible).IsFalse();
    }

    [TestCase]
    public void HostBackToMatchSetupBringsBothBackConnectedForASecondMatch()
    {
        ushort port = LanTestHelper.FreePort();
        MatchFlowController flow = HostOnResultScreen(port);
        MatchSettings played = SceneRoutes.CurrentMatchSettings;

        flow.VictoryBackToMatchSetupButton!.InvokeClick();
        AssertThat(_loads).ContainsExactly(SceneRoutes.TitleSceneName);
        Pump(() => _standIn!.Phase == LanSessionPhase.InMatchSetup);

        TitleScreenController title = OpenTitle();
        MatchSetupPanel setup = title.MatchSetup;
        AssertThat(title.IsMatchSetupOpen).IsTrue();
        AssertThat(setup.IsGuestView).IsFalse();
        AssertThat(setup.Settings with { MapSeed = played.MapSeed })
            .IsEqual(played with { MapPresetName = "Standard", MatchPresetName = PresetLibrary.CustomName });
        AssertThat(Session.HasGuest).IsTrue();
        AssertThat(Session.Phase).IsEqual(LanSessionPhase.InMatchSetup);
        AssertThat(setup.OrangeSeatLabel.Text).IsEqual("Guest 1");
        setup.Preview.WaitForMap();
        AssertThat(setup.StartButton.Interactable).IsTrue();

        setup.DepositYieldRow.Pick((int)DepositYieldLevel.Rich);
        Pump(() => _standIn!.HostMatchSettings.DepositYield == DepositYieldLevel.Rich);

        _loads.Clear();
        MatchFlowController second = HostStartsMatch(setup);
        AssertThat(SceneRoutes.CurrentMatchSettings.DepositYield).IsEqual(DepositYieldLevel.Rich);
        AssertThat(second.CurrentScreen).IsEqual(MatchFlowScreen.Playing);
    }

    [TestCase]
    public void ARematchKeepsTheFactions()
    {
        ushort port = LanTestHelper.FreePort();
        using IDisposable second = SecondFaction.Install();
        MatchSetupPanel setup = HostWithGuest(port);
        setup.ChooseFaction(SideId.Orange, SecondFaction.Homesteaders);
        MatchFlowController flow = HostStartsMatch(setup);
        MatchOf(flow).Surrender(SideId.Orange);
        Pump(() => _standIn!.Phase == LanSessionPhase.OnResultScreen);

        flow.VictoryBackToMatchSetupButton!.InvokeClick();
        Pump(() => _standIn!.Phase == LanSessionPhase.InMatchSetup);
        MatchSetupPanel again = OpenTitle().MatchSetup;
        AssertThat(again.FactionField(SideId.Orange).SelectedText).IsEqual("Homesteaders");

        MatchController rematch = MatchOf(HostStartsMatch(again));
        AssertThat(rematch.Config.FactionOf(SideId.Cyan).Id).IsEqual(SecondFaction.Clankers);
        AssertThat(rematch.Config.FactionOf(SideId.Orange).Id).IsEqual(SecondFaction.Homesteaders);
        AssertThat(_standIn!.HostMatchSettings.FactionOf(SideId.Orange)).IsEqual(SecondFaction.Homesteaders);
        FreeCurrentScene();
    }

    [TestCase]
    public void HostQuitToTitleAsksFirstThenSendsTheGuestToTheTitle()
    {
        ushort port = LanTestHelper.FreePort();
        MatchFlowController flow = HostOnResultScreen(port);
        MatchClosedReason? closedReason = null;
        _standIn!.MatchClosed += reason => closedReason = reason;

        flow.VictoryQuitToTitleButton!.InvokeClick();
        AssertThat(flow.IsConfirmVisible).IsTrue();
        AssertThat(flow.PendingConfirm).IsEqual(MatchFlowConfirm.LeaveSession);
        AssertThat(flow.ConfirmHeading!.Text).IsEqual("Quit to title?");

        // Escape dismisses the confirmation and keeps the session.
        flow.HandleEscapePressed();
        AssertThat(flow.IsConfirmVisible).IsFalse();
        AssertThat(flow.CurrentScreen).IsEqual(MatchFlowScreen.Victory);
        AssertThat(Session.HasGuest).IsTrue();
        AssertThat(_loads).IsEmpty();

        flow.VictoryQuitToTitleButton.InvokeClick();
        flow.ConfirmActionButton!.InvokeClick();
        Pump(() => closedReason != null && _loads.Contains(SceneRoutes.TitleSceneName));

        AssertThat(closedReason).IsEqual(MatchClosedReason.HostClosed);
        AssertThat(Session.Mode).IsEqual(NetworkRole.Solo);
        AssertThat(_standIn.Mode).IsEqual(NetworkRole.Solo);
    }

    [TestCase]
    public void HostReturnsToMatchSetupWaitingWhenTheGuestLeavesTheResultScreen()
    {
        ushort port = LanTestHelper.FreePort();
        HostOnResultScreen(port);

        _standIn!.LeaveAsGuest();
        Pump(() => _loads.Contains(SceneRoutes.TitleSceneName) && _standIn.Mode == NetworkRole.Solo);
        AssertThat(Session.Phase).IsEqual(LanSessionPhase.HostingWaiting);

        TitleScreenController title = OpenTitle();
        MatchSetupPanel setup = title.MatchSetup;
        AssertThat(title.IsMatchSetupOpen).IsTrue();
        AssertThat(setup.IsLan).IsTrue();
        AssertThat(setup.OrangeSeatLabel.Text).IsEqual("Open");
        AssertThat(setup.OpponentStatusLabel.Text).IsEqual("WAITING");
        AssertThat(setup.StartButton.Interactable).IsFalse();
        AssertThat(Session.IsListening).IsTrue();

        AssertThat(_standIn.StartGuest($"127.0.0.1:{port}")).IsTrue();
        Pump(() => _standIn.Phase == LanSessionPhase.InMatchSetup && Session.HasGuest);
        AssertThat(LanTestHelper.TakeSeat(Session, _standIn, SideId.Orange)).IsTrue();
        AssertThat(setup.OrangeSeatLabel.Text).IsEqual("Guest 1");
        setup.Preview.WaitForMap();
        AssertThat(setup.StartButton.Interactable).IsTrue();
    }

    [TestCase]
    public void HostStaysOnTheResultScreenWhenTheGuestDropsAndQuitsWithoutAsking()
    {
        ushort port = LanTestHelper.FreePort();
        MatchFlowController flow = HostOnResultScreen(port);

        _standIn!.ShutdownSession(silent: true);
        Pump(() => !Session.HasGuest);
        AssertThat(flow.CurrentScreen).IsEqual(MatchFlowScreen.Victory);
        AssertThat(flow.IsInterruptedScreenVisible).IsFalse();
        AssertThat(flow.VictoryStatusText!.Visible).IsTrue();
        AssertThat(flow.VictoryStatusText.Text).IsEqual("Guest left.");
        AssertThat(_loads).IsEmpty();

        flow.VictoryQuitToTitleButton!.InvokeClick();
        AssertThat(flow.IsConfirmVisible).IsFalse();
        AssertThat(_loads).ContainsExactly(SceneRoutes.TitleSceneName);
        AssertThat(Session.Mode).IsEqual(NetworkRole.Solo);
    }

    /// <summary>The title is the Guest of the stand-in Host and the match is being played.</summary>
    private MatchFlowController GuestInMatch(ushort port)
    {
        _standIn!.UpdateMatchSettings(MatchSettings.Default with { Seats = MatchSeats.HostVsGuest });
        AssertThat(_standIn.StartHost(port)).IsTrue();
        TitleScreenController title = OpenTitle();
        title.JoinMatchButton.InvokeClick();
        title.JoinMatch.AddressInput.Text = $"127.0.0.1:{port}";
        title.JoinMatch.ConnectButton.InvokeClick();
        Pump(() => title.IsMatchSetupOpen && _standIn.HasGuest);
        AssertThat(LanTestHelper.TakeSeat(_standIn, Session, SideId.Orange)).IsTrue();

        _standIn.BeginMatch();
        Pump(() => Session.Phase == LanSessionPhase.LoadingArena);
        MatchFlowController flow = OpenMatch();
        _standIn.NotifyLocalArenaLoaded();
        Pump(() => Session.Phase == LanSessionPhase.Playing && _standIn.Phase == LanSessionPhase.Playing);
        return flow;
    }

    /// <summary>The stand-in Host sends its Guest the snapshot of the tick that ended the match: <paramref name="loser"/> fell and <paramref name="winner"/> won.</summary>
    private void SendEnd(SideId winner, SideId loser, MatchEndReason reason)
    {
        MatchOutcome over = MatchOutcome.Ongoing with
        {
            IsOver = true,
            WinningTeam = MatchFormats.TeamOf(MatchFormat.OneVsOne, winner),
            EndReason = reason,
            DefeatGroups = [[loser]],
            FinalTick = 1,
        };
        MatchSnapshot end = LanTestHelper.OutcomeSnapshot(
            Viewer.Of(SideId.Orange), 1, over, new SideDefeated(1, loser, default, 2, reason), new MatchEnded(1, loser, default, over));
        byte[] payload = MatchSnapshot.Encode(end.View, [.. end.Events]);
        using PacketWriter writer = new(payload.Length);
        writer.WriteRaw(payload);
        _standIn!.SendMessageToGuest(LanMessages.StateSnapshot, writer);
    }

    /// <summary>The title is the Guest of the stand-in Host, which has just won the match.</summary>
    private MatchFlowController GuestOnResultScreen(ushort port)
    {
        MatchFlowController flow = GuestInMatch(port);
        _standIn!.NotifyMatchEnded();
        SendEnd(SideId.Cyan, SideId.Orange, MatchEndReason.HqDestroyed);
        Pump(() => flow.CurrentScreen == MatchFlowScreen.Defeat);
        _loads.Clear();
        return flow;
    }

    [TestCase]
    public void GuestResultScreenWaitsForTheHostAndFollowsItBackToMatchSetup()
    {
        ushort port = LanTestHelper.FreePort();
        MatchFlowController flow = GuestOnResultScreen(port);

        AssertThat(Session.Phase).IsEqual(LanSessionPhase.OnResultScreen);
        AssertThat(flow.DefeatRestartButton!.Visible).IsFalse();
        AssertThat(flow.DefeatBackToMatchSetupButton!.Visible).IsFalse();
        AssertThat(flow.DefeatQuitToTitleButton!.Visible).IsTrue();
        AssertThat(flow.DefeatQuitToTitleButton.Text).IsEqual("Leave");
        AssertThat(flow.DefeatStatusText!.Visible).IsTrue();
        AssertThat(flow.DefeatStatusText.Text).IsEqual("Waiting for Host…");

        _standIn!.ReturnToMatchSetup();
        Pump(() => Session.Phase == LanSessionPhase.InMatchSetup);
        AssertThat(_loads).Contains(SceneRoutes.TitleSceneName);
        MatchSettings changed = _standIn.HostMatchSettings with { DepositYield = DepositYieldLevel.Rich };
        _standIn.UpdateMatchSettings(changed);

        TitleScreenController title = OpenTitle();
        AssertThat(title.IsMatchSetupOpen).IsTrue();
        AssertThat(title.MatchSetup.IsGuestView).IsTrue();
        AssertThat(title.MatchSetup.StartButton.Visible).IsFalse();
        Pump(() => title.MatchSetup.Settings == changed);
        AssertThat(Session.IsConnectedClient).IsTrue();
    }

    [TestCase]
    public void GuestLeaveAsksFirstThenGoesToTheTitleAndTheHostLetsTheGuestGo()
    {
        ushort port = LanTestHelper.FreePort();
        MatchFlowController flow = GuestOnResultScreen(port);
        GuestLeftReason? hostToldGuestLeft = null;
        _standIn!.GuestLeft += reason => hostToldGuestLeft = reason;

        flow.DefeatQuitToTitleButton!.InvokeClick();
        AssertThat(flow.IsConfirmVisible).IsTrue();
        AssertThat(flow.ConfirmHeading!.Text).IsEqual("Leave?");
        flow.ConfirmCancelButton!.InvokeClick();
        AssertThat(flow.IsConfirmVisible).IsFalse();
        AssertThat(Session.IsConnectedClient).IsTrue();

        flow.DefeatQuitToTitleButton.InvokeClick();
        flow.ConfirmActionButton!.InvokeClick();
        Pump(() => _loads.Contains(SceneRoutes.TitleSceneName) && hostToldGuestLeft != null);
        AssertThat(hostToldGuestLeft).IsEqual(GuestLeftReason.LeftResultScreen);

        AssertThat(Session.Mode).IsEqual(NetworkRole.Solo);
        AssertThat(_standIn.HasGuest).IsFalse();
        AssertThat(_standIn.IsListening).IsTrue();
        AssertThat(Session.TitleNotice).IsEmpty();
    }

    [TestCase]
    public void GuestIsSentToTheTitleWithTheReasonWhenTheHostQuits()
    {
        ushort port = LanTestHelper.FreePort();
        GuestOnResultScreen(port);

        _standIn!.CloseMatch(MatchClosedReason.HostClosed);
        Pump(() => _loads.Contains(SceneRoutes.TitleSceneName));
        AssertThat(Session.Mode).IsEqual(NetworkRole.Solo);

        TitleScreenController title = OpenTitle();
        AssertThat(title.IsMatchSetupOpen).IsFalse();
        AssertThat(title.NoticeLabel.Visible).IsTrue();
        AssertThat(title.NoticeLabel.Text).IsEqual("Host closed the match");
    }

    [TestCase]
    public void GuestResultScreenKeepsTheSurrenderReasonWhenTheHostQuitsMidMatch()
    {
        ushort port = LanTestHelper.FreePort();
        MatchFlowController flow = GuestInMatch(port);
        _loads.Clear();

        // The Host's mid-match Quit to title: Surrender broadcast, then the session leaves.
        _standIn!.NotifyMatchEnded();
        SendEnd(SideId.Orange, SideId.Cyan, MatchEndReason.Surrendered);
        _standIn.LeaveMatch();
        Pump(() => Session.Mode == NetworkRole.Solo);

        AssertThat(flow.CurrentScreen).IsEqual(MatchFlowScreen.Victory);
        AssertThat(flow.VictoryReasonText!.Text).IsEqual("Cyan surrendered");
        AssertThat(flow.VictoryStatusText!.Text).IsEqual("Host left.");
        AssertThat(_loads).IsEmpty();
    }

    [TestCase]
    public void AGuestDisconnectIsASurrenderButAHostDisconnectInterruptsTheGuest()
    {
        MatchFlowController hostFlow = HostStartsMatch(HostWithGuest(LanTestHelper.FreePort()));
        _standIn!.ShutdownSession(silent: true);
        Pump(() => hostFlow.CurrentScreen == MatchFlowScreen.Victory);
        AssertThat(MatchOf(hostFlow).IsDefeated(SideId.Orange)).IsTrue();
        AssertThat(MatchOf(hostFlow).EndReason).IsEqual(MatchEndReason.Surrendered);
        AssertThat(Session.Phase).IsEqual(LanSessionPhase.OnResultScreen);

        Session.ShutdownSession(silent: true);
        _loads.Clear();
        MatchFlowController guestFlow = GuestInMatch(LanTestHelper.FreePort());
        _standIn.ShutdownSession(silent: true);
        Pump(() => guestFlow.CurrentScreen == MatchFlowScreen.Interrupted);
        AssertThat(Session.Phase).IsEqual(LanSessionPhase.Interrupted);
    }
}
