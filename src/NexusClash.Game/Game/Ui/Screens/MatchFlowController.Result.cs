using NexusClash.App;
using NexusClash.Match;
using NexusClash.Systems.Goods;
using NexusClash.Ui.Screens.Result;
using NexusClash.Systems.Lan;

namespace NexusClash.Ui.Screens;

/// <summary>
/// The result screen's way out per role (ADR 0007). Solo: Restart, Back to Match setup, Quit to
/// title. LAN Host: Back to Match setup (every Guest follows, still connected) and Quit to title
/// (confirmed while a Guest is connected; the Guests are told "Host closed the match"). LAN Guest:
/// "Waiting for Host…" and Leave (confirmed); the Guest follows the Host to Match setup or to the title.
/// </summary>
public sealed partial class MatchFlowController
{
    private ResultScreenRole resultRole = ResultScreenRole.Solo;
    private bool leaveSessionPending;
    private LanSession? boundSession;

    /// <summary>The Victory screen; a Spectator's result also shows here, headed with the winner.</summary>
    public MatchResultScreen VictoryScreen => victoryScreen;

    /// <summary>The Defeat screen; a Draw also shows here, headed "Draw".</summary>
    public MatchResultScreen DefeatScreen => defeatScreen;

    private bool IsOnResultScreen => currentScreen == MatchFlowScreen.Victory || currentScreen == MatchFlowScreen.Defeat;

    /// <summary>The role the result screen was shown for, or the session's role before the match ended.</summary>
    private ResultScreenRole CurrentRole => IsOnResultScreen ? resultRole : SessionRole;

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

        if (placementController != null && placementController.IsPlacing)
        {
            placementController.CancelPlacement();
        }

        string summary = BuildMatchSummaryText();

        if (outcome == MatchResult.Interrupted)
        {
            interruptedScreen.ShowReason(boundMatch?.InterruptedReason, summary);
            SetScreen(MatchFlowScreen.Interrupted, applyTimeScale: true);
            return;
        }

        resultRole = SessionRole;
        GoodAmounts? stockpile = boundMatch != null && boundMatch.IsInitialized && boundMatch.HoldsSeat
            ? boundMatch.GetStockpile(boundMatch.LocalSide).Amounts
            : null;
        MatchEndReason reason = boundMatch?.EndReason ?? MatchEndReason.HqDestroyed;
        SideId? losingSide = boundMatch?.LosingSide;
        foreach (MatchResultScreen screen in new[] { victoryScreen, defeatScreen })
        {
            screen.ShowSummary(summary, stockpile);
            screen.ShowReason(reason, losingSide);
            if (boundMatch != null)
            {
                screen.ShowStandings(boundMatch.Format, boundMatch.WinningSides, boundMatch.Placings);
            }
        }

        if (outcome == MatchResult.Spectated && boundMatch != null)
        {
            victoryScreen.ShowWinner(boundMatch.WinningSides);
        }

        if (outcome == MatchResult.Draw)
        {
            defeatScreen.ShowDraw();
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

        leaveSessionPending = true;
        if (role == ResultScreenRole.LanHost)
        {
            confirmDialog.OpenSendingGuestToTitle("Quit to title?", "Quit");
        }
        else
        {
            confirmDialog.OpenLeavingAsGuest("Leave?", "Leave");
        }
    }

    private bool WouldDropOtherPlayer
    {
        get
        {
            LanSession? lan = boundSession;
            if (lan == null)
            {
                return false;
            }

            return resultRole == ResultScreenRole.LanHost ? lan.IsHostWithGuest : lan.IsConnectedClient;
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

        if (resultRole == ResultScreenRole.LanHost)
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
        if (!leaveSessionPending)
        {
            return;
        }

        leaveSessionPending = false;
        confirmDialog.Visible = false;
    }

    private void ConfigureResultScreens()
    {
        string status = ResultStatus();
        victoryScreen.ConfigureFor(resultRole, status);
        defeatScreen.ConfigureFor(resultRole, status);
    }

    private string ResultStatus()
    {
        LanSession? lan = boundSession;
        switch (resultRole)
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
        boundSession = session;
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
        if (boundSession == null)
        {
            return;
        }

        boundSession.StateChanged -= HandleSessionStateChanged;
        boundSession.MatchClosed -= HandleMatchClosed;
        boundSession.GuestLeft -= HandleGuestLeft;
        boundSession.ReplayReceived -= OfferReplay;
        boundSession = null;
    }

    private void HandleSessionStateChanged(LanSessionPhase phase, string message)
    {
        if (!IsOnResultScreen || resultRole == ResultScreenRole.Solo)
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
        if (!IsOnResultScreen || resultRole != ResultScreenRole.LanHost || (boundSession != null && boundSession.HasGuest))
        {
            return;
        }

        HideLeaveSessionConfirm();
        boundSession?.ReturnToMatchSetup();
    }
}
