using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Heroes that fly: over everything to a point (<see cref="FlyToPoint"/>), which is a leap nothing can hurt it in, or out of the
/// match to a Deposit and back (<see cref="FetchFromDeposit"/>). One that is away counts as inside that Deposit: it is among
/// <see cref="UnitsInside"/>, so nobody sees, targets or orders it, and its Side still has its Hero.
/// </summary>
public sealed partial class Match
{
    /// <summary>How far round the place it left a Hero looks for ground at the most when it comes back, in metres; it starts at the least and doubles.</summary>
    private const float MostReturnDistance = 16f;
    private const float LeastReturnDistance = 0.5f;

    private OrderRejection FlyTo(UnitState unit, FlyToPoint flight, Vector3 point)
    {
        if (!Fog.IsVisible(unit.Side, point))
        {
            return OrderRejection.TargetNotVisible;
        }

        OrderRejection rejection = Leap(unit, new LeapToPoint(flight.Speed, OverCliffs: true, OverBuildings: true), point);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        // Half a tick more than the flight takes, so float drift doesn't end it in the air.
        float ticks = (float)SimMath.Ceiling(UnitMover.FlatDistance(unit.Position, unit.Forced.Way) / (flight.Speed * TickRate.TickSeconds)) + 0.5f;
        unit.Conditions.Give(new UnitCondition(UnitConditionKind.DamageTaken, ticks * TickRate.TickSeconds, Strength: 0f), unit.Side);
        return OrderRejection.None;
    }

    private void StrikeWhereItLands(UnitState unit)
    {
        if (HeroRecordOf(unit).EffectOf<FlyToPoint>() is FlyToPoint flight)
        {
            BlowUp(unit.Side, unit.Id, unit.Position, unit.Position, flight.BlastRadius, flight.Damage);
        }
    }

    private OrderRejection FlyOffTo(UnitState unit, FetchFromDeposit fetch, DepositState deposit)
    {
        ClearOrders(unit);
        unit.Queue.Clear();
        unit.Forced.End();
        unit.Mover.Stop(this);
        unit.Hero!.Load(deposit.Good, Extract(deposit, fetch.Amount));
        unit.Hero.FlyOff(fetch.AwaySeconds);

        // It keeps the place it left as its own: that is where it comes back.
        unit.Inside = deposit.Id;
        _units.Remove(unit);
        _unitsById.Remove(unit.Id);
        InsertById(_unitsInside, unit);
        return OrderRejection.None;
    }

    /// <summary>The live Hero of <paramref name="side"/> while it is away at a Deposit; null otherwise.</summary>
    private UnitState? HeroAwayOf(SideId side) => LivingUnitOf(HeroOf(side)) is { IsAlive: true, Hero.IsAway: true } unit ? unit : null;

    /// <summary>One tick of a Hero that is away: its cooldowns and conditions run on, and once its time is up it lands with what it fetched.</summary>
    private void TickHeroAway(SideId side)
    {
        if (HeroAwayOf(side) is not { Hero: HeroState hero } unit)
        {
            return;
        }

        hero.Tick(TickRate.TickSeconds);
        unit.Conditions.Tick(TickRate.TickSeconds);
        if (!hero.AdvanceAway(TickRate.TickSeconds))
        {
            return;
        }

        DepositState from = GetDeposit(unit.Inside);
        _unitsInside.Remove(unit);
        unit.Inside = EntityId.None;
        unit.Position = GroundToReturnTo(unit);
        unit.Mover.ResetPriority(this);
        InsertById(_units, unit);
        _unitsById.Add(unit.Id, unit);
        if (hero.CargoType is DefinitionId good)
        {
            GoodsContext at = GoodsContext.At(unit.Position);
            if (HeroRecordOf(unit).EffectOf<FetchFromDeposit>() is { IsFair: true })
            {
                Deliver(side, at, [new GoodAmount(good, hero.CargoAmount)], FreightFrom(side, from));
            }
            else
            {
                Goods.Deposit(side, at, good, hero.CargoAmount);
            }

            hero.Unload();
        }
    }

    /// <summary>Where <paramref name="unit"/> left, or the nearest free ground when something stands there now.</summary>
    private Vector3 GroundToReturnTo(UnitState unit)
    {
        Vector3 left = unit.Position;
        for (float ring = LeastReturnDistance; ring <= MostReturnDistance; ring *= 2f)
        {
            if (TrySampleNavMesh(left, ring, out Vector3 ground))
            {
                Vector3 free = FreeGroundAt(unit, UnitMover.FlatDistance(ground, left) < 0.01f ? left : ground);
                return free with { Y = GroundHeightAt(free) };
            }
        }

        return left;
    }
}
