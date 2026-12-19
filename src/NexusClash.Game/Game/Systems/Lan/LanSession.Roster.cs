using System;
using System.Collections.Generic;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Net;

namespace NexusClash.Systems.Lan;

/// <summary>
/// The Guests of a LAN session (ADR 0010): up to <see cref="MaxGuests"/> connect, each joins Match
/// setup as a Spectator and may take an open Seat (a Seat the Host gave to a Guest). The Host can
/// move any Guest to another Seat or back to spectating. During a match a seated Guest who leaves
/// surrenders; a Spectator who leaves changes nothing.
/// </summary>
public sealed partial class LanSession
{
    /// <summary>How many Guests can connect at once.</summary>
    public const int MaxGuests = 7;

    /// <summary>A Guest on the Host's roster.</summary>
    private sealed class GuestSlot
    {
        public int Number;
        public SideId? Seat;
        public bool ArenaLoaded;
    }

    private readonly Dictionary<long, GuestSlot> _guests = new();
    private readonly List<LanRosterEntry> _receivedRoster = new();
    private readonly List<SideId> _seatsLeftDuringMatch = new();
    private int _localGuestNumber;
    private SideId? _localSeat;

    /// <summary>Raised on Host and Guest whenever a Guest joins, leaves, takes a Seat or gives one up.</summary>
    public event Action? RosterChanged;

    /// <summary>Raised on the Host when a Guest holding a Seat leaves during a match: that Side surrenders.</summary>
    public event Action<SideId>? SeatedGuestLeftMatch;

    /// <summary>The connected Guests in number order, with their Seats; on the Guest, as the Host last sent them.</summary>
    public IReadOnlyList<LanRosterEntry> Roster
    {
        get
        {
            if (!IsLanHost)
            {
                return _receivedRoster;
            }

            List<LanRosterEntry> roster = new();
            foreach (GuestSlot slot in _guests.Values)
            {
                roster.Add(new LanRosterEntry(slot.Number, slot.Seat));
            }

            roster.Sort((a, b) => a.Number.CompareTo(b.Number));
            return roster;
        }
    }

    /// <summary>How many Guests are connected (on the Host).</summary>
    public int GuestCount => _guests.Count;

    /// <summary>On the Guest, this Guest's number ("Guest 2"); 0 on the Host.</summary>
    public int LocalGuestNumber => IsLanGuest ? _localGuestNumber : 0;

    /// <summary>The Seat the local player holds: the Guest's from the roster, the Host's from the Match settings; null while spectating.</summary>
    public SideId? LocalSeat => IsLanGuest ? _localSeat : _hostMatchSettings.Seats.HostSide;

    /// <summary>The Seats whose Guests left during the current match; their Sides surrender.</summary>
    public IReadOnlyList<SideId> SeatsLeftDuringMatch => _seatsLeftDuringMatch;

    /// <summary>The number of the Guest holding <paramref name="side"/>'s Seat, or null when the Seat is open or not a Guest's.</summary>
    public int? GuestNumberIn(SideId side)
    {
        foreach (LanRosterEntry entry in Roster)
        {
            if (entry.Seat == side)
            {
                return entry.Number;
            }
        }

        return null;
    }

    /// <summary>On the Host, the Seat held by the Guest on <paramref name="peerId"/>, or null for a Spectator or unknown peer.</summary>
    public SideId? SeatOf(ulong peerId) => _guests.TryGetValue((long)peerId, out GuestSlot? slot) ? slot.Seat : null;

    /// <summary>On the Host, the peer of every connected Guest.</summary>
    public IReadOnlyList<ulong> GuestPeerIds
    {
        get
        {
            List<ulong> peers = new();
            foreach (long peerId in _guests.Keys)
            {
                peers.Add((ulong)peerId);
            }

            return peers;
        }
    }

    /// <summary>
    /// The Host moves Guest <paramref name="number"/> to <paramref name="seat"/>, a Seat for a Guest in
    /// the current Match settings, or to spectating with null. A Guest already there spectates.
    /// </summary>
    public bool AssignGuestSeat(int number, SideId? seat)
    {
        if (!IsLanHost || _phase != LanSessionPhase.InMatchSetup || !IsGuestSeat(seat))
        {
            return false;
        }

        GuestSlot? moving = null;
        foreach (GuestSlot slot in _guests.Values)
        {
            if (slot.Number == number)
            {
                moving = slot;
            }
        }

        if (moving == null)
        {
            return false;
        }

        foreach (GuestSlot slot in _guests.Values)
        {
            if (slot != moving && seat != null && slot.Seat == seat)
            {
                slot.Seat = null;
            }
        }

        moving.Seat = seat;
        SendRosterToGuests();
        return true;
    }

    /// <summary>The Guest asks the Host for <paramref name="seat"/> (an open Seat), or to spectate with null.</summary>
    public void RequestSeat(SideId? seat)
    {
        using PacketWriter writer = new(4);
        LanMessages.WriteTakeSeat(writer, seat);
        SendMessageToHost(LanMessages.CmdTakeSeat, writer);
    }

    /// <summary>True on the Host when every Seat for a Guest is held, so the match can start.</summary>
    private bool AllGuestSeatsHeld
    {
        get
        {
            foreach (SideId side in _hostMatchSettings.Seats.GuestSides)
            {
                if (GuestNumberIn(side) == null)
                {
                    return false;
                }
            }

            return true;
        }
    }

    private bool IsGuestSeat(SideId? seat) =>
        seat is not SideId side || ((int)side < _hostMatchSettings.Seats.Count && _hostMatchSettings.Seats[side] == SeatOccupant.Guest);

    /// <summary>Adds a Guest that passed the version check as a Spectator with the lowest free number.</summary>
    private void AdmitGuest(ulong peerId)
    {
        int number = 1;
        while (HasGuestNumber(number))
        {
            number++;
        }

        _guests[(long)peerId] = new GuestSlot { Number = number };
    }

    private bool HasGuestNumber(int number)
    {
        foreach (GuestSlot slot in _guests.Values)
        {
            if (slot.Number == number)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Spectates every Guest whose Seat the Host gave to someone else or that the Format dropped.</summary>
    private void ReconcileGuestSeats()
    {
        foreach (GuestSlot slot in _guests.Values)
        {
            if (!IsGuestSeat(slot.Seat))
            {
                slot.Seat = null;
            }
        }
    }

    /// <summary>
    /// Forgets the Guest on <paramref name="peerId"/>. In a match, a seated Guest's Side surrenders; in
    /// Match setup the others stay; on the result screen the Host stays there.
    /// </summary>
    private void RemoveGuest(long peerId, GuestLeftReason reason, string resultScreenStatus)
    {
        if (!_guests.Remove(peerId, out GuestSlot? slot))
        {
            return;
        }

        switch (_phase)
        {
            case LanSessionPhase.LoadingArena:
            case LanSessionPhase.Playing:
                if (slot.Seat is SideId seat)
                {
                    _seatsLeftDuringMatch.Add(seat);
                    SeatedGuestLeftMatch?.Invoke(seat);
                }

                TryBeginArenaPlay();
                RosterChanged?.Invoke();
                break;
            case LanSessionPhase.OnResultScreen:
                SetPhase(LanSessionPhase.OnResultScreen, resultScreenStatus);
                RosterChanged?.Invoke();
                if (reason == GuestLeftReason.LeftResultScreen)
                {
                    GuestLeft?.Invoke(reason);
                }

                break;
            default:
                if (_guests.Count == 0)
                {
                    SetPhase(LanSessionPhase.HostingWaiting, WaitingForGuestStatus);
                }
                else
                {
                    SetPhase(LanSessionPhase.InMatchSetup, reason == GuestLeftReason.Disconnected ? "A Guest disconnected." : "A Guest left Match setup.");
                }

                SendRosterToGuests();
                GuestLeft?.Invoke(reason);
                break;
        }
    }

    private void SendRosterToGuests()
    {
        if (IsLanHost)
        {
            IReadOnlyList<LanRosterEntry> roster = Roster;
            foreach (KeyValuePair<long, GuestSlot> guest in _guests)
            {
                using PacketWriter writer = new(32);
                LanMessages.WriteRoster(writer, guest.Value.Number, roster);
                SendNamedPacket((int)guest.Key, LanMessages.Roster, writer.ToArray());
            }
        }

        RosterChanged?.Invoke();
    }

    private void HandleRosterMessage(ulong senderClientId, PacketReader reader)
    {
        if (_mode != NetworkRole.LanGuest)
        {
            return;
        }

        LanMessages.ReadRoster(reader, out int number, _receivedRoster);
        _localGuestNumber = number;
        _localSeat = null;
        foreach (LanRosterEntry entry in _receivedRoster)
        {
            if (entry.Number == number)
            {
                _localSeat = entry.Seat;
            }
        }

        RosterChanged?.Invoke();
    }

    private void HandleTakeSeatMessage(ulong senderClientId, PacketReader reader)
    {
        if (_mode != NetworkRole.LanHost || !_guests.TryGetValue((long)senderClientId, out GuestSlot? slot))
        {
            return;
        }

        SideId? seat = LanMessages.ReadTakeSeat(reader);
        // A Guest may only take an open Seat; the Host decides about Seats other Guests hold.
        if (seat is SideId side && GuestNumberIn(side) is int holder && holder != slot.Number)
        {
            SendRosterToGuests();
            return;
        }

        if (!AssignGuestSeat(slot.Number, seat))
        {
            SendRosterToGuests();
        }
    }

    private void ForgetRoster()
    {
        _guests.Clear();
        _receivedRoster.Clear();
        _seatsLeftDuringMatch.Clear();
        _localGuestNumber = 0;
        _localSeat = null;
        _hostArenaLoaded = false;
    }
}
