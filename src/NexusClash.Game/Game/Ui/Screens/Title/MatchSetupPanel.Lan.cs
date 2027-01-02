using NexusClash.Match;
using NexusClash.Simulation;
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
        if (_boundSession == session)
        {
            return;
        }

        UnbindSession();
        _boundSession = session;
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
        if (_boundSession == null)
        {
            return;
        }

        _boundSession.StateChanged -= HandleSessionStateChanged;
        _boundSession.MatchSettingsReceived -= HandleMatchSettingsReceived;
        _boundSession.GuestLeft -= HandleGuestLeft;
        _boundSession.GuestTurnedAway -= HandleGuestTurnedAway;
        _boundSession.RosterChanged -= HandleRosterChanged;
        _boundSession = null;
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

        if (_pendingLeave != PendingLeave.None)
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

        SideId viewing = _boundSession?.LocalSeat ?? SideId.Cyan;
        if (IsGuestView && _preview.ViewingSide != viewing)
        {
            // The preview turns to the Seat the Guest took.
            _preview.ViewingSide = viewing;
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
        if (previous.Mode != received.Mode)
        {
            _modeRow.Highlight();
        }

        if (previous.Environment != received.Environment)
        {
            _environmentRow.Highlight();
        }

        if (!previous.PlayedModifiers.Equals(received.PlayedModifiers))
        {
            _modifierRow.Highlight();
            _secondModifierRow.Highlight();
        }

        if (previous.Format != received.Format)
        {
            _formatRow.Highlight();
        }

        for (int i = 0; i < received.Seats.Count; i++)
        {
            var side = (SideId)i;
            if (i >= previous.Seats.Count || previous.Seats[side] != received.Seats[side] || previous.CharacterOf(side) != received.CharacterOf(side))
            {
                SeatRow(side).Highlight();
            }

            if (FactionIndex(previous.FactionOf(side)) != FactionIndex(received.FactionOf(side)))
            {
                FactionField(side).Highlight();
            }
        }

        if (previous.StartingResources != received.StartingResources)
        {
            _startingResourcesRow.Highlight();
        }

        if (previous.DepositYield != received.DepositYield)
        {
            _depositYieldRow.Highlight();
        }

        if (previous.Glades != received.Glades)
        {
            _gladesRow.Highlight();
        }

        if (previous.GladeDangers != received.GladeDangers)
        {
            _gladeDangersRow.Highlight();
        }

        _economyRows.HighlightChanges(previous.Economy, received.Economy);
        if (previous.HiddenMap != received.HiddenMap)
        {
            _hiddenMapRow.Highlight();
        }

        if (previous.MapSeed != received.MapSeed)
        {
            _seedField.Highlight();
        }

        _mapControls.HighlightChanges(previous.Map, received.Map);
        HighlightPresetChanges(previous, received);
    }
}
