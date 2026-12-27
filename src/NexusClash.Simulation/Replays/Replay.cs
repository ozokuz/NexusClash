using System;
using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Victory;

namespace NexusClash.Simulation.Replays;

/// <summary>
/// What a Replays list shows without reading the orders: the versions that recorded it, when, the
/// Match settings the game encoded (opaque to the simulation), how long the match ran and how it
/// ended, and whether the player marked it <see cref="Kept"/>.
/// </summary>
/// <param name="SimulationVersion">The <see cref="Simulation.SimulationVersion"/> that recorded it; only that version plays it.</param>
/// <param name="MapGeneratorVersion">The <see cref="MapGenerator.Version"/> that made its Map.</param>
/// <param name="GameVersion">The game build that recorded it, for display.</param>
/// <param name="RecordedAtUtcTicks">When the match ended or stopped being recorded, as UTC <see cref="DateTime.Ticks"/>.</param>
/// <param name="Settings">The Match settings as the game encoded them; the simulation never reads them.</param>
/// <param name="LengthTicks">How many simulation ticks the match ran.</param>
/// <param name="Finished">True when the match ended with a result (a win or a Draw); false when it was interrupted or left.</param>
/// <param name="Winner">The winning Side, or null for a Draw or an unfinished match.</param>
/// <param name="EndReason">How the winner won, or None.</param>
/// <param name="Kept">True when the player asked to keep this Replay.</param>
public sealed record ReplayHeader(
    int SimulationVersion,
    int MapGeneratorVersion,
    string GameVersion,
    long RecordedAtUtcTicks,
    byte[] Settings,
    long LengthTicks,
    bool Finished,
    SideId? Winner,
    MatchEndReason EndReason,
    bool Kept = false)
{
    /// <summary>
    /// The Faction each Side played, in Seat order: with <see cref="Settings"/> and the Map, what the
    /// match is rebuilt from. Empty only in a header no recording filled in, and in Replays older than Factions.
    /// </summary>
    public ValueList<DefinitionId> Factions { get; init; } = [];

    /// <summary>
    /// The Match mode the match was played in, which it is rebuilt in. Null only in a header no recording
    /// filled in, and in Replays older than Match modes.
    /// </summary>
    public DefinitionId? Mode { get; init; }

    /// <summary>The Environment the match was played in, which it is rebuilt in. Null as <see cref="Mode"/> is, and in Replays older than Environments.</summary>
    public DefinitionId? Environment { get; init; }

    /// <summary>The Event seed the match was played with, which it is rebuilt from. 0 in Replays older than Event seeds.</summary>
    public int EventSeed { get; init; }

    /// <summary>The Centres of Glades that whoever recorded it had in the matches before (<see cref="MatchStartSettings.UsedCentres"/>). Empty in Replays older than that.</summary>
    public ValueList<DefinitionId> UsedCentres { get; init; } = [];

    /// <summary>The match's length in simulated seconds.</summary>
    public float LengthSeconds => TickRate.SecondsOf(LengthTicks);

    /// <summary>True when this build can play the Replay: the same simulation and Map generator versions (ADR 0009). The only compatibility check.</summary>
    public bool IsPlayable =>
        SimulationVersion == Simulation.SimulationVersion.Current && MapGeneratorVersion == MapGenerator.Version;
}

/// <summary>
/// A recording of a match (ADR 0009): its <see cref="ReplayHeader"/>, every order applied stamped with
/// its tick and phase, Bots' included, the state hash every <see cref="HashIntervalTicks"/>
/// ticks, and the periodic <see cref="Keyframes"/> a seek starts from. Playing it re-simulates the
/// match from the Map seed (or the nearest Keyframe) with the Bots off.
/// </summary>
public sealed class Replay
{
    public Replay(
        ReplayHeader header,
        IReadOnlyList<AppliedOrder> orders,
        int hashIntervalTicks,
        IReadOnlyList<StateHashEntry> hashes,
        IReadOnlyList<SimulationKeyframe>? keyframes = null)
    {
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(orders);
        ArgumentNullException.ThrowIfNull(hashes);
        ArgumentOutOfRangeException.ThrowIfLessThan(hashIntervalTicks, 1);
        Header = header;
        Orders = orders;
        HashIntervalTicks = hashIntervalTicks;
        Hashes = hashes;
        Keyframes = keyframes ?? [];
        for (int i = 1; i < Keyframes.Count; i++)
        {
            if (Keyframes[i].Tick <= Keyframes[i - 1].Tick)
            {
                throw new ArgumentException("Keyframes must be in tick order, one per tick.", nameof(keyframes));
            }
        }
    }

    public ReplayHeader Header { get; }

    /// <summary>Every order in the order it was applied: by tick, then phase.</summary>
    public IReadOnlyList<AppliedOrder> Orders { get; }

    public int HashIntervalTicks { get; }

    /// <summary>The recorded state hashes, by tick.</summary>
    public IReadOnlyList<StateHashEntry> Hashes { get; }

    /// <summary>The persisted Keyframes, earliest first: each the state between two ticks, before its tick ran.</summary>
    public IReadOnlyList<SimulationKeyframe> Keyframes { get; }

    /// <summary>This Replay with <paramref name="header"/> in place of its own.</summary>
    public Replay WithHeader(ReplayHeader header) => new(header, Orders, HashIntervalTicks, Hashes, Keyframes);
}
