using System.Collections.Generic;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Systems.FogOfWar;

namespace NexusClash.Match;

/// <summary>
/// The whole simulation state of a match at the start of one tick, held in memory while a Replay
/// plays so seeking backward can restore it (ADR 0009): the simulation's match (tick, match RNG,
/// entity ids, every Side's Goods and Deposits), the outcome and Defeated Sides, NetId and navigation counters, every
/// Side's reserved Robot cap slots, Robots and buildings, and the fog of war. Keyframes are never written to the Replay file.
/// <see cref="MatchController.CaptureKeyframe"/> takes one; <see cref="MatchController.RestoreKeyframe"/> puts it back.
/// </summary>
public sealed class MatchKeyframe
{
    /// <summary>One Side in a keyframe: its reserved Robot cap slots and its entities in tick order (its Goods are in <see cref="Simulation"/>).</summary>
    internal sealed record SideKeyframe(SideId Side, int ReservedRobotSlots, int[] Robots, int[] Buildings);

    internal MatchKeyframe(
        SimulationKeyframe simulation,
        MatchResult result,
        SideId? winningSide,
        MatchEndReason endReason,
        string interruptedReason,
        IReadOnlyList<SideId[]> defeatGroups,
        int navigationVersion,
        int nextNetId,
        IReadOnlyList<SideKeyframe> sides,
        IReadOnlyList<Robot.Keyframe> robots,
        IReadOnlyList<Building.Keyframe> buildings,
        FogOfWarSystem.Keyframe? fog)
    {
        Simulation = simulation;
        Result = result;
        WinningSide = winningSide;
        EndReason = endReason;
        InterruptedReason = interruptedReason;
        DefeatGroups = defeatGroups;
        NavigationVersion = navigationVersion;
        NextNetId = nextNetId;
        Sides = sides;
        Robots = robots;
        Buildings = buildings;
        Fog = fog;
    }

    /// <summary>The tick the keyframe was taken at: <see cref="MatchController.CurrentTick"/> before that tick ran.</summary>
    public long Tick => Simulation.Tick;

    /// <summary>The simulation's match: tick, RNG, entity ids, Goods and Deposits, from its one state walk.</summary>
    internal SimulationKeyframe Simulation { get; }
    internal MatchResult Result { get; }
    internal SideId? WinningSide { get; }
    internal MatchEndReason EndReason { get; }
    internal string InterruptedReason { get; }
    internal IReadOnlyList<SideId[]> DefeatGroups { get; }
    internal int NavigationVersion { get; }
    internal int NextNetId { get; }
    internal IReadOnlyList<SideKeyframe> Sides { get; }

    /// <summary>Every live Robot, in NetId order.</summary>
    internal IReadOnlyList<Robot.Keyframe> Robots { get; }

    /// <summary>Every live building, in the order they stand in the buildings container (which the navigation bake reads).</summary>
    internal IReadOnlyList<Building.Keyframe> Buildings { get; }

    internal FogOfWarSystem.Keyframe? Fog { get; }
}
