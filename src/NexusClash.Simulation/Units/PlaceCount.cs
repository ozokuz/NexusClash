using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Units;

/// <summary>
/// How many Units have a place of each kind in each building of one match. A Unit tells it of every change that counts here, and the next question after
/// one counts all Units once: asking for every building and every Unit that looks for a place costs no more than that. Nothing of it is match state.
/// </summary>
internal sealed class PlaceCount(IReadOnlyList<UnitState> outside, IReadOnlyList<UnitState> inside)
{
    private readonly Dictionary<EntityId, int> _inside = [];
    private readonly Dictionary<EntityId, int> _crew = [];
    private readonly Dictionary<EntityId, int> _beds = [];
    private readonly Dictionary<EntityId, int> _comingForCare = [];
    private readonly Dictionary<EntityId, int> _sheltered = [];
    private readonly Dictionary<(EntityId Building, SideId Side), int> _shelteredOfSide = [];
    private bool _isCurrent;

    /// <summary>A Unit came, went, died, went in or out, or took or lost a place.</summary>
    public void Change() => _isCurrent = false;

    /// <summary>Everybody inside <paramref name="building"/>, those a hit just killed too.</summary>
    public int InsideOf(EntityId building) => Of(_inside, building);

    /// <summary>Those inside <paramref name="building"/> that take the places of its crew: all but patients and those the bell called in.</summary>
    public int CrewOf(EntityId building) => Of(_crew, building);

    /// <summary>The beds of <paramref name="building"/> somebody has, or is on the way to.</summary>
    public int BedsOf(EntityId building) => Of(_beds, building);

    /// <summary>Those on their way to <paramref name="building"/> to have something used on them.</summary>
    public int ComingForCareTo(EntityId building) => Of(_comingForCare, building);

    /// <summary>The places to shelter in <paramref name="building"/> somebody has, or is on the way to.</summary>
    public int ShelteredIn(EntityId building) => Of(_sheltered, building);

    /// <summary>The places to shelter in <paramref name="building"/> that people of <paramref name="side"/> have.</summary>
    public int ShelteredIn(EntityId building, SideId side) => Of(_shelteredOfSide, (building, side));

    private int Of<TKey>(Dictionary<TKey, int> counts, TKey key)
        where TKey : notnull
    {
        if (!_isCurrent)
        {
            CountAgain();
        }

        return counts.GetValueOrDefault(key);
    }

    private void CountAgain()
    {
        _inside.Clear();
        _crew.Clear();
        _beds.Clear();
        _comingForCare.Clear();
        _sheltered.Clear();
        _shelteredOfSide.Clear();
        foreach (UnitState unit in outside)
        {
            CountPlacesOf(unit);
            if (unit is { IsAlive: true, NeedTrip: { Need: NeedKind.Care } trip })
            {
                Add(_comingForCare, trip.At);
            }
        }

        foreach (UnitState unit in inside)
        {
            CountPlacesOf(unit);
            Add(_inside, unit.Inside);
            if (unit.IsOfCrew)
            {
                Add(_crew, unit.Inside);
            }
        }

        _isCurrent = true;
    }

    private void CountPlacesOf(UnitState unit)
    {
        if (!unit.IsAlive)
        {
            return;
        }

        if (unit.Hurt is { Bed: { IsNone: false } bed })
        {
            Add(_beds, bed);
        }

        if (unit.Refuge is { Building: { IsNone: false } shelter })
        {
            Add(_sheltered, shelter);
            Add(_shelteredOfSide, (shelter, unit.Side));
        }
    }

    private static void Add<TKey>(Dictionary<TKey, int> counts, TKey key)
        where TKey : notnull => counts[key] = counts.GetValueOrDefault(key) + 1;
}
