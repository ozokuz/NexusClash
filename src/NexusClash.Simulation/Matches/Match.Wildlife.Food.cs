using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Wildlife;

namespace NexusClash.Simulation.Matches;

/// <summary>Animals that live at their food and defend it (<see cref="DefendsFood"/>).</summary>
public sealed partial class Match
{
    /// <summary>How near to the home of <paramref name="group"/> nobody can work in peace, in metres; null for animals that let others work.</summary>
    internal float? GuardRadiusOf(AnimalGroup group) =>
        group.Members.Count > 0 && Environment.Wildlife[group.Kind] is { Habit: DefendsFood habit } animal && Definitions.GetUnit(animal.Unit).Weapon != null ? habit.Radius : null;

    private void DefendFood(AnimalGroup group, DefendsFood habit)
    {
        GroundPile? bait = NearestBait(group, habit);
        if (bait != null && UnitMover.FlatDistance(group.Home, bait.Position) > ArrivalDistance)
        {
            group.Food = EntityId.None;
            group.Home = bait.Position;
            SendHome(group);
        }
        else if (bait == null && !(_deposits.TryGet(group.Food, out DepositState? food) && !food.IsDepleted) && _tick >= group.LooksAgain)
        {
            // What it ate last lay where somebody wanted it to be: then an HQ near it is no reason to go elsewhere.
            LiveAtFood(group, habit, group.Home, group.Food.IsNone ? 0f : Environment.Wildlife[group.Kind].ClearOfHq);
            SendHome(group);
        }

        EatFood(group, habit, bait);
        EntityId foe = FoeOf(group);
        if (foe.IsNone)
        {
            foe = NearestAtWork(group, habit);
        }

        if (!foe.IsNone)
        {
            SetOn(group, foe);
        }
    }

    /// <summary>Makes the nearest Deposit it can eat from its home, at least <paramref name="clearOfHq"/> metres from every HQ; it stays where it is without one.</summary>
    private void LiveAtFood(AnimalGroup group, DefendsFood habit, Vector3 from, float clearOfHq)
    {
        DepositState? nearest = null;
        float best = float.MaxValue;
        foreach (DepositState deposit in _deposits)
        {
            float distance = UnitMover.FlatDistance(deposit.Position, from);
            if (distance < best && deposit.PlaceGood is DefinitionId good && habit.Foods.Contains(good) && !deposit.IsDepleted && !deposit.IsYoung && IsClearOfHqs(deposit.Position, clearOfHq))
            {
                nearest = deposit;
                best = distance;
            }
        }

        group.LooksAgain = _tick + (SearchSeconds * TickRate.TicksPerSecond);
        if (nearest != null)
        {
            group.Food = nearest.Id;
            group.Home = nearest.Position;
        }
    }

    private bool IsClearOfHqs(Vector3 place, float metres)
    {
        foreach (Buildings.BuildingState building in _buildings)
        {
            if (metres > 0f && IsHq(building) && UnitMover.FlatDistance(building.Position, place) < metres)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The nearest food on the ground that it smells from where it lives.</summary>
    private GroundPile? NearestBait(AnimalGroup group, DefendsFood habit)
    {
        GroundPile? nearest = null;
        float best = habit.Smells;
        foreach (GroundPile pile in _piles)
        {
            float distance = UnitMover.FlatDistance(pile.Position, group.Home);
            if (distance < best && habit.Foods.Contains(pile.Good))
            {
                nearest = pile;
                best = distance;
            }
        }

        return nearest;
    }

    private void EatFood(AnimalGroup group, DefendsFood habit, GroundPile? bait)
    {
        if (_tick < group.NextBite || !group.Animals.Exists(id => UnitMover.FlatDistance(GetUnit(id).Position, group.Home) <= habit.Radius))
        {
            return;
        }

        group.NextBite = _tick + (long)(habit.EatSeconds * TickRate.TicksPerSecond);
        if (bait != null)
        {
            bait.Take(1);
            _stores?.Note(GoodsFlow.LostOnGround, [new GoodAmount(bait.Good, 1)]);
        }
        else if (_deposits.TryGet(group.Food, out DepositState? food) && food.RemainingYield > food.MaxYield * habit.LeavesShare)
        {
            Extract(food, 1);
        }
    }

    /// <summary>The nearest of those who gather or build at its food; none when nobody does.</summary>
    private EntityId NearestAtWork(AnimalGroup group, DefendsFood habit)
    {
        Vector2 footprint = _deposits.TryGet(group.Food, out DepositState? food) ? food.Footprint : Vector2.Zero;
        EntityId nearest = EntityId.None;
        float best = habit.Radius;
        foreach (UnitState unit in _units)
        {
            if (unit.Side == SideId.Neutral || !unit.CanBeHit || !IsAtWorkOutside(unit))
            {
                continue;
            }

            float distance = UnitMover.FlatDistance(unit.Position, ClosestEdgePoint(group.Home, footprint, unit.Position));
            if (distance < best)
            {
                nearest = unit.Id;
                best = distance;
            }
        }

        return nearest;
    }

    /// <summary>True for somebody who gathers or builds, and not only passes by.</summary>
    private static bool IsAtWorkOutside(UnitState unit) => unit.Gathering is { Phase: GatheringPhase.Gathering } || unit.Builder is { Phase: BuilderPhase.Building };
}
