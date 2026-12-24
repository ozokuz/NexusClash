using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Factions;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Lan;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// Match setup's Format and Seats: the Format row decides how many Seats there are, and each
/// Seat's row and player-list row show only while its Side is in the Format. Any Seat may hold the
/// Host, a Bot or a Guest (up to three Guests); picking the Host for a Seat moves the Host there. A
/// Guest's Seat is open until a connected Guest takes it, and the Host can move any Guest between
/// Seats and spectating from the Guest list (ADR 0010). Beside each Seat the Host picks the Faction
/// it plays; with a single Faction shipped there is nothing to pick and the choice is hidden.
/// </summary>
public sealed partial class MatchSetupPanel
{
    [Export] private Control _limePlayerRow = null!;
    [Export] private Control _magentaPlayerRow = null!;
    [Export] private Label _limeSeatLabel = null!;
    [Export] private Label _magentaSeatLabel = null!;
    [Export] private MatchDropdownRow _limeSeatRow = null!;
    [Export] private MatchDropdownRow _magentaSeatRow = null!;

    [Export] private MatchDropdownRow _cyanFactionRow = null!;
    [Export] private MatchDropdownRow _orangeFactionRow = null!;
    [Export] private MatchDropdownRow _limeFactionRow = null!;
    [Export] private MatchDropdownRow _magentaFactionRow = null!;

    /// <summary>The Factions each Faction dropdown offers, in item order; the first is the default.</summary>
    private IReadOnlyList<FactionDefinition> _factionChoices = [];

    /// <summary>The Format row's choices, in item order.</summary>
    private static readonly MatchFormat[] _formatChoices =
        [MatchFormat.OneVsOne, MatchFormat.TwoVsTwo, MatchFormat.FreeForAllThree, MatchFormat.FreeForAllFour];

    /// <summary>The Seat row of <paramref name="side"/>.</summary>
    public MatchDropdownRow SeatRow(SideId side) =>
        new[] { _cyanSeatRow, _orangeSeatRow, _limeSeatRow, _magentaSeatRow }[(int)side];

    /// <summary>The Faction dropdown beside <paramref name="side"/>'s Seat.</summary>
    public MatchDropdownRow FactionRow(SideId side) =>
        new[] { _cyanFactionRow, _orangeFactionRow, _limeFactionRow, _magentaFactionRow }[(int)side];

    /// <summary>Who holds <paramref name="side"/>'s Seat, as the player list shows it.</summary>
    public Label SeatLabel(SideId side) =>
        new[] { _cyanSeatLabel, _orangeSeatLabel, _limeSeatLabel, _magentaSeatLabel }[(int)side];

    /// <summary>Who each Seat row offers, in item order: the Host first for Cyan, a Bot first for the others.</summary>
    public static SeatOccupant[] SeatChoices(SideId side) => side switch
    {
        SideId.Cyan => [SeatOccupant.Host, SeatOccupant.Bot, SeatOccupant.Guest],
        _ => [SeatOccupant.Bot, SeatOccupant.Guest, SeatOccupant.Host],
    };

    /// <summary>Picks <paramref name="format"/> in the Format row, as the Host would.</summary>
    public void ChooseFormat(MatchFormat format)
    {
        int index = Array.IndexOf(_formatChoices, format);
        if (index >= 0)
        {
            _formatRow.Pick(index);
        }
    }

    /// <summary>Picks <paramref name="occupant"/> in <paramref name="side"/>'s Seat row, as the Host would.</summary>
    public void ChooseSeat(SideId side, SeatOccupant occupant)
    {
        int index = Array.IndexOf(SeatChoices(side), occupant);
        if (index >= 0)
        {
            SeatRow(side).Pick(index);
        }
    }

    /// <summary>Picks <paramref name="faction"/> beside <paramref name="side"/>'s Seat, as the Host would.</summary>
    public void ChooseFaction(SideId side, DefinitionId faction)
    {
        int index = FactionIndex(faction);
        if (index >= 0)
        {
            FactionRow(side).Pick(index);
        }
    }

    private void OnFormatChosen(int index)
    {
        if (IsGuestView || index < 0 || index >= _formatChoices.Length || _formatChoices[index] == Settings.Format)
        {
            return;
        }

        // Seats kept by the new Format keep who holds them; a Guest in a dropped Seat spectates.
        MatchFormat format = _formatChoices[index];
        var seats = MatchSeats.DefaultFor(format);
        for (int i = 0; i < seats.Count && i < Settings.Seats.Count; i++)
        {
            seats = seats.With((SideId)i, Settings.Seats[(SideId)i]);
        }

        ChangeSeats(Settings with { Format = format, Seats = seats, Factions = [.. Settings.Factions.Take(seats.Count)] });
    }

    private void OnCyanSeatChosen(int index) => OnSeatChosen(SideId.Cyan, index);
    private void OnOrangeSeatChosen(int index) => OnSeatChosen(SideId.Orange, index);
    private void OnLimeSeatChosen(int index) => OnSeatChosen(SideId.Lime, index);
    private void OnMagentaSeatChosen(int index) => OnSeatChosen(SideId.Magenta, index);

    private void OnCyanFactionChosen(int index) => OnFactionChosen(SideId.Cyan, index);
    private void OnOrangeFactionChosen(int index) => OnFactionChosen(SideId.Orange, index);
    private void OnLimeFactionChosen(int index) => OnFactionChosen(SideId.Lime, index);
    private void OnMagentaFactionChosen(int index) => OnFactionChosen(SideId.Magenta, index);

    private void OnFactionChosen(SideId side, int index)
    {
        if (IsGuestView || (int)side >= Settings.Seats.Count || index < 0 || index >= _factionChoices.Count
            || index == FactionIndex(Settings.FactionOf(side)))
        {
            return;
        }

        Choose(Settings.WithFaction(side, new DefinitionId(_factionChoices[index].Id), new DefinitionId(_factionChoices[0].Id)));
    }

    /// <summary>The item of <paramref name="faction"/> (null: the default Faction); -1 when it isn't offered.</summary>
    private int FactionIndex(DefinitionId? faction)
    {
        for (int i = 0; i < _factionChoices.Count; i++)
        {
            if (faction == null || _factionChoices[i].Id == faction.Value.Value)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Lists the available Factions beside each Seat, and hides the choice when there is only one.</summary>
    private void ShowFactionChoices()
    {
        MatchRulesResource rules = MatchConfig.LoadDefaultRules();
        _factionChoices = MatchConfig.AvailableFactions;
        foreach (SideId side in SideIds.All)
        {
            MatchDropdownRow row = FactionRow(side);
            row.SetItems([.. _factionChoices.Select(faction => faction.DisplayName)]);
            row.SetDescriptions(index => MatchSettingsDescriptions.Faction(rules, _factionChoices[index]));
            row.Visible = _factionChoices.Count > 1;
        }
    }

    private void OnSeatChosen(SideId side, int index)
    {
        if (IsGuestView || (int)side >= Settings.Seats.Count)
        {
            return;
        }

        SeatOccupant[] choices = SeatChoices(side);
        if (index < 0 || index >= choices.Length || choices[index] == Settings.Seats[side])
        {
            return;
        }

        MatchSeats seats = Settings.Seats.With(side, choices[index]);
        // The Host holds one Seat: picking it elsewhere puts a Bot in its old Seat.
        if (choices[index] == SeatOccupant.Host && Settings.Seats.HostSide is SideId old && old != side)
        {
            seats = seats.With(old, SeatOccupant.Bot);
        }

        if (seats.GuestSeatCount > MatchSeats.MaxGuestSeats)
        {
            RefreshRows();
            return;
        }

        ChangeSeats(Settings with { Seats = seats });
    }

    /// <summary>
    /// Chooses <paramref name="settings"/>, hosting while a Seat waits for a Guest or Guests are
    /// connected; Guests whose Seat went to someone else spectate. Without either, hosting stops.
    /// </summary>
    private void ChangeSeats(MatchSettings settings)
    {
        bool wasLan = IsLan;
        Choose(settings);
        bool lan = Settings.Seats.HasGuest || HostHasGuest;
        if (!wasLan && lan)
        {
            StartHosting();
            RefreshRows();
        }
        else if (wasLan && !lan)
        {
            LanSession.From(this)?.CloseMatch(MatchClosedReason.HostSwitchedToSolo);
            SetLanStatus(string.Empty, isError: false);
        }

        RefreshPlayers();
    }

    /// <summary><paramref name="seats"/> with a Bot in place of every Guest.</summary>
    private static MatchSeats WithoutGuest(MatchSeats seats)
    {
        foreach (SideId guest in seats.GuestSides)
        {
            seats = seats.With(guest, SeatOccupant.Bot);
        }

        return seats;
    }

    /// <summary>
    /// Guest <paramref name="number"/> asks for <paramref name="seat"/> (null: Spectate). The Host
    /// moves it there, making that Seat a Guest's first; a Guest only asks the Host for an open Seat.
    /// </summary>
    private void OnGuestSeatChosen(int number, SideId? seat)
    {
        LanSession? session = _boundSession;
        if (session == null)
        {
            return;
        }

        if (IsGuestView)
        {
            if (number == session.LocalGuestNumber)
            {
                session.RequestSeat(seat);
            }

            return;
        }

        if (seat is SideId side && Settings.Seats[side] != SeatOccupant.Guest)
        {
            MatchSeats seats = Settings.Seats.With(side, SeatOccupant.Guest);
            if (seats.GuestSeatCount > MatchSeats.MaxGuestSeats)
            {
                RefreshPlayers();
                return;
            }

            ChangeSeats(Settings with { Seats = seats });
        }

        session.AssignGuestSeat(number, seat);
        RefreshPlayers();
    }

    /// <summary>Selects the Format and each Seat's occupant, showing only the Seats the Format has.</summary>
    private void RefreshSeatRows()
    {
        _formatRow.Select(Array.IndexOf(_formatChoices, Settings.Format));
        foreach (SideId side in SideIds.All)
        {
            bool inFormat = (int)side < Settings.Seats.Count;
            SeatRow(side).Visible = inFormat;
            if (inFormat)
            {
                SeatRow(side).Select(Array.IndexOf(SeatChoices(side), Settings.Seats[side]));
                FactionRow(side).Select(FactionIndex(Settings.FactionOf(side)));
            }
        }
    }

    /// <summary>Names who holds each Seat in the player list, showing only the Seats the Format has.</summary>
    private void RefreshSeatLabels()
    {
        _limePlayerRow.Visible = Settings.Seats.Count > (int)SideId.Lime;
        _magentaPlayerRow.Visible = Settings.Seats.Count > (int)SideId.Magenta;
        foreach (SideId side in SideIds.All)
        {
            if ((int)side < Settings.Seats.Count)
            {
                UiKit.SetText(SeatLabel(side), SeatName(side, Settings.Seats[side]));
            }
        }
    }

    /// <summary>
    /// How the player list names <paramref name="side"/>'s <paramref name="occupant"/>, with "(you)"
    /// for the viewer: a Guest's Seat names the Guest holding it ("Guest 2"), or "Open".
    /// </summary>
    private string SeatName(SideId side, SeatOccupant occupant)
    {
        switch (occupant)
        {
            case SeatOccupant.Host:
                return IsGuestView ? "Host" : "Host (you)";
            case SeatOccupant.Guest:
                if (_boundSession?.GuestNumberIn(side) is not int number)
                {
                    return "Open";
                }

                return IsGuestView && number == _boundSession.LocalGuestNumber ? $"Guest {number} (you)" : $"Guest {number}";
            default:
                return "Bot";
        }
    }

    private void ApplySeatTooltips()
    {
        _formatRow.SetDescriptions(index => MatchSettingsDescriptions.Format(_formatChoices[index]));
        foreach (SideId side in SideIds.All)
        {
            SideId seat = side;
            SeatRow(seat).SetDescriptions(index => MatchSettingsDescriptions.Seat(seat, SeatChoices(seat)[index]));
        }
    }
}
