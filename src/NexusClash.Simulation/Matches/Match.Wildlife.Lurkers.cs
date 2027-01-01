using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;
using NexusClash.Simulation.Wildlife;

namespace NexusClash.Simulation.Matches;

/// <summary>Animals that wait for who passes alone (<see cref="WaitsForLone"/>), and what every kind may do before a Storm (<see cref="AnimalSignRecord"/>).</summary>
public sealed partial class Match
{
    /// <summary>How many places an animal tries before it stays where it is.</summary>
    private const int LairTries = 12;

    /// <summary>How far apart the places are that it looks at for a refuge, in metres, and in how many directions.</summary>
    private const float RefugeStep = 2f;
    private const int RefugeDirections = 12;

    private void WaitForLone(AnimalGroup group, WaitsForLone habit)
    {
        if (IsStormOn && habit.MovesWithin > 0f && group.Round != _weather!.Number)
        {
            group.Round = _weather.Number;
            FindLair(group, habit);
        }

        foreach (EntityId id in group.Animals)
        {
            UnitState animal = GetUnit(id);
            if (animal.Weapon is not WeaponState weapon)
            {
                continue;
            }

            // It lets go of somebody who has company by now, unless they came for it.
            if (weapon.Target.IsLive && _unitsById.TryGetValue(weapon.Target.Id, out UnitState? held) && !IsPrey(held, habit) && held.Weapon?.Target.Id != id)
            {
                weapon.ClearOrder();
                animal.Mover.Stop(this);
            }
        }

        UnitState? prey = null;
        float best = habit.Radius;
        foreach (UnitState unit in _units)
        {
            float distance = UnitMover.FlatDistance(unit.Position, group.Home);
            if (unit.Side != SideId.Neutral && distance < best && unit.CanBeHit && IsPrey(unit, habit))
            {
                prey = unit;
                best = distance;
            }
        }

        if (prey != null)
        {
            SetOn(group, prey.Id);
        }
    }

    /// <summary>True for somebody with nobody of their Team beside them and nothing that keeps the animal off.</summary>
    private bool IsPrey(UnitState unit, WaitsForLone habit)
    {
        if (IsCovered(habit.KeptOffBy, unit.Position, unit.Side))
        {
            return false;
        }

        foreach (UnitState other in _units)
        {
            if (other.Id != unit.Id && other.IsAlive && other.Side != SideId.Neutral && AreAllies(other.Side, unit.Side) && UnitMover.FlatDistance(other.Position, unit.Position) <= habit.TogetherRadius)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Its next place to wait, somewhere near the last. Nobody can know which: it comes from the Event seed.</summary>
    private void FindLair(AnimalGroup group, WaitsForLone habit)
    {
        var random = MatchRandom.ForAnimals(Settings.EventSeed, (group.Round * LairTries) + _animalGroups.IndexOf(group) + 1);
        for (int i = 0; i < LairTries; i++)
        {
            Vector3 spot = group.Home + (Direction(random.NextDouble() * 2 * SimMath.Pi) * (float)(SimMath.Sqrt(random.NextDouble()) * habit.MovesWithin));
            if (IsClearOfHqs(spot, Environment.Wildlife[group.Kind].ClearOfHq) && TrySampleNavMesh(spot, AnimalSpacing, out Vector3 lair) && Pathfinder.FindPath(group.Home, lair).IsComplete)
            {
                group.Home = lair;
                SendHome(group);
                return;
            }
        }
    }

    /// <summary>Has a group that knows when a Storm comes go where it will be safe, a while before the Omen, and back afterwards. True while it is there.</summary>
    private bool HideFromStorm(AnimalGroup group)
    {
        if (Environment.Wildlife[group.Kind].Sign is not AnimalSignRecord sign || _weather is not WeatherState weather)
        {
            return false;
        }

        bool knows = weather.Phase != WeatherPhase.Calm || weather.TicksLeft <= sign.Seconds * TickRate.TicksPerSecond;
        if (knows == (group.Refuge != null))
        {
            return knows;
        }

        group.Refuge = knows ? FindAnimalRefuge(group.Home, sign.Within) ?? group.Home : null;
        group.Step = group.Route.Count;
        SendHome(group);
        return knows;
    }

    /// <summary>The nearest place the coming Storm won't reach, or else one beside what still grows or stands there; null without either.</summary>
    private Vector3? FindAnimalRefuge(Vector3 from, float within)
    {
        for (float away = 0f; away <= within; away += RefugeStep)
        {
            for (int i = 0; i < (away > 0f ? RefugeDirections : 1); i++)
            {
                Vector3 spot = from + (Direction(i * 2 * SimMath.Pi / RefugeDirections) * away);
                if (TrySampleNavMesh(spot, RefugeStep * 0.5f, out Vector3 place) && IsCoveredFromStorm(place))
                {
                    return place;
                }
            }
        }

        DepositState? nearest = null;
        float best = within;
        foreach (DepositState piece in _deposits.Near(from, within))
        {
            float distance = UnitMover.FlatDistance(piece.Position, from);
            if (piece.Fill != null && !piece.IsDepleted && distance < best)
            {
                nearest = piece;
                best = distance;
            }
        }

        return nearest != null && TrySampleNavMesh(ClosestEdgePoint(nearest.Position, nearest.Footprint, from), AnimalSpacing, out Vector3 beside) ? beside : null;
    }

    private bool IsCoveredFromStorm(Vector3 place)
    {
        bool isCovered = false;
        foreach (HazardRecord hazard in StormNow.Hazards)
        {
            if (hazard.CoveredBy != null)
            {
                isCovered = true;
                if (_cover?.IsCovered(hazard.CoveredBy.Value, place, TeamId.Neutral) != true)
                {
                    return false;
                }
            }
        }

        return isCovered;
    }
}
