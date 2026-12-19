using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Robots;
using NexusClash.World;

namespace NexusClash.Match;

/// <summary>
/// Keyframes and the state hash are the simulation's (ADR 0009): <see cref="CaptureKeyframe"/> and
/// <see cref="ComputeStateHash"/> hand the match's own. <see cref="RestoreKeyframe"/> puts the match
/// back, then has <see cref="HostViewSync.ResyncAfterRestore"/> bring the views in line with it.
/// </summary>
public sealed partial class MatchController
{
    /// <summary>Raised after <see cref="RestoreKeyframe"/> has put the match back to a keyframe.</summary>
    public event Action<SimulationKeyframe>? KeyframeRestored;

    /// <summary>A hash of the whole simulation state as it stands after the last tick.</summary>
    public ulong ComputeStateHash() => _simulation?.ComputeStateHash() ?? 0UL;

    /// <summary>The whole simulation state now, between two ticks. Not during a tick.</summary>
    public SimulationKeyframe CaptureKeyframe()
    {
        if (_inTick)
        {
            throw new InvalidOperationException("A keyframe can only be taken between ticks.");
        }

        if (!_initialized)
        {
            InitializeMatch();
        }

        return _simulation!.CaptureKeyframe();
    }

    /// <summary>
    /// Puts the match back to <paramref name="keyframe"/>, earlier or later than now, and lets the
    /// simulation run again if it was halted. Not during a tick.
    /// </summary>
    public void RestoreKeyframe(SimulationKeyframe keyframe)
    {
        ArgumentNullException.ThrowIfNull(keyframe);
        if (_inTick)
        {
            throw new InvalidOperationException("A keyframe can only be restored between ticks.");
        }

        if (!_initialized)
        {
            InitializeMatch();
        }

        _simulation!.RestoreKeyframe(keyframe);
        _hostViews!.ResyncAfterRestore();
        _simulationHalted = false;

        RefreshView();
        KeyframeRestored?.Invoke(keyframe);
    }
}
