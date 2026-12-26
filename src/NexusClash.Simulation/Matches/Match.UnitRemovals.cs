using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>What happens to dead Units at the end of a tick, and to what they carried.</summary>
public sealed partial class Match
{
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
            DropLighter(unit);
            DropGladeErrand(unit.Id);
            DropSurvey(unit.Id);
            _unitsById.Remove(unit.Id);
            ReturnStolen(unit);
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
            _roads?.EndJob(unit.Id);
            DropWheelJob(unit.Id);
            _robotErrands.RemoveAll(errand => errand.Unit == unit.Id);
            _tickEvents.Add(new EntityDestroyed(_tick, unit.Side, unit.Position, unit.Id));
        }

        _units.RemoveRange(kept, _units.Count - kept);
    }
}
