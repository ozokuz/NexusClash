using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Cranking (<see cref="CrankRecord"/>): its player turns a building's Crank on and off with an Order. On, it
/// works faster, doesn't heal and wears down; one that reaches 0 HP while Cranked, whatever took the last of
/// it, explodes at the end of that tick's Side phase. Explosions go off in the order the buildings fell, and
/// one may set off the next. Its owner taking it down, or being Defeated, turns the Crank off first.
/// </summary>
public sealed partial class Match
{
    // Filled and emptied within one Side phase, so not part of the walked state.
    private readonly Queue<BuildingState> _explosions = new();

    private OrderOutcome SubmitSetCranked(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out BuildingState? building);
        if (rejection == OrderRejection.None && building != null)
        {
            rejection = SetCranked(building, order.Value != 0);
        }

        return rejection == OrderRejection.None
            ? new OrderOutcome(tag, order.Kind, OrderRejection.None, Accepted: 1)
            : OrderOutcome.Refuse(tag, order.Kind, rejection);
    }

    private OrderRejection SetCranked(BuildingState building, bool cranked)
    {
        if (CrankOf(building) == null)
        {
            return OrderRejection.CannotCrank;
        }

        if (!building.IsOperational)
        {
            return OrderRejection.NotOperational;
        }

        if (building.IsCranked == cranked)
        {
            return OrderRejection.AlreadySet;
        }

        building.SetCranked(cranked);
        return OrderRejection.None;
    }

    private CrankRecord? CrankOf(BuildingState building) => Definitions.GetBuilding(building.Definition).Crank;

    /// <summary>How fast its Crank makes <paramref name="building"/> work, as a share of its rate without; 1 while it is off.</summary>
    private float CrankFactorOf(BuildingState building) => building.RunsCranked ? CrankOf(building)?.WorkFactor ?? 1f : 1f;

    /// <summary>Wears a Cranked building down by one tick. That is no attack: it neither opens the under-attack window nor shows as a hit.</summary>
    private void WearDown(BuildingState building)
    {
        if (building.IsCranked && !building.Conditions.IsKicked && CrankOf(building) is CrankRecord crank)
        {
            int lost = building.AdvanceCrank(crank.HpShareLostPerSecond * TickRate.TickSeconds);
            if (lost > 0)
            {
                DamageBuilding(building.Id, lost, isAttack: false);
            }
        }
    }

    /// <summary>Cranks every building of the Hero's Side near it that can be, for free and for a while.</summary>
    private OrderRejection KickCranksNear(UnitState hero, KickCranks kick)
    {
        bool any = false;
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == hero.Side && building.IsOperational && CrankOf(building) != null && DistanceToEdge(building, hero.Position) <= kick.Radius)
            {
                building.Conditions.Kick(kick.Seconds);
                any = true;
            }
        }

        return any ? OrderRejection.None : OrderRejection.NothingToAffect;
    }

    private void ResolveExplosions()
    {
        while (_explosions.TryDequeue(out BuildingState? building))
        {
            if (CrankOf(building) is CrankRecord crank)
            {
                Explode(building, crank);
            }
        }
    }

    private void Explode(BuildingState exploding, CrankRecord crank)
    {
        List<EntityId> hit = [];
        foreach (UnitState unit in _units)
        {
            if (unit.IsAlive && DistanceToEdge(exploding, unit.Position) - unit.CollisionRadius <= crank.BlastRadius)
            {
                hit.Add(unit.Id);
            }
        }

        foreach (BuildingState building in _buildings)
        {
            if (building.IsAlive && DistanceBetweenEdges(exploding, building) <= crank.BlastRadius)
            {
                hit.Add(building.Id);
            }
        }

        _tickEvents.Add(new BuildingExploded(_tick, exploding.Side, exploding.Position, exploding.Id));
        foreach (EntityId target in hit)
        {
            DealDamage(target, crank.BlastDamage, exploding.Id, exploding.Side);
        }
    }

    private static float DistanceBetweenEdges(BuildingState a, BuildingState b)
    {
        float x = SimMath.Max(0f, SimMath.Abs(a.Position.X - b.Position.X) - ((a.Footprint.X + b.Footprint.X) * 0.5f));
        float z = SimMath.Max(0f, SimMath.Abs(a.Position.Z - b.Position.Z) - ((a.Footprint.Y + b.Footprint.Y) * 0.5f));
        return SimMath.Sqrt((x * x) + (z * z));
    }
}
