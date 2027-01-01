using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>What happens to dead Units at the end of a tick, and to what they carried.</summary>
public sealed partial class Match
{
    /// <summary>Deals <paramref name="amount"/> damage to Unit <paramref name="id"/> at once. True when the hit killed it.</summary>
    /// <param name="mayLieWounded">True when one whose Side carries off its wounded doesn't die of it yet.</param>
    private bool DamageUnit(EntityId id, int amount, bool mayLieWounded = false)
    {
        if (!_unitsById.TryGetValue(id, out UnitState? unit) || !unit.TakeDamage(IsSparedInArena(unit, amount) ? unit.Hp - 1 : amount))
        {
            return false;
        }

        if (mayLieWounded)
        {
            FallWounded(unit);
        }

        unit.Mover.Disable(this);
        DropWall(unit);
        DropCargoOf(unit);
        ClearWork(unit);
        unit.Queue.Clear();
        return true;
    }

    /// <summary>Drops dead Units from <see cref="Units"/> in entity-id order, each with an <see cref="EntityDestroyed"/> event.</summary>
    private void ApplyUnitRemovals()
    {
        int kept = 0;
        for (int i = 0; i < _units.Count; i++)
        {
            UnitState unit = _units[i];
            if (unit.IsAlive)
            {
                _units[kept++] = unit;
                continue;
            }

            DropDelivery(unit.Id);
            DropPost(unit.Id);
            DropFetch(unit.Id);
            DropEnvoy(unit.Id);
            DropLighter(unit);
            DropGladeErrand(unit.Id);
            DropSurvey(unit.Id);
            _unitsById.Remove(unit.Id);
            ReturnStolen(unit);
            if (unit.IsWounded)
            {
                LayDown(unit);
                continue;
            }

            NoteHeroLost(unit);
            bool leavesSomething = !WasBroughtIn(unit);
            if (leavesSomething)
            {
                SalvageFrom(unit);
            }

            NoteLost(unit.Side);
            if (leavesSomething)
            {
                LeaveWreckOf(unit);
            }

            DropCarried(unit);
            LoseAnimal(unit);
            DropClearing(unit.Id);
            _sightings.Remove(unit.Id);
            _roads?.EndJob(unit.Id);
            DropWheelJob(unit.Id);
            _robotErrands.RemoveAll(errand => errand.Unit == unit.Id);
            _tickEvents.Add(new EntityDestroyed(_tick, unit.Side, unit.Position, unit.Id));
        }

        _units.RemoveRange(kept, _units.Count - kept);
    }
}
