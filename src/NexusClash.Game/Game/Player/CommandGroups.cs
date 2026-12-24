using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Units;

namespace NexusClash.Player;

/// <summary>
/// The local player's Command groups: up to ten saved sets of their own Units, one per digit key.
/// A Unit can be in several groups and drops out of every group when it dies. Local UI only.
/// </summary>
public sealed class CommandGroups
{
    public const int Count = 10;

    private readonly List<Unit>[] _groups = new List<Unit>[Count];

    public CommandGroups()
    {
        for (int i = 0; i < Count; i++)
        {
            _groups[i] = new List<Unit>();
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
        List<Unit> group = _groups[index];
        for (int i = 0; i < units.Count; i++)
        {
            Unit unit = units[i];
            if (IsLive(unit) && !group.Contains(unit))
            {
                group.Add(unit);
            }
        }
    }

    /// <summary>The live Units of group <paramref name="index"/>; dead ones are dropped first.</summary>
    public IReadOnlyList<Unit> Get(int index)
    {
        List<Unit> group = _groups[index];
        group.RemoveAll(unit => !IsLive(unit));
        return group;
    }

    private static bool IsLive(Unit? unit) => unit != null && GodotObject.IsInstanceValid(unit) && unit.IsAlive;
}
