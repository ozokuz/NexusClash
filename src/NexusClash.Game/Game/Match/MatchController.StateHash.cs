using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;

namespace NexusClash.Match;

/// <summary>
/// The state hash of the simulation (ADR 0009): every Side's Stockpile, Robots and buildings, the
/// Deposits, the Defeated Sides and the match RNG, folded in Side order and by NetId. Replays
/// record it every few ticks and compare it on playback; the determinism test compares two runs.
/// </summary>
public sealed partial class MatchController
{
    private readonly List<Robot> hashRobots = new();
    private readonly List<Building> hashBuildings = new();
    private readonly List<Deposit> hashDeposits = new();

    /// <summary>A hash of the whole simulation state as it stands after the last tick.</summary>
    public ulong ComputeStateHash()
    {
        StateHasher hasher = new();
        hasher.Add(currentTick);
        hasher.Add(random.State);
        hasher.Add((int)result);
        hasher.Add(winningSide.HasValue ? (int)winningSide.Value + 1 : 0);
        hasher.Add((int)endReason);
        hasher.Add(defeatGroups.Count);
        foreach (List<SideId> group in defeatGroups)
        {
            hasher.Add(group.Count);
            foreach (SideId defeatedSide in group)
            {
                hasher.Add((int)defeatedSide);
            }
        }

        foreach (SideId sideId in Sides)
        {
            if (!sides.TryGetValue(sideId, out SideState? side))
            {
                continue;
            }

            hasher.Add((int)sideId);
            side.AppendStateHash(hasher);

            hashRobots.Clear();
            foreach (Robot robot in side.Robots)
            {
                if (GodotObject.IsInstanceValid(robot))
                {
                    hashRobots.Add(robot);
                }
            }
            hashRobots.Sort(static (a, b) => a.NetId.CompareTo(b.NetId));
            foreach (Robot robot in hashRobots)
            {
                robot.AppendStateHash(hasher);
            }

            hashBuildings.Clear();
            foreach (Building building in side.Buildings)
            {
                if (GodotObject.IsInstanceValid(building))
                {
                    hashBuildings.Add(building);
                }
            }
            hashBuildings.Sort(static (a, b) => a.NetId.CompareTo(b.NetId));
            foreach (Building building in hashBuildings)
            {
                building.AppendStateHash(hasher);
            }
        }

        hashDeposits.Clear();
        // Deposits stay listed when depleted and freed; NetId and Yield are plain fields, so a
        // freed Deposit hashes the same as one still waiting for the end of the frame.
        hashDeposits.AddRange(deposits);
        hashDeposits.Sort(static (a, b) => a.NetId.CompareTo(b.NetId));
        foreach (Deposit deposit in hashDeposits)
        {
            hasher.Add(deposit.NetId);
            hasher.Add(deposit.RemainingYield);
        }

        return hasher.Value;
    }
}
