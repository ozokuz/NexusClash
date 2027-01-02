using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Profiling;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Views;

/// <summary>What a Unit is doing, as its Side is told.</summary>
public static partial class Observer
{
    /// <summary>What <paramref name="unit"/> is doing and on what, naming only what the viewer may know.</summary>
    private static UnitActivity ActivityOf(Match match, UnitState unit, SideId? viewer)
    {
        DefinitionId? Subject(EntityId id) => TryLocate(match, id, viewer, out _) ? DefinitionOf(match, id) : null;
        if ((BatteryActivityOf(match, unit) ?? AirActivityOf(match, unit) ?? HurtActivityOf(match, unit, viewer) ?? StakeActivityOf(match, unit) ?? CartActivityOf(match, unit) ?? LaboratoryActivityOf(match, unit)) is UnitActivity atPost)
        {
            return atPost;
        }

        if (match.CarriesAlong(unit))
        {
            return new UnitActivity(UnitActivityKind.CarryingAlong, Subject(match.EndOfHaul(unit.Id)), match.GoodHauledBy(unit.Id));
        }

        if (unit.NeedTrip is NeedTrip trip)
        {
            return trip.Need == NeedKind.Care
                ? new UnitActivity(trip.IsServed ? UnitActivityKind.GettingCare : UnitActivityKind.MovingToCare, Subject(trip.At))
                : new UnitActivity(trip.IsServed ? UnitActivityKind.Eating : UnitActivityKind.MovingToMeal, Subject(trip.At));
        }

        if (!match.IsBringingClearedLoad(unit) && (match.ClearErrandOf(unit.Id) != null || match.PieceClearedBy(unit.Id) != null))
        {
            return new UnitActivity(UnitActivityKind.Clearing) { ClearedPercent = unit.Mover.IsMoving ? null : match.PieceClearedBy(unit.Id)?.ClearedPercent };
        }

        if (unit.Ashore != null)
        {
            return new UnitActivity(UnitActivityKind.WaitingForGround);
        }

        if (match.RoadWorkOf(unit.Id) != null)
        {
            return new UnitActivity(UnitActivityKind.WorkingOnRoad);
        }

        if (match.WheelOf(unit.Id) is { IsNone: false } generator)
        {
            return new UnitActivity(match.IsCatcher(generator) ? UnitActivityKind.EmptyingCatcher : UnitActivityKind.StartingGenerator, Subject(generator));
        }

        if (match.RaceOf(unit.Id) is Events.RaceEntry race)
        {
            return new UnitActivity(race.HasArrived ? UnitActivityKind.WaitingInLine : UnitActivityKind.Racing);
        }

        if (EventActivityOf(match, unit) is UnitActivity atEvent)
        {
            return atEvent;
        }

        if (GladeActivityOf(match, unit) is UnitActivity atGlade)
        {
            return atGlade;
        }

        if (unit.Gathering is { Phase: not GatheringPhase.Idle } gathering)
        {
            DefinitionId? pileGood = match.TryGetPile(gathering.Pile, out GroundPile? pile) ? pile.Good : null;
            DefinitionId? depositGood = match.TryGetDeposit(gathering.Deposit, out DepositState deposit) ? deposit.Good : null;
            return gathering.Phase switch
            {
                GatheringPhase.MovingToDeposit when !gathering.Pile.IsNone => new UnitActivity(UnitActivityKind.MovingToPile, null, pileGood),
                GatheringPhase.Gathering when !gathering.Pile.IsNone => new UnitActivity(UnitActivityKind.Gathering, null, pileGood),
                GatheringPhase.MovingToDeposit => new UnitActivity(UnitActivityKind.MovingToDeposit, null, depositGood),
                GatheringPhase.Gathering => new UnitActivity(UnitActivityKind.Gathering, null, depositGood == null ? null : match.GoodGatheredAt(gathering.Station, deposit)),
                GatheringPhase.FetchingGoods => new UnitActivity(UnitActivityKind.FetchingGoods, Subject(match.EndOfHaul(unit.Id)), match.GoodHauledBy(unit.Id)),
                GatheringPhase.BringingGoods => new UnitActivity(UnitActivityKind.BringingGoods, Subject(match.EndOfHaul(unit.Id)), gathering.CargoType),
                GatheringPhase.Unloading => new UnitActivity(UnitActivityKind.Unloading, Subject(match.DropOffOf(unit.Id, gathering))),
                _ => gathering.IsOneTimeDelivery
                    ? new UnitActivity(UnitActivityKind.DeliveringCargo, Subject(gathering.Station), gathering.CargoType)
                    : new UnitActivity(UnitActivityKind.ReturningCargo, Subject(match.DropOffOf(unit.Id, gathering))),
            };
        }

        if (unit.Builder is { Phase: not BuilderPhase.Idle } builder)
        {
            return new UnitActivity(
                builder.RepairHpPerSecond > 0f ? UnitActivityKind.Repairing
                    : builder.Phase == BuilderPhase.Building ? UnitActivityKind.Building : UnitActivityKind.MovingToBuild,
                Subject(builder.ConstructionSite));
        }

        if (StealingActivityOf(match, unit, viewer) is UnitActivity stealing)
        {
            return stealing;
        }

        if (unit.Retraining is RetrainState retraining)
        {
            return new UnitActivity(
                retraining.Phase == RetrainPhase.Moving ? UnitActivityKind.MovingToRetrain : UnitActivityKind.WaitingToRetrain,
                Subject(retraining.Building),
                Job: retraining.To);
        }

        if (!unit.Crewing.IsNone)
        {
            return new UnitActivity(UnitActivityKind.MovingToCrew, Subject(unit.Crewing));
        }

        if (unit is { Protest: People.ProtestState protest, Refuge: null })
        {
            return new UnitActivity(protest.TicksThere > 0 ? UnitActivityKind.Protesting : UnitActivityKind.GoingToProtest, Subject(protest.At));
        }

        if (unit.Refuge is Weather.RefugeState refuge)
        {
            return refuge.Building.IsNone ? new UnitActivity(UnitActivityKind.WaitingForPlace) : new UnitActivity(UnitActivityKind.GoingInside, Subject(refuge.Building));
        }

        if (unit.Hero is { IsStripping: true } hero)
        {
            return new UnitActivity(UnitActivityKind.Stripping, Subject(hero.StrippedSite));
        }

        if (match.Fleet?.Escorts.ContainsKey(unit.Id) == true && unit.Weapon is not { Target.IsLive: true })
        {
            return new UnitActivity(UnitActivityKind.Escorting);
        }

        if (unit.Weapon is { Order: not CombatOrder.Idle } combat)
        {
            return combat.Order switch
            {
                CombatOrder.Attacking => new UnitActivity(
                    UnitActivityKind.Attacking,
                    combat.Target.IsLive ? Subject(combat.Target.Id) : null),
                CombatOrder.Rearming => new UnitActivity(combat.IsMagazineFull ? UnitActivityKind.FetchingSupply : UnitActivityKind.Rearming),
                CombatOrder.WaitingForAmmo => new UnitActivity(UnitActivityKind.WaitingForAmmo),
                CombatOrder.AttackMoving => new UnitActivity(UnitActivityKind.AttackMoving),
                CombatOrder.Charging when combat.Charge is { Target.IsNone: false } charge => new UnitActivity(UnitActivityKind.Attacking, Subject(charge.Target)),
                _ => new UnitActivity(UnitActivityKind.Moving),
            };
        }

        if (unit.Escort is { IsUnderWay: true })
        {
            return new UnitActivity(UnitActivityKind.AttackMoving);
        }

        if (match.Stores?.DepotOfHauler(unit.Id) is { IsNone: false } depot)
        {
            return new UnitActivity(UnitActivityKind.WaitingToHaul, Subject(depot));
        }

        return new UnitActivity(unit.Mover.IsMoving ? UnitActivityKind.Moving : unit.TicksToRest > 0 ? UnitActivityKind.Resting : UnitActivityKind.Idle);
    }
}
