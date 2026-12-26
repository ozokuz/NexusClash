using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Player;

/// <summary>
/// The local player's Command groups: up to ten saved sets of their own Units, one per digit key.
/// A Unit can be in several groups and drops out of every group when it dies. One inside a building
/// stays in its groups, though it can't be recalled until it comes out. Local UI only.
/// </summary>
public sealed class CommandGroups
{
    public const int Count = 10;

    private readonly List<EntityId>[] _groups = new List<EntityId>[Count];

    public CommandGroups()
    {
        for (int i = 0; i < Count; i++)
        {
            _groups[i] = new List<EntityId>();
        }
    }

    /// <summary>Replaces group <paramref name="index"/> with <paramref name="units"/>.</summary>
    public void Set(int index, IReadOnlyList<Unit> units)
    {
        _groups[index].Clear();
        Add(index, units);
    }

    /// <summary>Adds <paramref name="units"/> to group <paramref name="index"/>, skipping ones already in it.</summary>
    public void Add(int index, IReadOnlyList<Unit> units)
    {
        List<EntityId> group = _groups[index];
        for (int i = 0; i < units.Count; i++)
        {
            Unit unit = units[i];
            if (IsLive(unit) && !group.Contains(unit.Id))
            {
                group.Add(unit.Id);
            }
        }
    }

    /// <summary>The Units of group <paramref name="index"/> that stand in <paramref name="match"/> now; dead ones are dropped first.</summary>
    public IReadOnlyList<Unit> Get(int index, MatchController match)
    {
        List<Unit> live = [];
        _groups[index].RemoveAll(id =>
        {
            if (match.TryGetUnit(id, out Unit? unit) && IsLive(unit))
            {
                live.Add(unit);
                return false;
            }

            return !IsInsideBuilding(id, match.LastView);
        });
        return live;
    }

    private static bool IsInsideBuilding(EntityId unit, MatchView? view)
    {
        if (view == null)
        {
            return false;
        }

        foreach (BuildingView building in view.Buildings)
        {
            if (building.Detail?.Interior is not InteriorView interior)
            {
                continue;
            }

            foreach (InsideUnitView inside in interior.Units)
            {
                if (inside.Id == unit)
                {
                    return true;
                }
            }
        }

        // They may be guests in the Shelter of another Side, where only their own Side's lodgings name them.
        return view.Sides.Any(side => side.Offers?.Lodgings.Any(lodging => lodging.Lodgers.Any(lodger => lodger.Unit.Id == unit)) == true);
    }

    private static bool IsLive(Unit? unit) => unit != null && GodotObject.IsInstanceValid(unit) && unit.IsAlive;
}
