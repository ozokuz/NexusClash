using NexusClash.Simulation;
using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Match;
using NexusClash.Systems.Lan;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Victory;

namespace NexusClash.Systems.Replays;

/// <summary>
/// What a Replays list shows without reading the orders: the Game version that recorded it, when,
/// the Match settings (Format, Seats, Map seed), how long the match ran and how it ended, and
/// whether the player marked it <see cref="Kept"/>.
/// </summary>
/// <param name="Version">The Game version that recorded it; only that version can play it (ADR 0009).</param>
/// <param name="RecordedAtUtc">When the match ended, or stopped being recorded.</param>
/// <param name="Settings">The Match settings as the match was played, with its Seats.</param>
/// <param name="LengthTicks">How many simulation ticks the match ran.</param>
/// <param name="Finished">True when the match ended with a result (a win or a Draw); false when it was interrupted or left.</param>
/// <param name="Winner">The winning Side, or null for a Draw or an unfinished match.</param>
/// <param name="EndReason">How the winner won, or None.</param>
/// <param name="Kept">True when the player asked to keep this Replay.</param>
/// <remarks>Two headers are equal when every value is, <see cref="SidesKnowingEnemyHqs"/> compared in order.</remarks>
public sealed record ReplayHeader(
    LanBuildVersion Version,
    DateTime RecordedAtUtc,
    MatchSettings Settings,
    long LengthTicks,
    bool Finished,
    SideId? Winner,
    MatchEndReason EndReason,
    bool Kept = false)
{
    /// <summary>
    /// The Sides whose Team started knowing the enemy starting HQs, as the recorded match was made:
    /// playback builds its Fog of war from these, not from who watches it.
    /// </summary>
    public IReadOnlyList<SideId> SidesKnowingEnemyHqs { get; init; } = [];

    /// <summary>The match's length in simulated seconds.</summary>
    public float LengthSeconds => LengthTicks / (float)TickRate.TicksPerSecond;

    /// <summary>True when this running build can play the Replay: it recorded it (ADR 0009).</summary>
    public bool IsPlayable => Version == LanBuildVersion.Current;

    public bool Equals(ReplayHeader? other) =>
        other is not null
        && Version == other.Version
        && RecordedAtUtc == other.RecordedAtUtc
        && Equals(Settings, other.Settings)
        && LengthTicks == other.LengthTicks
        && Finished == other.Finished
        && Winner == other.Winner
        && EndReason == other.EndReason
        && Kept == other.Kept
        && SidesKnowingEnemyHqs.SequenceEqual(other.SidesKnowingEnemyHqs);

    public override int GetHashCode() => HashCode.Combine(Version, RecordedAtUtc, Settings, LengthTicks, Finished, Winner, EndReason, Kept);
}

/// <summary>
/// A recording of a finished match (ADR 0009): its <see cref="ReplayHeader"/>, every order each Side
/// gave stamped with its tick, Bots' included, and the state hash every
/// <see cref="HashIntervalTicks"/> ticks. Playing it re-simulates the match from the Map seed.
/// </summary>
public sealed class Replay
{
    public Replay(ReplayHeader header, IReadOnlyList<AppliedOrder> orders, int hashIntervalTicks, IReadOnlyList<StateHashEntry> hashes)
    {
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(orders);
        ArgumentNullException.ThrowIfNull(hashes);
        ArgumentOutOfRangeException.ThrowIfLessThan(hashIntervalTicks, 1);
        Header = header;
        Orders = orders;
        HashIntervalTicks = hashIntervalTicks;
        Hashes = hashes;
    }

    public ReplayHeader Header { get; }

    /// <summary>Every order in the order it was applied.</summary>
    public IReadOnlyList<AppliedOrder> Orders { get; }

    public int HashIntervalTicks { get; }

    /// <summary>The recorded state hashes, by tick.</summary>
    public IReadOnlyList<StateHashEntry> Hashes { get; }

    /// <summary>The Match settings playback builds its match from: the recorded ones with every Seat a Bot, so nobody holds a Seat.</summary>
    public MatchSettings PlaybackSettings
    {
        get
        {
            var bots = new SeatOccupant[Header.Settings.Seats.Count];
            Array.Fill(bots, SeatOccupant.Bot);
            return Header.Settings with { Seats = MatchSeats.Of(bots) };
        }
    }

    /// <summary>This Replay with <paramref name="header"/> in place of its own.</summary>
    public Replay WithHeader(ReplayHeader header) => new(header, Orders, HashIntervalTicks, Hashes);
}
