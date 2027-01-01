using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Wildlife;

namespace NexusClash.Simulation.Matches;

/// <summary>Animals with a coat (<see cref="CoatRecord"/>), and Workers who stand beside them.</summary>
public sealed partial class Match
{
    /// <summary>True when <paramref name="unit"/> is an animal that was shorn, and its coat hasn't grown back.</summary>
    internal bool IsShorn(UnitState unit) => AnimalOf(unit)?.Coat != null && _animalGroups.Exists(group => group.Shorn.Contains(unit.Id));

    /// <summary>Half a second of work by everybody who stands beside one of <paramref name="group"/> that has its coat.</summary>
    private void Shear(AnimalGroup group)
    {
        if (Environment.Wildlife[group.Kind].Coat is not CoatRecord coat)
        {
            return;
        }

        int cycle = _weather?.Number ?? 0;
        if (group.CoatsOf != cycle)
        {
            group.CoatsOf = cycle;
            group.Shorn.Clear();
        }

        UnitState? shorn = null;
        UnitState? shearer = null;
        int most = 0;
        bool isAtPeace = FoeOf(group).IsNone;
        foreach (EntityId id in group.Animals)
        {
            if (isAtPeace && !group.Shorn.Contains(id) && CountShearers(GetUnit(id), coat, out UnitState? first) is int hands && hands > most)
            {
                (shorn, shearer, most) = (GetUnit(id), first, hands);
            }
        }

        group.Shearing = most == 0 ? 0 : group.Shearing + (most * TicksPerThought);
        if (shorn == null || shearer == null || group.Shearing < coat.Seconds * TickRate.TicksPerSecond)
        {
            return;
        }

        group.Shearing = 0;
        group.Shorn.Add(shorn.Id);
        foreach (GoodAmount wool in coat.Gives)
        {
            // At the feet of one who sheared, so that the coats of a herd make one Pile.
            DropPile(wool.Good, shearer.Position, wool.Amount, Environment.Wildlife[group.Kind].LeavesSeconds);
        }
    }

    private int CountShearers(UnitState animal, CoatRecord coat, out UnitState? first)
    {
        first = null;
        int hands = 0;
        foreach (UnitState unit in _units)
        {
            if (unit.Side != SideId.Neutral && unit.Gathering != null && unit.CanBeHit && !unit.Mover.IsMoving && UnitMover.FlatDistance(unit.Position, animal.Position) <= coat.Reach)
            {
                first ??= unit;
                hands++;
            }
        }

        return hands;
    }
}
