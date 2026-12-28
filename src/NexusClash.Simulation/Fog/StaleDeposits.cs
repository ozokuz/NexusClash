using System.Collections.Generic;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Fog;

/// <summary>
/// The Deposits one Team would learn something about if it saw them now, by the part of the Map they stand on: those it never found, and those that
/// changed since it saw them. Most Deposits of a long match are known as they are, and most of the others are where nobody looks. It follows from
/// the Deposits and what the Team remembers, so it is no state.
/// </summary>
internal sealed class StaleDeposits
{
    private readonly Dictionary<int, List<DepositState>> _byTile = [];
    private readonly HashSet<DepositState> _all = [];

    public void Clear()
    {
        _byTile.Clear();
        _all.Clear();
    }

    /// <summary>Holds <paramref name="deposit"/>, on tile <paramref name="tile"/> of the <see cref="SightIndex"/>, or lets go of it.</summary>
    public void Set(DepositState deposit, int tile, bool isStale)
    {
        if (isStale ? !_all.Add(deposit) : !_all.Remove(deposit))
        {
            return;
        }

        if (!_byTile.TryGetValue(tile, out List<DepositState>? here))
        {
            here = [];
            _byTile.Add(tile, here);
        }

        if (isStale)
        {
            here.Add(deposit);
            return;
        }

        here.Remove(deposit);
        if (here.Count == 0)
        {
            _byTile.Remove(tile);
        }
    }

    /// <summary>Puts into <paramref name="found"/>, in entity-id order, those that a source in <paramref name="sight"/> may reach, or all of them where <paramref name="isEverywhere"/>.</summary>
    public void Find(SightIndex sight, bool isEverywhere, List<DepositState> found)
    {
        found.Clear();
        foreach ((int tile, List<DepositState> here) in _byTile)
        {
            if (isEverywhere || sight.IsReachedAround(tile))
            {
                found.AddRange(here);
            }
        }

        found.Sort(static (a, b) => a.Id.CompareTo(b.Id));
    }
}
