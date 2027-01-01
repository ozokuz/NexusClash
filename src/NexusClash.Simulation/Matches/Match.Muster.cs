using System.Collections.Generic;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Units with another job for a while (<see cref="TemporaryJob"/>): each keeps its entity id and
/// its share of HP both ways. Its Orders and cargo wait for it, and it takes them up again when it goes
/// back; what it was told meanwhile ends there. One killed meanwhile is dead for good.
/// </summary>
public sealed partial class Match
{
    private void Muster(UnitState unit, TemporaryJob job) => Muster(unit, job.To, job.Seconds, RememberWork(unit));

    /// <summary>Makes <paramref name="unit"/> a <paramref name="to"/> for so many <paramref name="seconds"/>, and gives it back <paramref name="work"/> then.</summary>
    private void Muster(UnitState unit, DefinitionId to, float seconds, InterruptedWork work)
    {
        GatheringState? carrier = unit.Gathering is { HasCargo: true } gathering ? gathering : null;
        MusterState muster = new(unit.Definition, seconds, work.Orders, carrier?.CargoType, carrier?.CargoAmount ?? 0, work.RepairHpPerSecond);
        ChangeJob(unit, to);
        if (_stores != null && unit.Weapon is WeaponState weapon && WeaponGoodOf(unit) != null)
        {
            // Its shots come out of a store, like those of any other fighter.
            weapon.Ammo = 0;
        }

        unit.Muster = muster;
        unit.Served = work.Served;
    }

    private void TickMuster(UnitState unit)
    {
        if (unit.Muster is not MusterState muster || !muster.Advance(TickRate.TickSeconds))
        {
            return;
        }

        unit.Muster = null;
        ChangeJob(unit, muster.From);
        if (unit.Gathering is GatheringState gathering && muster.CargoAmount > 0)
        {
            gathering.CargoType = muster.CargoType;
            gathering.CargoAmount = muster.CargoAmount;
        }

        KeepStolen(unit);

        EntityId served = unit.Served;
        unit.Served = EntityId.None;
        TakeUp(unit, new InterruptedWork(muster.Orders, served, muster.RepairHpPerSecond));
    }

    private void ChangeJob(UnitState unit, DefinitionId to)
    {
        ClearOrders(unit);
        unit.Queue.Clear();
        unit.Mover.Stop(this);
        if (_stores != null)
        {
            HandInMagazine(unit, GoodsContext.At(unit.Position));
        }

        unit.Become(Definitions.GetUnit(to));
    }

    /// <summary>What <paramref name="unit"/> is doing now, as an Order it can be given again; null when it is Idle.</summary>
    private QueuedOrder? CurrentOrderOf(UnitState unit)
    {
        if (IsHauler(unit.Id) || !WheelOf(unit.Id).IsNone || IsOnWayToBed(unit) || unit.Air is { IsAway: true } || unit.Battery is { IsCharging: true })
        {
            // Its Depot takes it or another one when it is back. A walk to a wheel, to a bed, for air or to charge is none, and what came before it is remembered apart.
            return null;
        }

        float stopping = Definitions.Rules.MoveStoppingDistance;
        if (unit.Retraining is RetrainState retraining)
        {
            return new QueuedOrder(UnitOrderKind.Retrain, unit.Position, retraining.Building, stopping, retraining.To);
        }

        if (!unit.Crewing.IsNone)
        {
            return new QueuedOrder(UnitOrderKind.Crew, unit.Position, unit.Crewing, stopping);
        }

        if (unit.Stealing is { IsUnderWay: true } theft)
        {
            return theft.Building.IsNone
                ? new QueuedOrder(UnitOrderKind.DeliverCargo, unit.Position, theft.Home, stopping)
                : new QueuedOrder(TryGetPile(theft.Building, out _) ? UnitOrderKind.GatherPile : UnitOrderKind.Steal, unit.Position, theft.Building, stopping);
        }

        if (unit.Builder is { Phase: not BuilderPhase.Idle } builder)
        {
            return new QueuedOrder(UnitOrderKind.Build, unit.Position, builder.ConstructionSite, stopping);
        }

        if (ClearErrandOf(unit.Id) is ClearErrand clear)
        {
            return new QueuedOrder(clear.WithCare ? UnitOrderKind.TakeApart : UnitOrderKind.Clear, unit.Position, clear.Target, stopping) { Area = clear.Area };
        }

        if (DeliveryOf(unit.Id) is { } errand)
        {
            return new QueuedOrder(UnitOrderKind.DeliverToEvent, unit.Position, errand.Event, stopping, errand.Good);
        }

        if (EnvoyErrandOf(unit.Id) is { } envoy)
        {
            return new QueuedOrder(UnitOrderKind.SendEnvoy, unit.Position, envoy.People, stopping, envoy.Good) { Spot = envoy.Amount };
        }

        if (_event is { } open && FetchOf(unit.Id) is { } fetch)
        {
            return new QueuedOrder(UnitOrderKind.FetchFromEvent, unit.Position, open.Id, stopping) { Spot = fetch.Spot };
        }

        if (PostOf(unit.Id) is { } post)
        {
            return new QueuedOrder(UnitOrderKind.AttendEvent, unit.Position, post.Event, stopping) { Spot = post.Spot };
        }

        if (_gladeErrands.Count > 0 && GladeErrandOf(unit.Id) is Glades.GladeErrand glade)
        {
            return OrderOf(glade, unit.Position, stopping);
        }

        if (_burdens.Count > 0 && BurdenOf(unit.Id) is Glades.GladeBurden burden)
        {
            return new QueuedOrder(UnitOrderKind.CarryBurden, unit.Position, burden.Id, stopping) { From = burden.To };
        }

        if (_stores?.AskOf(unit.Id) is CarryAsk ask)
        {
            return new QueuedOrder(UnitOrderKind.Carry, unit.Position, ask.To, stopping, ask.Good) { From = ask.From };
        }

        if (unit.Gathering is { Phase: not GatheringPhase.Idle, Pile.IsNone: false } atPile)
        {
            return new QueuedOrder(UnitOrderKind.GatherPile, atPile.PileGround, atPile.Pile, stopping);
        }

        if (unit.Gathering is { Phase: not GatheringPhase.Idle } gathering)
        {
            return gathering.IsOneTimeDelivery
                ? new QueuedOrder(UnitOrderKind.DeliverCargo, unit.Position, gathering.Station, stopping)
                : new QueuedOrder(
                    UnitOrderKind.AssignWorker, unit.Position, gathering.StationAfterUnload.IsNone ? gathering.Station : gathering.StationAfterUnload, stopping);
        }

        if (unit.Weapon is { Order: CombatOrder.Attacking } weapon)
        {
            return new QueuedOrder(UnitOrderKind.Attack, unit.Position, weapon.Target.Id, stopping);
        }

        return unit.Mover is { IsMoving: true, IsSteppingAside: false }
            ? new QueuedOrder(UnitOrderKind.Move, unit.Mover.Destination, EntityId.None, unit.Mover.StoppingDistance)
            : null;
    }
}
