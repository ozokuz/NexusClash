using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Wildlife;

namespace NexusClash.Simulation.Matches;

/// <summary>Animals that carry off what lies outside (<see cref="TakesGoods"/>). Their nest is the Piles that lie there, which anybody fetches as any other.</summary>
public sealed partial class Match
{
    /// <summary>What lies so near to the middle of a nest is in it, in metres.</summary>
    private const float NestRadius = 3f;

    private void TakeGoods(AnimalGroup group, TakesGoods habit)
    {
        int room = habit.MostInNest - TidyNest(group, habit);
        List<OpenGoods>? open = null;
        for (int i = 0; i < group.Animals.Count; i++)
        {
            UnitState animal = GetUnit(group.Animals[i]);
            if (animal.Neutral!.Carried > 0)
            {
                room--;
                continue;
            }

            open ??= FindOpenGoods(group, habit);
            if (room <= 0 || NearestUnguarded(open, animal.Position, habit) is not OpenGoods goal)
            {
                if (animal.Neutral.Goal.Kind != NeutralGoalKind.Retaliate)
                {
                    SendHome(group, i);
                }

                continue;
            }

            float reach = Definitions.GetUnit(animal.Definition).InteractionReach + ArrivalDistance;
            if (UnitMover.FlatDistance(animal.Position, ClosestEdgePoint(goal.Place, goal.Footprint, animal.Position)) <= reach)
            {
                if (TakeOne(goal) is DefinitionId good)
                {
                    room--;
                    _stores?.Note(GoodsFlow.TakenByAnimals, [new GoodAmount(good, 1)]);
                    animal.Neutral.Follow(NeutralGoal.Carry(good, 1, group.Home, habit.NestSeconds), animal.Position);
                    animal.Neutral.Carried = 1;
                }
            }
            else if (animal.Neutral.Goal.Kind != NeutralGoalKind.Stand || UnitMover.FlatDistance(animal.Neutral.Post, ClosestEdgePoint(goal.Place, goal.Footprint, animal.Neutral.Post)) > reach)
            {
                Vector3 edge = ClosestEdgePoint(goal.Place, goal.Footprint, animal.Position);
                animal.Neutral.Follow(NeutralGoal.Stand(TrySampleNavMesh(edge, reach, out Vector3 place) ? place : edge), animal.Position);
            }
        }
    }

    /// <summary>Puts what lies in the nest together, each Good in one Pile that stays while anybody lives there, and counts it.</summary>
    private int TidyNest(AnimalGroup group, TakesGoods habit)
    {
        int held = 0;
        List<GroundPile> nest = _piles.FindAll(pile => pile.Amount > 0 && UnitMover.FlatDistance(pile.Position, group.Home) <= NestRadius);
        for (int i = 0; i < nest.Count; i++)
        {
            held += nest[i].Amount;
            GroundPile first = nest.Find(pile => pile.Good == nest[i].Good)!;
            if (first != nest[i])
            {
                first.Add(nest[i].Amount);
                nest[i].Take(nest[i].Amount);
            }

            first.LastFor(habit.NestSeconds);
        }

        return held;
    }

    /// <summary>Everything that lies outside near enough to the nest and not in it: on the ground, on Carts that stand, at Construction sites and in full Out-trays.</summary>
    private List<OpenGoods> FindOpenGoods(AnimalGroup group, TakesGoods habit)
    {
        List<OpenGoods> open = [];
        foreach (GroundPile pile in _piles)
        {
            float distance = UnitMover.FlatDistance(pile.Position, group.Home);
            if (pile.Amount > 0 && distance > NestRadius && distance <= habit.Radius)
            {
                open.Add(new OpenGoods(pile.Id, pile.Position, Vector2.Zero));
            }
        }

        foreach (CartState cart in _fleet?.Carts ?? [])
        {
            if (cart is { IsAlive: true, Load: not null, CanDrive: false } && UnitMover.FlatDistance(cart.Position, group.Home) <= habit.Radius)
            {
                open.Add(new OpenGoods(cart.Id, cart.Position, Vector2.Zero));
            }
        }

        foreach (BuildingState building in _stores != null ? _buildings : [])
        {
            if (building.IsAlive && building.Side != SideId.Neutral && UnitMover.FlatDistance(building.Position, group.Home) <= habit.Radius && _stores!.OpenAt(building.Id) != null)
            {
                open.Add(new OpenGoods(building.Id, building.Position, building.Footprint));
            }
        }

        return open;
    }

    private OpenGoods? NearestUnguarded(List<OpenGoods> open, Vector3 from, TakesGoods habit)
    {
        OpenGoods? nearest = null;
        float best = float.MaxValue;
        foreach (OpenGoods goods in open)
        {
            float distance = UnitMover.FlatDistance(goods.Place, from);
            if (distance < best && !IsGuarded(goods, habit.GuardRadius))
            {
                nearest = goods;
                best = distance;
            }
        }

        return nearest;
    }

    /// <summary>True with a fighter or a Turret of any Side near.</summary>
    private bool IsGuarded(OpenGoods goods, float radius)
    {
        foreach (UnitState unit in _units)
        {
            if (unit is { IsAlive: true, Weapon: not null } && unit.Side != SideId.Neutral && UnitMover.FlatDistance(unit.Position, ClosestEdgePoint(goods.Place, goods.Footprint, unit.Position)) <= radius)
            {
                return true;
            }
        }

        foreach (BuildingState building in _buildings)
        {
            if (building is { Turret: not null, IsOperational: true } && building.Side != SideId.Neutral && DistanceToEdge(building, goods.Place) <= radius)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Takes one of what lies at <paramref name="goods"/>, and lets its owner know; null when somebody was faster.</summary>
    private DefinitionId? TakeOne(OpenGoods goods)
    {
        if (TryGetPile(goods.Id, out GroundPile? pile))
        {
            if (pile.Amount <= 0)
            {
                return null;
            }

            pile.Take(1);
            return pile.Good;
        }

        if (_fleet?.Find(goods.Id) is CartState cart)
        {
            if (cart.Load is not GoodAmount load)
            {
                return null;
            }

            NoteLostOnTheWay(cart, 1, null);
            _stores?.Shorten(cart.Id, 1);
            cart.SetLoad(load.Good, load.Amount - 1);
            _tickEvents.Add(new GoodsStolen(_tick, cart.Side, cart.Position, cart.Id, load.Good, 1));
            return load.Good;
        }

        if (_buildingsById.TryGetValue(goods.Id, out BuildingState? building) && _stores?.TakeOpen(goods.Id) is DefinitionId good)
        {
            _tickEvents.Add(new GoodsStolen(_tick, building.Side, building.Position, building.Id, good, 1));
            return good;
        }

        return null;
    }

    /// <summary>A Pile, a Cart or a building where something lies open to them.</summary>
    private readonly record struct OpenGoods(EntityId Id, Vector3 Place, Vector2 Footprint);
}
