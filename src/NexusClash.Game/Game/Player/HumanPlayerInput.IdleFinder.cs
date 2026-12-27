using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Player;

/// <summary>
/// The Idle finder: <see cref="GameActions.FindIdleUnits"/> selects the next Idle Unit and centers the camera on it, with <see cref="GameActions.AddModifier"/> it selects all
/// Idle Units, and the HUD's Idle counts select the Idle Units of one type. Local UI only.
/// </summary>
public sealed partial class HumanPlayerInput
{
    private readonly List<Unit> _idleUnitBuffer = new();
    private Unit? _lastCycledIdleUnit;

    /// <summary>Selects every Idle Unit of the local Side, only those of <paramref name="type"/> when given.</summary>
    public bool SelectIdleUnits(DefinitionId? type, MatchController? match = null)
    {
        match ??= ActiveMatch;
        if (match == null || match.IsSpectating)
        {
            return false;
        }

        IdleUnits.Collect(match, LocalSide, type, _idleUnitBuffer);
        if (_idleUnitBuffer.Count == 0)
        {
            return false;
        }

        _selection.ReplaceWithUnits(_idleUnitBuffer);
        return true;
    }

    /// <summary>Selects the Idle Unit after the last one cycled to, wrapping around, and centers the camera on it.</summary>
    private bool CycleIdleUnit(MatchController match)
    {
        IdleUnits.Collect(match, LocalSide, null, _idleUnitBuffer);
        if (_idleUnitBuffer.Count == 0)
        {
            return false;
        }

        Unit next = _idleUnitBuffer[NextIdleIndex(match)];
        _lastCycledIdleUnit = next;
        _selection.SelectSingleUnit(next);
        if (_mainCamera is RtsCameraController camera)
        {
            camera.CenterOn(next.GlobalPosition);
        }

        return true;
    }

    /// <summary>
    /// The first Idle Unit that comes after the last cycled one in the match's Unit order, so the cycle
    /// carries on when that Unit is no longer Idle.
    /// </summary>
    private int NextIdleIndex(MatchController match)
    {
        if (_lastCycledIdleUnit == null || !GodotObject.IsInstanceValid(_lastCycledIdleUnit))
        {
            return 0;
        }

        IReadOnlyList<Unit> units = match.GetUnits(LocalSide);
        int lastPosition = IndexOf(units, _lastCycledIdleUnit);
        if (lastPosition < 0)
        {
            return 0;
        }

        for (int i = 0; i < _idleUnitBuffer.Count; i++)
        {
            if (IndexOf(units, _idleUnitBuffer[i]) > lastPosition)
            {
                return i;
            }
        }

        return 0;
    }

    private static int IndexOf(IReadOnlyList<Unit> units, Unit unit)
    {
        for (int i = 0; i < units.Count; i++)
        {
            if (units[i] == unit)
            {
                return i;
            }
        }

        return -1;
    }
}
