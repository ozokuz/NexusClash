using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Units inside buildings, whatever they do there. A Unit that goes in leaves <see cref="Units"/>
/// for <see cref="UnitsInside"/>: it can't be seen, targeted, selected or ordered, takes no ground
/// and gives no sight, but keeps its entity id and counts against the Unit cap. A building that
/// drops under the rules' <see cref="MatchRulesRecord.EvacuateBelowHpShare"/> lets everyone out at
/// once and takes nobody in until it is over <see cref="MatchRulesRecord.ReopenAboveHpShare"/>
/// again; Deconstruct and Demolish let everyone out first. A hit that destroys it before it can
/// empty kills those inside.
/// </summary>
public sealed partial class Match
{
    private readonly List<UnitState> _unitsInside = new();

    /// <summary>Who has which place in which building: the one count every search for a place and every view asks.</summary>
    private readonly PlaceCount _places;

    /// <summary>Every Unit inside a building, in entity-id order; none of them is in <see cref="Units"/>. Dead ones stay until the end of the movement phase.</summary>
    public IReadOnlyList<UnitState> UnitsInside => _unitsInside;

    /// <summary>All Units of the match: those outside first, then those inside, each in entity-id order. None may come, go in or go out while it is walked.</summary>
    internal IEnumerable<UnitState> EveryUnit()
    {
        foreach (UnitState unit in _units)
        {
            yield return unit;
        }

        foreach (UnitState unit in _unitsInside)
        {
            yield return unit;
        }
    }

    /// <summary>True when <paramref name="building"/> takes one more Unit in now: it is finished, open and has a free place.</summary>
    private bool HasFreePlace(BuildingState building) =>
        building.IsOperational && !building.IsClosedToUnits
        && _places.CrewOf(building.Id) < PlacesOf(building);

    /// <summary>True while <paramref name="unit"/> is alive inside a building.</summary>
    private bool IsInsideBuilding(EntityId unit)
    {
        foreach (UnitState inside in _unitsInside)
        {
            if (inside.Id == unit)
            {
                return inside.IsAlive;
            }
        }

        return false;
    }

    /// <summary>How many Units are inside <paramref name="building"/>.</summary>
    internal int CountInside(EntityId building) => _places.InsideOf(building);

    /// <summary>The Units inside <paramref name="building"/> now, in entity-id order, in a list of their own: they may leave while it is walked.</summary>
    internal List<UnitState> UnitsInsideOf(EntityId building)
    {
        List<UnitState> inside = new();
        foreach (UnitState unit in _unitsInside)
        {
            if (unit.Inside == building)
            {
                inside.Add(unit);
            }
        }

        return inside;
    }

    /// <summary>True when <paramref name="unit"/> stands near enough to <paramref name="building"/> to go in.</summary>
    private bool IsAtBuilding(UnitState unit, BuildingState building) =>
        IsWithinReach(unit, ClosestEdgePoint(building.Position, building.Footprint, unit.Position), InteractionReachOf(unit));

    /// <summary>Where <paramref name="unit"/> walks to go into <paramref name="building"/>, with no path when it is there already; false when it can't get there.</summary>
    private bool TryPlanWalkTo(UnitState unit, BuildingState building, out Vector3 point, out Vector3[]? path)
    {
        point = unit.Position;
        path = null;
        return IsAtBuilding(unit, building)
            || TryFindInteractionPoint(unit, building.Position, building.Footprint, InteractionReachOf(unit), out point, out path);
    }

    /// <summary>Starts the walk <see cref="TryPlanWalkTo"/> planned, or stops <paramref name="unit"/> where it stands without one.</summary>
    private void WalkPlanned(UnitState unit, Vector3 point, Vector3[]? path)
    {
        if (path == null)
        {
            unit.Mover.Stop(this);
        }
        else
        {
            unit.Mover.TryMoveToValidated(this, point, path, Definitions.Rules.WorkerStopDistance);
        }
    }

    /// <summary>Keeps <paramref name="unit"/> on its way to <paramref name="building"/>, looking for a path again once it stopped short; false when there is none left.</summary>
    private bool TryKeepWalkingTo(UnitState unit, BuildingState building)
    {
        if (unit.Mover.IsMoving || unit.RepathCooldown > 0f)
        {
            return true;
        }

        unit.RepathCooldown = Definitions.Rules.WorkerRepathSeconds;
        if (!TryFindInteractionPoint(unit, building.Position, building.Footprint, InteractionReachOf(unit), out Vector3 point, out Vector3[]? path))
        {
            return false;
        }

        unit.Mover.TryMoveToValidated(this, point, path, Definitions.Rules.WorkerStopDistance);
        return true;
    }

    /// <summary>Puts the cargo <paramref name="unit"/> carries, or what it stole, into its Side's Goods.</summary>
    private void HandInCargo(UnitState unit, BuildingState building)
    {
        HandInStolen(unit, new GoodsContext(building.Id, building.Position));
        if (unit.Gathering is { HasCargo: true, CargoType: DefinitionId cargo } job)
        {
            HandIn(building, cargo, job.CargoAmount, fromWorker: true);
            job.CargoAmount = 0;
            job.CargoType = null;
        }
    }

    private void EnterBuilding(UnitState unit, BuildingState building)
    {
        unit.Mover.Stop(this);
        SilenceDrum(unit);
        unit.Inside = building.Id;
        unit.Position = building.Position;
        FillTank(unit);
        _units.Remove(unit);
        _unitsById.Remove(unit.Id);
        InsertById(_unitsInside, unit);
    }

    /// <summary>Puts <paramref name="unit"/> next to <paramref name="building"/>, where a Production building puts the Units it makes.</summary>
    private void LeaveBuilding(UnitState unit, BuildingState building)
    {
        TryFindSpawnPoint(building, allowFallback: true, out Vector3 position, out float yaw);
        _unitsInside.Remove(unit);
        unit.Inside = EntityId.None;
        unit.Position = position;
        unit.Yaw = yaw;
        unit.Mover.ResetPriority(this);
        InsertById(_units, unit);
        _unitsById.Add(unit.Id, unit);
        if (unit.Hurt is { NeedsRemedy: true })
        {
            // It can't walk: its bed is gone, so it lies before the door.
            LieDownAgain(unit);
        }
    }

    /// <summary>Lets everyone inside <paramref name="building"/> out at once, their training lost, and closes it until its HP is high enough.</summary>
    private void Evacuate(BuildingState building)
    {
        building.IsClosedToUnits = IsUnderHpShare(building, Definitions.Rules.ReopenAboveHpShare);
        foreach (UnitState unit in UnitsInsideOf(building.Id))
        {
            if (unit.Refuge is RefugeState refuge)
            {
                // It still knows what it did before the bell, and looks for another place.
                LosePlace(unit, refuge);
                LeaveBuilding(unit, building);
                continue;
            }

            if (unit.IsPatient)
            {
                // It walks off as slowly as it came, and looks for another bed.
                unit.TakeBed(EntityId.None);
                LeaveBuilding(unit, building);
                continue;
            }

            ClearOrders(unit);
            unit.Queue.Clear();
            LeaveBuilding(unit, building);
        }
    }

    /// <summary>After a hit <paramref name="building"/> survived: evacuates it when it dropped too low.</summary>
    private void EvacuateIfBadlyDamaged(BuildingState building, SideId? by)
    {
        if ((Definitions.GetBuilding(building.Definition).Places > 0 || ShelterPlacesOf(building) > 0 || BedsIn(building) > 0)
            && building.Hp < Definitions.Rules.EvacuateBelowHpShare * (double)building.MaxHp && !IsHatchShut(building))
        {
            NoteShelterBroken(building, by);
            Evacuate(building);
        }
    }

    private void ReopenWhenRecovered(BuildingState building)
    {
        if (building.IsClosedToUnits && !IsUnderHpShare(building, Definitions.Rules.ReopenAboveHpShare))
        {
            building.IsClosedToUnits = false;
        }
    }

    /// <summary>True while the building's HP is at or under <paramref name="share"/> of its full HP.</summary>
    private static bool IsUnderHpShare(BuildingState building, float share) => building.Hp <= share * (double)building.MaxHp;

    /// <summary>The hit that destroyed <paramref name="building"/> kills everyone inside; they leave the match at the tick's removal point.</summary>
    private void KillUnitsInside(BuildingState building, SideId? by, EntityId source)
    {
        NoteShelterBroken(building, by);
        foreach (UnitState unit in UnitsInsideOf(building.Id))
        {
            unit.TakeDamage(unit.Hp);
            NoteDefeated(by, unit);
            RewardDefeat(source, unit);
        }
    }

    /// <summary>Drops Units killed inside a building in entity-id order, each with an <see cref="EntityDestroyed"/> event.</summary>
    private void ApplyInsideRemovals()
    {
        for (int i = 0; i < _unitsInside.Count;)
        {
            UnitState unit = _unitsInside[i];
            if (unit.IsAlive)
            {
                i++;
                continue;
            }

            _unitsInside.RemoveAt(i);
            _places.Change();
            DropCargoOf(unit);
            ReturnStolen(unit);
            NoteHeroLost(unit);
            if (unit.IsWounded)
            {
                SalvageFrom(unit);
            }

            NoteLost(unit.Side);
            LeaveWreckOf(unit);
            _tickEvents.Add(new EntityDestroyed(_tick, unit.Side, unit.Position, unit.Id));
        }
    }

    private static void InsertById(List<UnitState> units, UnitState unit)
    {
        int at = units.Count;
        while (at > 0 && units[at - 1].Id.CompareTo(unit.Id) > 0)
        {
            at--;
        }

        units.Insert(at, unit);
    }

    private void WalkUnitsInside(IStateWalker walker)
    {
        int count = _unitsInside.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            _unitsInside.Clear();
            for (int i = 0; i < count; i++)
            {
                UnitState unit = new(_places);
                unit.Walk(walker);
                _unitsInside.Add(unit);
            }

            return;
        }

        foreach (UnitState unit in _unitsInside)
        {
            unit.Walk(walker);
        }
    }
}
