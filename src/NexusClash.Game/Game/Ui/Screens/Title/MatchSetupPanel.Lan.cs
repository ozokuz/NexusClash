using NexusClash.Match;
using NexusClash.Systems.Lan;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// Match setup following the LanSession: the players, Guests and status as Guests join, take
/// Seats, leave or are turned away, and, on a Guest, the Host's settings shown live with a brief
/// highlight on each changed row.
/// </summary>
public sealed partial class MatchSetupPanel
{
    private void BindSession(LanSession? session)
    {
        if (boundSession == session)
        {
            return;
        }

        UnbindSession();
        boundSession = session;
        if (session == null)
        {
            return;
        }

        session.StateChanged += HandleSessionStateChanged;
        session.MatchSettingsReceived += HandleMatchSettingsReceived;
        session.GuestLeft += HandleGuestLeft;
        session.GuestTurnedAway += HandleGuestTurnedAway;
        session.RosterChanged += HandleRosterChanged;
    }

    private void UnbindSession()
    {
        if (boundSession == null)
        {
            return;
        }

        boundSession.StateChanged -= HandleSessionStateChanged;
        boundSession.MatchSettingsReceived -= HandleMatchSettingsReceived;
        boundSession.GuestLeft -= HandleGuestLeft;
        boundSession.GuestTurnedAway -= HandleGuestTurnedAway;
        boundSession.RosterChanged -= HandleRosterChanged;
        boundSession = null;
    }

    private void HandleSessionStateChanged(LanSessionPhase phase, string message)
    {
        if (!Visible)
        {
            return;
        }

        if (IsGuestView && phase == LanSessionPhase.Idle)
        {
            Close(endSession: false);
            return;
        }

        if (!IsGuestView && phase == LanSessionPhase.InMatchSetup)
        {
            SetLanStatus(string.Empty, isError: false);
        }

        RefreshPlayers();
    }

    private void HandleGuestLeft(GuestLeftReason reason)
    {
        if (!Visible || IsGuestView)
        {
            return;
        }

        if (pendingLeave != PendingLeave.None)
        {
            DismissConfirm();
        }

        SetLanStatus(reason == GuestLeftReason.Disconnected ? "Guest disconnected." : "Guest left Match setup.", isError: false);
        RefreshPlayers();
    }

    private void HandleRosterChanged()
    {
        if (!Visible)
        {
            return;
        }

        SideId viewing = boundSession?.LocalSeat ?? SideId.Cyan;
        if (IsGuestView && preview.ViewingSide != viewing)
        {
            // The preview turns to the Seat the Guest took.
            preview.ViewingSide = viewing;
            RefreshRows();
        }

        RefreshPlayers();
    }

    private void HandleGuestTurnedAway(string notice)
    {
        if (!Visible || IsGuestView)
        {
            return;
        }

        SetLanStatus(notice, isError: false);
        RefreshPlayers();
    }

    private void HandleMatchSettingsReceived(MatchSettings received)
    {
        if (!IsGuestView || !Visible)
        {
            return;
        }

        MatchSettings previous = Settings;
        Settings = received;
        RefreshRows();
        if (previous.Format != received.Format)
        {
            formatRow.Highlight();
        }

        for (int i = 0; i < received.Seats.Count; i++)
        {
            var side = (SideId)i;
            if (i >= previous.Seats.Count || previous.Seats[side] != received.Seats[side])
            {
                SeatRow(side).Highlight();
            }
        }
        if (previous.StartingResources != received.StartingResources)
        {
            startingResourcesRow.Highlight();
        }

        if (previous.DepositYield != received.DepositYield)
        {
            depositYieldRow.Highlight();
        }

        if (previous.HiddenMap != received.HiddenMap)
        {
            hiddenMapRow.Highlight();
        }

        if (previous.MapSeed != received.MapSeed)
        {
            seedField.Highlight();
        }

        mapControls.HighlightChanges(previous.Map, received.Map);
        HighlightPresetChanges(previous, received);
    }
}
