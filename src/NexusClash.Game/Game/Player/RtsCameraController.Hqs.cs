using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;

namespace NexusClash.Player;

/// <summary>
/// <see cref="GameActions.CenterCamera"/> with nothing selected and two finished HQs: center on the HQ nearer the current view, and
/// pressing it again (without panning away) toggles to the other HQ.
/// </summary>
public sealed partial class RtsCameraController
{
    private Building? _lastCenteredHq;

    /// <summary>
    /// The local Side's finished HQ to center on: the other one when the camera still sits on the HQ
    /// it last centered on, otherwise the one nearest the current focus. Null when it has none.
    /// </summary>
    private Building? PickNearerOrOtherHq(MatchController? match)
    {
        if (match == null || match.ControlledSide is not SideId side || !match.IsInitialized)
        {
            return null;
        }

        IReadOnlyList<Building> finished = match.GetFinishedHqs(side);
        Building? pick = null;
        if (finished.Count > 1 && IsStillCenteredOn(_lastCenteredHq))
        {
            int index = IndexOf(finished, _lastCenteredHq!);
            if (index >= 0)
            {
                pick = finished[(index + 1) % finished.Count];
            }
        }

        pick ??= match.NearestFinishedHq(side, _focusPoint);
        _lastCenteredHq = pick;
        return pick;
    }

    private bool IsStillCenteredOn(Building? hq)
    {
        if (hq == null || !GodotObject.IsInstanceValid(hq) || !hq.IsInsideTree())
        {
            return false;
        }

        Vector3 hqFocus = ClampFocus(new Vector3(hq.GlobalPosition.X, 0f, hq.GlobalPosition.Z));
        return hqFocus.DistanceSquaredTo(_focusPoint) < 0.01f;
    }

    private static int IndexOf(IReadOnlyList<Building> list, Building building)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] == building)
            {
                return i;
            }
        }

        return -1;
    }
}
