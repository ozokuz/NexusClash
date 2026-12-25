using System.Collections.Generic;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Ui.Screens.Result;
using NexusClash.Systems.Lan;
using NexusClash.Simulation.Victory;

namespace NexusClash.Ui.Screens;

/// <summary>
/// The result screen's way out per role (ADR 0007). Solo: Restart, Back to Match setup, Quit to
/// title. LAN Host: Back to Match setup (every Guest follows, still connected) and Quit to title
/// (confirmed while a Guest is connected; the Guests are told "Host closed the match"). LAN Guest:
/// "Waiting for Host…" and Leave (confirmed); the Guest follows the Host to Match setup or to the title.
/// </summary>
public sealed partial class MatchFlowController
{
    private ResultScreenRole _resultRole = ResultScreenRole.Solo;
    private bool _leaveSessionPending;
    private LanSession? _boundSession;

    /// <summary>The Victory screen; a Spectator's result also shows here, headed with the winner.</summary>
    public MatchResultScreen VictoryScreen => _victoryScreen;

    /// <summary>The Defeat screen; a Draw also shows here, headed "Draw".</summary>
    public MatchResultScreen DefeatScreen => _defeatScreen;

    private bool IsOnResultScreen => _currentScreen == MatchFlowScreen.Victory || _currentScreen == MatchFlowScreen.Defeat;

    /// <summary>The role the result screen was shown for, or the session's role before the match ended.</summary>
    private ResultScreenRole CurrentRole => IsOnResultScreen ? _resultRole : SessionRole;

    private ResultScreenRole SessionRole
    {
        get
        {
            var lan = LanSession.From(this);
            if (lan == null || !lan.IsLanMatch)
            {
                return ResultScreenRole.Solo;
            }

            return lan.IsLanHost ? ResultScreenRole.LanHost : ResultScreenRole.LanGuest;
        }
    }

    private void HandleMatchEnded(MatchResult outcome)
    {
        if (outcome == MatchResult.None)
        {
            return;
        }

        if (_placementController != null && _placementController.IsPlacing)
        {
            _placementController.CancelPlacement();
        }

        string summary = BuildMatchSummaryText();

        if (outcome == MatchResult.Interrupted)
        {
            _interruptedScreen.ShowReason(_boundMatch?.InterruptedReason, summary);
            SetScreen(MatchFlowScreen.Interrupted, applyTimeScale: true);
            return;
        }

        _resultRole = SessionRole;
        GoodAmounts? stockpile = _boundMatch != null && _boundMatch.IsInitialized && _boundMatch.HoldsSeat
            ? _boundMatch.LastView?.SideOf(_boundMatch.ControlledSeat ?? _boundMatch.SeatSide)?.Goods
            : null;
        IReadOnlyCollection<DefinitionId> used = _boundMatch is { HoldsSeat: true, Definitions: MatchDefinitions definitions } match
            ? definitions.GoodsUsedBy(definitions.GetFaction(match.Config.FactionOf(match.ControlledSeat ?? match.SeatSide).Id), match.Config.IsCombatOff)
            : [];
        MatchEndReason reason = _boundMatch?.EndReason ?? MatchEndReason.HqDestroyed;
        SideId? losingSide = _boundMatch?.LosingSide;
        foreach (MatchResultScreen screen in new[] { _victoryScreen, _defeatScreen })
        {
            screen.ShowSummary(summary, stockpile, _boundMatch?.Config?.Goods, used);
            screen.ShowReason(reason, losingSide);
            screen.ShowBuyouts(_boundMatch?.Buyouts ?? []);
            if (_boundMatch != null)
            {
                screen.ShowStandings(_boundMatch.Format, _boundMatch.WinningSides, _boundMatch.Placings);
            }
        }

        if (outcome == MatchResult.Spectated && _boundMatch != null)
        {
            _victoryScreen.ShowWinner(_boundMatch.WinningSides);
        }

        if (outcome == MatchResult.Draw)
        {
            _defeatScreen.ShowDraw();
        }

        // A Spectator's result names the winner on the Victory screen; a Draw shows on the Defeat screen.
        MatchFlowScreen targetScreen = outcome == MatchResult.Defeat || outcome == MatchResult.Draw
            ? MatchFlowScreen.Defeat
            : MatchFlowScreen.Victory;

        SetScreen(targetScreen, applyTimeScale: true);
    }

    /// <summary>
    /// The result screen's Quit to title (Leave for the Guest). In LAN it ends the session for both,
    /// so it asks first while the other player is still connected.
    /// </summary>
    public void LeaveResultScreen()
    {
        ResultScreenRole role = CurrentRole;
        if (role == ResultScreenRole.Solo)
        {
            QuitToTitle();
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        if (!WouldDropOtherPlayer)
        {
            LeaveSessionNow();
            return;
        }

        _leaveSessionPending = true;
        if (role == ResultScreenRole.LanHost)
        {
            _confirmDialog.OpenSendingGuestToTitle("Quit to title?", "Quit");
        }
        else
        {
            _confirmDialog.OpenLeavingAsGuest("Leave?", "Leave");
        }
    }

    private bool WouldDropOtherPlayer
    {
        get
        {
            LanSession? lan = _boundSession;
            if (lan == null)
            {
                return false;
            }

            return _resultRole == ResultScreenRole.LanHost ? lan.IsHostWithGuest : lan.IsConnectedClient;
        }
    }

    private void LeaveSessionNow()
    {
        var lan = LanSession.From(this);
        if (lan == null)
        {
            SceneRoutes.LoadTitleScene();
            return;
        }

        if (_resultRole == ResultScreenRole.LanHost)
        {
            lan.CloseMatch(MatchClosedReason.HostClosed, SceneRoutes.LoadTitleScene);
            return;
        }

        // The result screen already said why the Host is gone; the title need not say it again.
        lan.TakeTitleNotice();
        lan.LeaveAsGuest(SceneRoutes.LoadTitleScene);
    }

    private void HideLeaveSessionConfirm()
    {
        if (!_leaveSessionPending)
        {
            return;
        }

        _leaveSessionPending = false;
        _confirmDialog.Visible = false;
    }

    private void ConfigureResultScreens()
    {
        string status = ResultStatus();
        _victoryScreen.ConfigureFor(_resultRole, status);
        _defeatScreen.ConfigureFor(_resultRole, status);
    }

    private string ResultStatus()
    {
        LanSession? lan = _boundSession;
        switch (_resultRole)
        {
            case ResultScreenRole.LanHost:
                return lan != null && lan.IsHostWithGuest ? string.Empty : "Guest left.";
            case ResultScreenRole.LanGuest:
                if (lan != null && lan.IsLanGuest && lan.IsOnResultScreen)
                {
                    return "Waiting for Host…";
                }

                string notice = lan?.TitleNotice ?? string.Empty;
                return string.IsNullOrEmpty(notice) ? "Host left the match." : notice;
            default:
                return string.Empty;
        }
    }

    private void BindSession(LanSession? session)
    {
        UnbindSession();
        _boundSession = session;
        if (session == null)
        {
            return;
        }

        session.StateChanged += HandleSessionStateChanged;
        session.MatchClosed += HandleMatchClosed;
        session.GuestLeft += HandleGuestLeft;
        session.ReplayReceived += OfferReplay;
    }

    private void UnbindSession()
    {
        if (_boundSession == null)
        {
            return;
        }

        _boundSession.StateChanged -= HandleSessionStateChanged;
        _boundSession.MatchClosed -= HandleMatchClosed;
        _boundSession.GuestLeft -= HandleGuestLeft;
        _boundSession.ReplayReceived -= OfferReplay;
        _boundSession = null;
    }

    private void HandleSessionStateChanged(LanSessionPhase phase, string message)
    {
        if (!IsOnResultScreen || _resultRole == ResultScreenRole.Solo)
        {
            return;
        }

        if (!WouldDropOtherPlayer)
        {
            HideLeaveSessionConfirm();
        }

        ConfigureResultScreens();
    }

    /// <summary>The Host closed the session: the Guest goes to the title, which says why.</summary>
    private void HandleMatchClosed(MatchClosedReason reason)
    {
        HideLeaveSessionConfirm();
        SceneRoutes.LoadTitleScene();
    }

    /// <summary>The last Guest chose Leave on the result screen: the Host goes back to Match setup to wait for others.</summary>
    private void HandleGuestLeft(GuestLeftReason reason)
    {
        if (!IsOnResultScreen || _resultRole != ResultScreenRole.LanHost || (_boundSession != null && _boundSession.HasGuest))
        {
            return;
        }

        HideLeaveSessionConfirm();
        _boundSession?.ReturnToMatchSetup();
    }
}
