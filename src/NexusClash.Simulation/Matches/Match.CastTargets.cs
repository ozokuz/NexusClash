using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// What a cast names: the Unit, building or Deposit found by its id and checked when the Order
/// applies, and what an ability does to it. An enemy or a Deposit the Team doesn't see is refused as
/// an id nothing has, so the answer never tells what the fog hides.
/// </summary>
public sealed partial class Match
{
    private static bool IsInCastRange(AbilityRecord ability, float distance) => ability.CastRange <= 0f || distance <= ability.CastRange;

    /// <summary>The target a cast of <paramref name="ability"/> names, when it is one the ability takes and in range of <paramref name="hero"/>.</summary>
    private OrderRejection FindCastTarget(UnitState hero, AbilityRecord ability, EntityId id, out CastTarget target)
    {
        target = default;
        OrderRejection rejection = ability.Targeting switch
        {
            AbilityTargeting.EnemyUnit or AbilityTargeting.EnemyBuilding when !IsVisibleTo(hero.Side, id) => OrderRejection.TargetNotVisible,
            AbilityTargeting.Deposit => FindDepositTarget(hero, id, out target),
            AbilityTargeting.FriendlyUnit or AbilityTargeting.EnemyUnit => FindUnitTarget(hero, ability, id, out target),
            _ => FindBuildingTarget(hero, ability, id, out target),
        };
        return rejection == OrderRejection.None && !IsInCastRange(ability, target.Distance) ? OrderRejection.OutOfCastRange : rejection;
    }

    private OrderRejection FindDepositTarget(UnitState hero, EntityId id, out CastTarget target)
    {
        target = default;
        if (!Fog.IsDepositVisible(hero.Side, id) || !TryGetDeposit(id, out DepositState deposit))
        {
            return OrderRejection.TargetNotVisible;
        }

        if (!IsGatherable(deposit))
        {
            return OrderRejection.InvalidTarget;
        }

        Vector3 edge = ClosestEdgePoint(deposit.Position, Settings.DepositFootprint, hero.Position);
        target = new CastTarget(id, deposit.Position, UnitMover.FlatDistance(edge, hero.Position));
        return OrderRejection.None;
    }

    private OrderRejection FindUnitTarget(UnitState hero, AbilityRecord ability, EntityId id, out CastTarget target)
    {
        target = default;
        if (!_unitsById.TryGetValue(id, out UnitState? unit) || !unit.IsAlive)
        {
            return OrderRejection.InvalidTarget;
        }

        OrderRejection rejection = CheckCastSide(hero.Side, ability, unit.Side);
        if (rejection == OrderRejection.None && unit.Hero != null && ability.TargetLimits.HasFlag(AbilityTargetLimits.NoHeroes))
        {
            rejection = OrderRejection.HeroNotAllowed;
        }

        if (rejection == OrderRejection.None && !AreAllies(unit.Side, hero.Side) && !MayHarm(hero.Id, null, unit))
        {
            rejection = OrderRejection.KeptApartThere;
        }

        if (rejection == OrderRejection.None && ability.Targeting == AbilityTargeting.EnemyUnit && !unit.CanBeHit)
        {
            rejection = OrderRejection.TargetInFlight;
        }

        target = new CastTarget(id, unit.Position, UnitEdgeDistance(unit, hero.Position), Unit: unit);
        return rejection;
    }

    private OrderRejection FindBuildingTarget(UnitState hero, AbilityRecord ability, EntityId id, out CastTarget target)
    {
        target = default;
        if (!_buildingsById.TryGetValue(id, out BuildingState? building) || !building.IsAlive)
        {
            return OrderRejection.InvalidTarget;
        }

        OrderRejection rejection = CheckCastSide(hero.Side, ability, building.Side);
        if (rejection == OrderRejection.None && !Definitions.Allows(ability.TargetLimits, building.Definition, building.IsUnderConstruction))
        {
            rejection = OrderRejection.InvalidTarget;
        }

        target = new CastTarget(id, building.Position, DistanceToEdge(building, hero.Position), Building: building);
        return rejection;
    }

    private OrderRejection CheckCastSide(SideId side, AbilityRecord ability, SideId target)
    {
        bool isAlly = AreAllies(target, side);
        if (ability.Targeting is AbilityTargeting.EnemyUnit or AbilityTargeting.EnemyBuilding)
        {
            return isAlly ? OrderRejection.FriendlyTarget : OrderRejection.None;
        }

        return isAlly && (target == side || !ability.TargetLimits.HasFlag(AbilityTargetLimits.OnlyOwnSide)) ? OrderRejection.None : OrderRejection.InvalidTarget;
    }

    /// <summary>Does what <paramref name="ability"/> does to the one it names; an effect that works at a point works where that stands.</summary>
    private OrderRejection CastOn(UnitState hero, AbilityRecord ability, CastTarget target, float? chosen)
    {
        switch (ability.Effect, target)
        {
            case (OverclockBurst burst, { Unit: UnitState unit }):
                unit.Conditions.Overclock(burst, hero.Side);
                return OrderRejection.None;
            case (BlockShots block, { Unit: UnitState unit }):
                GiveBlock(unit, block, hero.Side);
                return OrderRejection.None;
            case (MagnetPull pull, { Unit: UnitState unit }):
                if (!unit.CanBeForced)
                {
                    return OrderRejection.NothingToAffect;
                }

                unit.Forced.Drag(hero.Id, pull.Speed, pull.Seconds);
                return OrderRejection.None;
            case (AffectUnits affect, { Unit: UnitState unit }):
                if (affect.Units.Count > 0 && !affect.Units.Contains(unit.Definition))
                {
                    return OrderRejection.InvalidTarget;
                }

                AffectOne(unit, affect, hero.Side, hero.Position);
                return OrderRejection.None;
            case (ChallengeUnit challenge, { Unit: UnitState unit }):
                Challenge(hero, unit, challenge.Seconds);
                return OrderRejection.None;
            case (FlyAtUnit fly, { Unit: UnitState unit }):
                return FlyAt(hero, unit, fly);
            case (StickyBomb bomb, { Unit: UnitState unit }):
                AddArea(hero, ability.Id, unit.Position, unit.Position, bomb.Seconds, unit.Id);
                return OrderRejection.None;
            case (SwarmUnit swarm, { Unit: UnitState unit }):
                AddArea(hero, ability.Id, unit.Position, unit.Position, swarm.Seconds, unit.Id);
                return OrderRejection.None;
            case (ExtraNeighbours extra, { Building: BuildingState building }):
                return AddNeighbours(building, extra);
            case (SpoilBatch, { Building: BuildingState { AutomaticFactory: AutomaticFactoryState cycle } building }):
                return SpoilNextBatch(hero, building, cycle);
            case (StripSite, { Building: BuildingState { IsUnderConstruction: true } site }):
                StartStripping(hero, site);
                return OrderRejection.None;
            case (GutBuilding gut, { Building: BuildingState { IsUnderConstruction: false } building }):
                StartStripping(hero, building);
                hero.Hero!.StartGutting(gut.Seconds);
                return OrderRejection.None;
            case (WorkBurst burst, { Building: BuildingState building }):
                if (!building.IsOperational || !DoesWork(building) || building.Conditions.IsBursting || building.Conditions.IsResting)
                {
                    return OrderRejection.NothingToAffect;
                }

                building.Conditions.Burst(burst);
                return OrderRejection.None;
            case (BraceBuilding brace, { Building: BuildingState building }):
                building.Conditions.Brace(brace.Seconds);
                return OrderRejection.None;
            case (OpenSooner open, { Building: BuildingState building }):
                return OpenSooner(building, open.Seconds);
            case (TakeApart, { Building: BuildingState building }):
                return ReturnAllOf(building);
            case (FetchFromDeposit { IsFair: true }, { Unit: null, Building: null }) when !MayFetchFairly(hero.Side, GetDeposit(target.Id)):
                return OrderRejection.DepositNotFree;
            case (CallBuilders call, { Building: BuildingState building }):
                return SendBuilders(hero, call, building);
            case (FetchFromDeposit fetch, { Unit: null, Building: null }):
                return FlyOffTo(hero, fetch, GetDeposit(target.Id));
            default:
                Vector3 point = target.Position;
                return CastAt(hero, ability, ref point, chosen);
        }
    }

    /// <summary>What a cast names, where that stands and how far its edge is from the Hero; a Deposit is neither a Unit nor a building.</summary>
    private readonly record struct CastTarget(EntityId Id, Vector3 Position, float Distance, UnitState? Unit = null, BuildingState? Building = null);
}
