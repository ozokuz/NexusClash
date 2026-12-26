using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Power;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The fire of a Generator and the cold start. A Generator is an automatic factory whose cycle is a fire: it goes out when no cycle runs any
/// more, for want of fuel, by a pause or because it broke. Workers then turn its wheel, enough of them at once, before it takes fire again.
/// </summary>
public sealed partial class Match
{
    /// <summary>In entity-id order of the Units, each once.</summary>
    private readonly List<WheelJob> _wheelJobs = [];

    /// <summary>The Generator whose wheel <paramref name="unit"/> turns or goes to; none without such an Order.</summary>
    internal EntityId WheelOf(EntityId unit)
    {
        foreach (WheelJob job in _wheelJobs)
        {
            if (job.Unit == unit)
            {
                return job.Generator;
            }
        }

        return EntityId.None;
    }

    /// <summary>How many Workers turn the wheel of <paramref name="generator"/>, or are on their way there too.</summary>
    internal int CountAtWheel(BuildingState generator, bool withComing)
    {
        int count = 0;
        foreach (WheelJob job in _wheelJobs)
        {
            if (job.Generator == generator.Id && _unitsById.TryGetValue(job.Unit, out UnitState? unit) && unit.IsAlive
                && (withComing || (unit.CanWork && IsAtBuilding(unit, generator))))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    /// One tick of a cold <paramref name="generator"/>: the wheel turns while enough Workers are at it and there is fuel for when it runs. When
    /// nobody is left it stops, and the next ones begin again. False while it still doesn't run.
    /// </summary>
    private bool TryColdStart(PowerRecord power, BuildingState generator, AutomaticFactoryState cycle, FactoryRecipeRecord recipe)
    {
        PowerState state = generator.Power;
        GoodsContext at = new(generator.Id, generator.Position) { Reach = GoodsReach.InTray };
        bool hasFuel = cycle.IsProducing || Goods.CanAfford(generator.Side, at, recipe.Inputs);
        int workers = CountAtWheel(generator, withComing: false);
        state.WheelTicks = workers == 0 ? 0 : workers >= power.WheelWorkers && hasFuel ? state.WheelTicks + 1 : state.WheelTicks;
        if (state.WheelTicks >= power.WheelSeconds * TickRate.TicksPerSecond)
        {
            state.EndColdStart();
            LeaveWheel(generator.Id);
            return true;
        }

        cycle.SetBlock(hasFuel ? ProductionBlock.FireOut : ProductionBlock.MissingGoods, hasFuel ? default : MissingGoods(generator.Side, at, recipe.Inputs, cycle.Missing));
        return false;
    }

    private void LeaveWheel(EntityId generator)
    {
        foreach (WheelJob job in _wheelJobs.FindAll(job => job.Generator == generator))
        {
            LeaveWheel(_unitsById[job.Unit]);
        }
    }

    /// <summary><paramref name="unit"/> has no wheel to turn any more. If it hauled or pulled a Cart before, it goes back to that: the HQ or Depot is often too far away to take it again.</summary>
    private void LeaveWheel(UnitState unit)
    {
        EntityId served = _wheelJobs.Find(job => job.Unit == unit.Id).Served;
        DropWheelJob(unit.Id);
        unit.Mover.Stop(this);
        Serve(unit, served);
    }

    private void DropWheelJob(EntityId unit)
    {
        if (_wheelJobs.Count > 0)
        {
            _wheelJobs.RemoveAll(job => job.Unit == unit);
        }
    }

    /// <summary>One tick of a Worker with a wheel to turn: it walks there and stays until the Generator runs. Turning is <see cref="TryColdStart"/>'s.</summary>
    private void TickWheelWork(UnitState unit)
    {
        if (_wheelJobs.Count == 0 || WheelOf(unit.Id) is not { IsNone: false } id)
        {
            return;
        }

        if (!_buildingsById.TryGetValue(id, out BuildingState? generator) || !generator.IsOperational || !generator.Power.IsCold)
        {
            LeaveWheel(unit);
        }
        else if (IsAtBuilding(unit, generator))
        {
            unit.Mover.Stop(this);
        }
        else if (!TryKeepWalkingTo(unit, generator))
        {
            LeaveWheel(unit);
        }
    }

    private OrderOutcome SubmitStartGenerator(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        BuildingState? generator = null;
        if (rejection == OrderRejection.None)
        {
            rejection = ValidateOwnBuilding(issuer, order.Target, out generator);
        }

        if (generator != null && rejection == OrderRejection.None)
        {
            rejection = !IsGenerator(generator) || !generator.Power.IsCold ? OrderRejection.NeedsNoColdStart
                : !generator.IsOperational ? OrderRejection.NotOperational
                : OrderRejection.None;
        }

        if (generator == null || rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        UnitTally tally = new(tag, order.Kind);
        RefuseWalls(units, tally);
        foreach (UnitState unit in units)
        {
            tally.Add(SendToWheel(unit, generator));
        }

        return tally.Outcome();
    }

    private OrderRejection SendToWheel(UnitState unit, BuildingState generator)
    {
        if (unit.Builder == null)
        {
            return OrderRejection.CannotBuild;
        }

        if (!TryPlanWalkTo(unit, generator, out System.Numerics.Vector3 point, out System.Numerics.Vector3[]? path))
        {
            return OrderRejection.TargetUnreachable;
        }

        EntityId served = ServedBy(unit);
        ClearOrders(unit);
        unit.Queue.Clear();
        unit.RepathCooldown = 0f;
        WalkPlanned(unit, point, path);
        WheelJob job = new(unit.Id, generator.Id, served);
        int before = _wheelJobs.FindIndex(other => other.Unit.CompareTo(unit.Id) > 0);
        _wheelJobs.Insert(before < 0 ? _wheelJobs.Count : before, job);
        return OrderRejection.None;
    }

    private OrderOutcome SubmitSetCircuit(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out BuildingState? building);
        if (building != null && rejection == OrderRejection.None)
        {
            rejection = Mode.Power == null || PowerUseOf(building).Amount == 0 ? OrderRejection.UsesNoPower
                : order.Value is < (int)PowerCircuit.Vital or > (int)PowerCircuit.Rest ? OrderRejection.InvalidOrder
                : building.Power.Circuit == (PowerCircuit)order.Value ? OrderRejection.AlreadySet
                : OrderRejection.None;
        }

        if (building != null && rejection == OrderRejection.None)
        {
            building.Power.Circuit = (PowerCircuit)order.Value;
        }

        return OrderOutcome.Of(tag, order.Kind, rejection);
    }
}
