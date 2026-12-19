using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation;

namespace NexusClash.Match;

/// <summary>
/// The Seats of Match setup, one per Side in Seat order (Seat i + 1 belongs to <see cref="SideId"/> i),
/// each held by the Host, a Guest or a Bot. The Host may take no Seat and spectate; a match runs
/// over LAN exactly when a Seat is for a Guest. Which Guest takes such a Seat is the LAN session's
/// roster; until one does, the Seat is open. Up to three Guests hold Seats. Compares by its occupants.
/// </summary>
public sealed class MatchSeats : IEquatable<MatchSeats>
{
    private readonly SeatOccupant[] _occupants;

    private MatchSeats(SeatOccupant[] occupants)
    {
        this._occupants = occupants;
    }

    /// <summary>1v1: the Host plays Cyan against a Bot.</summary>
    public static MatchSeats HostVsBot { get; } = new([SeatOccupant.Host, SeatOccupant.Bot]);

    /// <summary>1v1 over LAN: the Host plays Cyan against a Guest.</summary>
    public static MatchSeats HostVsGuest { get; } = new([SeatOccupant.Host, SeatOccupant.Guest]);

    /// <summary>1v1 between two Bots, with the Host spectating.</summary>
    public static MatchSeats BotVsBot { get; } = new([SeatOccupant.Bot, SeatOccupant.Bot]);

    /// <summary>Seats held by <paramref name="occupants"/>, one per Side in Side order.</summary>
    public static MatchSeats Of(params SeatOccupant[] occupants)
    {
        ArgumentNullException.ThrowIfNull(occupants);
        return new MatchSeats([.. occupants]);
    }

    /// <summary>The default Seats of <paramref name="format"/>: the Host in the first Seat, Bots in the rest.</summary>
    public static MatchSeats DefaultFor(MatchFormat format)
    {
        var seats = new SeatOccupant[MatchFormats.SideCount(format)];
        Array.Fill(seats, SeatOccupant.Bot);
        seats[0] = SeatOccupant.Host;
        return new MatchSeats(seats);
    }

    /// <summary>How many Seats there are: one per Side.</summary>
    public int Count => _occupants.Length;

    /// <summary>Who holds the Seat of <paramref name="side"/>.</summary>
    public SeatOccupant this[SideId side] => _occupants[(int)side];

    /// <summary>True when the Host or a Guest holds a Seat; false when Bots hold every Seat.</summary>
    public bool HasHuman => _occupants.Any(o => o != SeatOccupant.Bot);

    /// <summary>True when a Guest holds a Seat, so the match runs over LAN.</summary>
    public bool HasGuest => _occupants.Contains(SeatOccupant.Guest);

    /// <summary>The most Seats Guests may hold at once (ADR 0010); the other Guests spectate.</summary>
    public const int MaxGuestSeats = 3;

    /// <summary>How many Seats are for Guests, held or still open.</summary>
    public int GuestSeatCount => _occupants.Count(o => o == SeatOccupant.Guest);

    /// <summary>The Side whose Seat the Host holds, or null when the Host spectates.</summary>
    public SideId? HostSide => SideOf(SeatOccupant.Host);

    /// <summary>The first Side whose Seat is for a Guest, or null when no Guest plays.</summary>
    public SideId? GuestSide => SideOf(SeatOccupant.Guest);

    /// <summary>The Sides whose Seats are for Guests, in Seat order.</summary>
    public IReadOnlyList<SideId> GuestSides
    {
        get
        {
            List<SideId> sides = new();
            for (int i = 0; i < _occupants.Length; i++)
            {
                if (_occupants[i] == SeatOccupant.Guest)
                {
                    sides.Add((SideId)i);
                }
            }

            return sides;
        }
    }

    /// <summary>Why these Seats can't start a match, or empty when they can.</summary>
    public string Problem
    {
        get
        {
            if (_occupants.Count(o => o == SeatOccupant.Host) > 1)
            {
                return "The Host can hold only one Seat.";
            }

            if (GuestSeatCount > MaxGuestSeats)
            {
                return "At most three Guests can hold Seats.";
            }

            return string.Empty;
        }
    }

    /// <summary>These Seats with <paramref name="side"/>'s Seat held by <paramref name="occupant"/>.</summary>
    public MatchSeats With(SideId side, SeatOccupant occupant)
    {
        SeatOccupant[] copy = [.. _occupants];
        copy[(int)side] = occupant;
        return new MatchSeats(copy);
    }

    /// <summary>The occupants in Side order.</summary>
    public SeatOccupant[] ToArray() => [.. _occupants];

    public bool Equals(MatchSeats? other) => other != null && _occupants.SequenceEqual(other._occupants);

    public override bool Equals(object? obj) => Equals(obj as MatchSeats);

    public override int GetHashCode()
    {
        HashCode hash = new();
        foreach (SeatOccupant occupant in _occupants)
        {
            hash.Add(occupant);
        }

        return hash.ToHashCode();
    }

    public override string ToString() => string.Join(" vs ", _occupants);

    private SideId? SideOf(SeatOccupant occupant)
    {
        int index = Array.IndexOf(_occupants, occupant);
        return index < 0 ? null : (SideId)index;
    }
}
