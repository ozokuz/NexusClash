using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Attackers whose target slips behind trees or rocks. There a target is soon out of sight, and would get away at every corner if its attackers stopped. Only where a fill
/// <see cref="FillRecord.BlocksSight"/>: anywhere else an attacker stops, as it always did.
/// </summary>
public sealed partial class Match
{
    /// <summary>The target each attacker saw last, and where. An attacker that couldn't act for a while must not learn where its target has gone since.</summary>
    private readonly SortedDictionary<EntityId, Sighting> _sightings = [];

    /// <summary>
    /// Once <paramref name="unit"/> doesn't see its <paramref name="target"/> any more, it goes on to where it saw it last and fights whom it meets.
    /// False when it still sees it, never did, or can't get there.
    /// </summary>
    private bool TryFollowIntoTheWoods(UnitState unit, WeaponState combat, EntityId target, Vector3 place)
    {
        if (!Fog.IsSightBlockedByFills || unit.Neutral != null)
        {
            return false;
        }

        if (Fog.CanTarget(unit.Side, target))
        {
            _sightings[unit.Id] = new Sighting(target, place);
            return false;
        }

        if (!_sightings.Remove(unit.Id, out Sighting last) || last.Target != target
            || !unit.Mover.TryValidateDestination(this, last.Place, out Vector3 lastSeen, out Vector3[]? path))
        {
            return false;
        }

        // Its other Orders still come after that.
        HoldFireForMove(combat);
        unit.Mover.TryMoveToValidated(this, lastSeen, path, AttackStoppingDistanceOf(combat));
        BeginAttackMove(unit.Id, lastSeen, AttackStoppingDistanceOf(combat));
        return true;
    }

    private void WalkSightings(IStateWalker walker)
    {
        if (Fog.IsSightBlockedByFills)
        {
            WalkByUnit(walker, _sightings, seen =>
            {
                int target = seen.Target.Value;
                Vector3 place = seen.Place;
                walker.Walk(ref target);
                walker.Walk(ref place);
                return new Sighting(new EntityId(target), place);
            });
        }
    }

    private readonly record struct Sighting(EntityId Target, Vector3 Place);
}
