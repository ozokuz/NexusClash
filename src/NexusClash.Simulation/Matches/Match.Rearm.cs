using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Rearming: a Unit with a Magazine walks to a finished building of its Side that offers the Good its
/// weapon fires, such as a Munitions Factory for Ammo (one it was sent to, or the nearest it can
/// reach), fills its Magazine from the Side's Goods, waits there while the Stockpile is short, then goes back to the target it was attacking.
/// In a Match mode with supply it fills its Pack as well, at any Depot too (Match.Supply.cs).
/// </summary>
public sealed partial class Match
{
    /// <summary>Gives Unit <paramref name="id"/> a Rearm Order at <paramref name="station"/>, or the nearest reachable Munitions Factory when none.</summary>
    private CombatOrderRejection Rearm(EntityId id, EntityId station, bool matchEnded = false)
    {
        if (!_unitsById.TryGetValue(id, out UnitState? unit) || !unit.IsAlive || unit.Weapon is not WeaponState combat || !CanRearm(unit))
        {
            return CombatOrderRejection.CannotRearm;
        }

        if (matchEnded)
        {
            return CombatOrderRejection.MatchEnded;
        }

        if (IsSupplied(unit))
        {
            return unit.Pack != null ? CombatOrderRejection.PackFull : CombatOrderRejection.MagazineFull;
        }

        EntityId chosen;
        bool inReach;
        Vector3 point = unit.Position;
        Vector3[]? path = null;
        if (!station.IsNone)
        {
            if (!_buildingsById.TryGetValue(station, out BuildingState? factory) || !factory.IsAlive || !CanRearmAt(unit, factory))
            {
                return CombatOrderRejection.NotAMunitionsFactory;
            }

            if (factory.Side != unit.Side)
            {
                return CombatOrderRejection.EnemyMunitionsFactory;
            }

            if (factory.IsUnderConstruction)
            {
                return CombatOrderRejection.MunitionsFactoryUnderConstruction;
            }

            if (unit.Pack != null && combat.IsMagazineFull && !HasSupplyFor(unit, factory, onlyUrgent: false))
            {
                // For shots it would wait there; for a meal it isn't worth it.
                return CombatOrderRejection.NoSupplyThere;
            }

            inReach = DistanceToEdge(factory, unit.Position) <= combat.RearmReach + Definitions.Rules.RearmReachTolerance;
            if (!inReach && !TryFindInteractionPoint(unit, factory.Position, factory.Footprint, combat.RearmReach, out point, out path))
            {
                return CombatOrderRejection.MunitionsFactoryUnreachable;
            }

            chosen = station;
        }
        else if (!TryFindNearestMunitionsFactory(unit, combat, out chosen, out inReach, out point, out path))
        {
            return unit.Pack != null ? CombatOrderRejection.NoSupplyInReach : CombatOrderRejection.NoReachableMunitionsFactory;
        }

        ClearOrders(unit);
        if (unit.Pack is PackState pack)
        {
            pack.IsOwnTrip = false;
        }

        combat.RearmStation = chosen;
        combat.Order = CombatOrder.Rearming;
        if (inReach)
        {
            unit.Mover.Stop(this);
            TryReload(unit, combat);
        }
        else
        {
            unit.Mover.TryMoveToValidated(this, point, path, Definitions.Rules.CombatStoppingDistance);
        }

        return CombatOrderRejection.None;
    }

    /// <summary>The Good <paramref name="unit"/>'s weapon fires; null for one without a Magazine.</summary>
    private DefinitionId? WeaponGoodOf(UnitState unit) => Definitions.GetUnit(unit.Definition).Weapon?.Magazine?.Good;

    /// <summary>True when <paramref name="building"/> is of a kind that offers the Good <paramref name="unit"/>'s weapon fires.</summary>
    private bool CanRearmAt(UnitState unit, BuildingState building) => CanRearmAt(Definitions.GetUnit(unit.Definition), unit.Side, building);

    /// <summary>True when <paramref name="building"/> is of a kind that offers the Good the weapon of a <paramref name="job"/> of <paramref name="side"/> fires, or something for its Pack.</summary>
    private bool CanRearmAt(UnitRecord job, SideId side, BuildingState building) => job.Pack != null ? OffersSupplyTo(job, side, building) :
        job.Weapon?.Magazine?.Good is DefinitionId good && Definitions.GetBuilding(building.Definition).RearmGood == good;

    private bool TryGetOperationalStation(WeaponState combat, out BuildingState station)
    {
        return _buildingsById.TryGetValue(combat.RearmStation, out station!) && station.IsOperational;
    }

    private void TickRearming(UnitState unit, WeaponState combat)
    {
        if (!TryGetOperationalStation(combat, out BuildingState station))
        {
            if (!TrySelectAndMoveToMunitionsFactory(unit, combat))
            {
                StopAndWait(unit, combat, CombatStop.NoReachableMunitionsFactory);
            }

            return;
        }

        if (DistanceToEdge(station, unit.Position) <= combat.RearmReach + Definitions.Rules.RearmReachTolerance)
        {
            unit.Mover.Stop(this);
            TryReload(unit, combat);
            return;
        }

        if (!unit.Mover.IsMoving && unit.RepathCooldown <= 0f)
        {
            unit.RepathCooldown = Definitions.Rules.CombatRepathSeconds;
            if (TryFindInteractionPoint(unit, station.Position, station.Footprint, combat.RearmReach, out Vector3 point, out Vector3[]? path))
            {
                unit.Mover.TryMoveToValidated(this, point, path, Definitions.Rules.CombatStoppingDistance);
            }
            else if (!TrySelectAndMoveToMunitionsFactory(unit, combat))
            {
                StopAndWait(unit, combat, CombatStop.MunitionsFactoryUnreachable);
            }
        }
    }

    private void TickWaitingForAmmo(UnitState unit, WeaponState combat)
    {
        if (!TryGetOperationalStation(combat, out _))
        {
            if (!TrySelectAndMoveToMunitionsFactory(unit, combat))
            {
                StopAndWait(unit, combat, CombatStop.NoReachableMunitionsFactory);
            }

            return;
        }

        if (IsRearmSatisfied(combat))
        {
            ResumeAfterRearm(unit, combat);
            return;
        }

        if (WeaponGoodOf(unit) is DefinitionId good
            && (unit.Pack != null && _stores is LocalStores stores && _buildingsById.TryGetValue(combat.RearmStation, out BuildingState? place) ? SupplyIn(stores, place, good) : unit.Pack != null ? 0 : Goods.Available(unit.Side, RearmPlaceOf(unit, combat), good)) > 0)
        {
            TryReload(unit, combat);
        }
    }

    /// <summary>Where <paramref name="unit"/> takes its Ammo from: the building it Rearms at.</summary>
    private GoodsContext RearmPlaceOf(UnitState unit, WeaponState combat) => _buildingsById.TryGetValue(combat.RearmStation, out BuildingState? station)
        ? new GoodsContext(station.Id, station.Position)
        : GoodsContext.At(unit.Position);

    private bool IsRearmSatisfied(WeaponState combat)
    {
        bool hasPendingAttack = !combat.ResumeTarget.IsNone && TryGetTarget(combat.ResumeTarget, out _);
        return hasPendingAttack ? combat.Ammo > 0 : combat.IsMagazineFull;
    }

    private bool BeginRearming(UnitState unit, WeaponState combat, EntityId targetToResume)
    {
        combat.ResumeTarget = !targetToResume.IsNone && TryGetTarget(targetToResume, out _) ? targetToResume : EntityId.None;
        combat.Target = CombatTarget.None;
        if (!TrySelectAndMoveToMunitionsFactory(unit, combat))
        {
            StopAndWait(unit, combat, CombatStop.NoReachableMunitionsFactory);
            return false;
        }

        return true;
    }

    private bool TrySelectAndMoveToMunitionsFactory(UnitState unit, WeaponState combat)
    {
        combat.RearmStation = EntityId.None;
        if (!TryFindNearestMunitionsFactory(unit, combat, out EntityId station, out bool inReach, out Vector3 point, out Vector3[]? path))
        {
            return false;
        }

        combat.RearmStation = station;
        combat.Order = CombatOrder.Rearming;
        combat.Stop = CombatStop.None;
        if (inReach)
        {
            unit.Mover.Stop(this);
            TryReload(unit, combat);
        }
        else
        {
            unit.Mover.TryMoveToValidated(this, point, path, Definitions.Rules.CombatStoppingDistance);
        }

        return true;
    }

    /// <summary>The nearest finished Munitions Factory of the unit's Side that it stands at or can reach.</summary>
    private bool TryFindNearestMunitionsFactory(
        UnitState unit, WeaponState combat, out EntityId station, out bool inReach, out Vector3 point, out Vector3[]? path)
    {
        station = EntityId.None;
        inReach = false;
        point = unit.Position;
        path = null;
        if (unit.Pack != null)
        {
            return TryFindSupply(unit, combat, float.PositiveInfinity, out station, out inReach, out point, out path);
        }

        List<BuildingState> candidates = new();
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == unit.Side && building.IsOperational && CanRearmAt(unit, building))
            {
                candidates.Add(building);
            }
        }

        Vector3 from = unit.Position;
        candidates.Sort((a, b) =>
        {
            int byDistance = SimMath.DistanceSquared(from, a.Position).CompareTo(SimMath.DistanceSquared(from, b.Position));
            return byDistance != 0 ? byDistance : a.Id.CompareTo(b.Id);
        });

        foreach (BuildingState candidate in candidates)
        {
            if (DistanceToEdge(candidate, from) <= combat.RearmReach + Definitions.Rules.RearmReachTolerance)
            {
                station = candidate.Id;
                inReach = true;
                return true;
            }

            if (TryFindInteractionPoint(unit, candidate.Position, candidate.Footprint, combat.RearmReach, out point, out path))
            {
                station = candidate.Id;
                return true;
            }
        }

        point = unit.Position;
        path = null;
        return false;
    }

    private void TryReload(UnitState unit, WeaponState combat)
    {
        if (unit.Pack is PackState pack)
        {
            FillPackOnTrip(unit, combat, pack);
            return;
        }

        int needed = SimMath.Max(0, combat.MagazineCapacity - combat.Ammo);
        GoodsContext at = RearmPlaceOf(unit, combat);
        if (WeaponGoodOf(unit) is DefinitionId good)
        {
            int take = SimMath.Min(needed, Goods.Available(unit.Side, at, good));
            if (take > 0 && Goods.TryCharge(unit.Side, at, good, take))
            {
                combat.Ammo += take;
            }
        }

        if (IsRearmSatisfied(combat))
        {
            ResumeAfterRearm(unit, combat);
        }
        else
        {
            WaitForAmmo(unit, combat);
        }
    }

    private void WaitForAmmo(UnitState unit, WeaponState combat)
    {
        combat.Order = CombatOrder.WaitingForAmmo;
        combat.Stop = CombatStop.WaitingForAmmo;
        if (!unit.Mover.IsSteppingAside)
        {
            // A Unit waiting for Ammo that is stepping aside for a teammate carries on: Ammo reaches it anywhere.
            unit.Mover.Stop(this);
        }
    }

    private void ResumeAfterRearm(UnitState unit, WeaponState combat)
    {
        EntityId pending = combat.ResumeTarget;
        combat.RearmStation = EntityId.None;
        combat.ResumeTarget = EntityId.None;
        combat.Stop = CombatStop.None;
        if (!pending.IsNone && TryGetTarget(pending, out _)
            && Attack(unit, combat, pending, matchEnded: false) == CombatOrderRejection.None)
        {
            return;
        }

        combat.Order = CombatOrder.Idle;
        if (!unit.Mover.IsSteppingAside)
        {
            // A Unit stepping aside for a teammate when its Ammo arrives carries on to its place.
            unit.Mover.Stop(this);
        }
    }
}
