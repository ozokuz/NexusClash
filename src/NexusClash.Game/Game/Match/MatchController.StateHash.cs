using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Simulation;

namespace NexusClash.Match;

/// <summary>
/// The state hash of the simulation (ADR 0009): every Side's Stockpile, Robots and buildings, the
/// Deposits, the Defeated Sides and the match RNG, folded in Side order and by NetId. Replays
/// record it every few ticks and compare it on playback; the determinism test compares two runs.
/// </summary>
public sealed partial class MatchController
{
    private readonly List<Robot> _hashRobots = new();
    private readonly List<Building> _hashBuildings = new();
    private readonly List<Deposit> _hashDeposits = new();

    /// <summary>A hash of the whole simulation state as it stands after the last tick.</summary>
    public ulong ComputeStateHash()
    {
        StateHasher hasher = new();
        hasher.Add(_currentTick);
        hasher.Add(_random.State);
        hasher.Add((int)_result);
        hasher.Add(_winningSide.HasValue ? (int)_winningSide.Value + 1 : 0);
        hasher.Add((int)_endReason);
        hasher.Add(_defeatGroups.Count);
        foreach (List<SideId> group in _defeatGroups)
        {
            hasher.Add(group.Count);
            foreach (SideId defeatedSide in group)
            {
                hasher.Add((int)defeatedSide);
            }
        }

        foreach (SideId sideId in Sides)
        {
            if (!_sides.TryGetValue(sideId, out SideState? side))
            {
                continue;
            }

            hasher.Add((int)sideId);
            side.AppendStateHash(hasher);

            _hashRobots.Clear();
            foreach (Robot robot in side.Robots)
            {
                if (GodotObject.IsInstanceValid(robot))
                {
                    _hashRobots.Add(robot);
                }
            }
            _hashRobots.Sort(static (a, b) => a.NetId.CompareTo(b.NetId));
            foreach (Robot robot in _hashRobots)
            {
                robot.AppendStateHash(hasher);
            }

            _hashBuildings.Clear();
            foreach (Building building in side.Buildings)
            {
                if (GodotObject.IsInstanceValid(building))
                {
                    _hashBuildings.Add(building);
                }
            }
            _hashBuildings.Sort(static (a, b) => a.NetId.CompareTo(b.NetId));
            foreach (Building building in _hashBuildings)
            {
                building.AppendStateHash(hasher);
            }
        }

        _hashDeposits.Clear();
        // Deposits stay listed when depleted and freed; NetId and Yield are plain fields, so a
        // freed Deposit hashes the same as one still waiting for the end of the frame.
        _hashDeposits.AddRange(_deposits);
        _hashDeposits.Sort(static (a, b) => a.NetId.CompareTo(b.NetId));
        foreach (Deposit deposit in _hashDeposits)
        {
            hasher.Add(deposit.NetId);
            hasher.Add(deposit.RemainingYield);
        }

        return hasher.Value;
    }
}
