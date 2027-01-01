using System.Collections.Generic;
using System.Collections.Immutable;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;
using NexusClash.Simulation.Wildlife;

namespace NexusClash.Simulation.Matches;

/// <summary>Herds that walk the same round once in every Weather cycle (<see cref="WalksRound"/>).</summary>
public sealed partial class Match
{
    /// <summary>How near its first animal has to come to a corner for the herd to go on.</summary>
    private const float HerdTurnsWithin = 3f;

    /// <summary>How far to both sides of its way, and how far ahead, a herd minds what stands there.</summary>
    private const float HerdHalfWidth = 1f;
    private const float HerdLooksAhead = 5f;

    /// <summary>A corner that takes a herd so many times longer than it should, and a while on top, is passed over.</summary>
    private const float HerdPatience = 3f;

    /// <summary>How far out a herd looks for the next place on its round, as shares of the way to the edge of the Map, the best first.</summary>
    private static readonly ImmutableArray<float> _roundShares = [0.7f, 0.55f, 0.85f, 0.4f, 0.25f];

    private void WalkRound(AnimalGroup group, WalksRound habit)
    {
        if (group.IsAtRest)
        {
            bool isTime = _weather is WeatherState weather ? weather.Phase == WeatherPhase.Calm && weather.Number != group.Round : _tick >= group.LooksAgain;
            if (!isTime)
            {
                return;
            }

            group.Round = _weather?.Number ?? 0;
            if (group.Route.Count == 0 || !CanKnockDown(group, habit))
            {
                // Those that walk round what was built look for the best way each time; the others know theirs.
                PlanRound(group, habit);
            }

            group.Step = 0;
            GoToCorner(group);
            return;
        }

        UnitState first = GetUnit(group.Animals[0]);
        Vector3 corner = group.Route[group.Step];
        if (CanKnockDown(group, habit) && FindInWay(first.Position, corner, habit.MostHpInWay) is BuildingState building)
        {
            // Each fights from where it is, and goes on once nothing stands there.
            foreach (EntityId id in group.Animals)
            {
                UnitState animal = GetUnit(id);
                if (animal.Weapon is { Target.IsLive: false })
                {
                    animal.Neutral!.Follow(NeutralGoal.Retaliate(habit.Reach, animal.Position), animal.Position);
                    animal.Neutral.Attacker = building.Id;
                }
            }

            group.IsHeldUp = true;
        }
        else if (group.IsHeldUp)
        {
            group.IsHeldUp = false;
            GoToCorner(group);
        }
        else if (UnitMover.FlatDistance(first.Position, corner) <= HerdTurnsWithin || _tick >= group.LooksAgain)
        {
            group.Step++;
            GoToCorner(group);
        }
    }

    private bool CanKnockDown(AnimalGroup group, WalksRound habit) => habit.MostHpInWay > 0 && Definitions.GetUnit(Environment.Wildlife[group.Kind].Unit).Weapon != null;

    private void GoToCorner(AnimalGroup group)
    {
        UnitState first = GetUnit(group.Animals[0]);
        Vector3 next = group.IsAtRest ? group.Home : group.Route[group.Step];
        float seconds = UnitMover.FlatDistance(first.Position, next) / SimMath.Max(0.1f, Definitions.GetUnit(first.Definition).Speed);
        group.LooksAgain = _tick + (long)(((seconds * HerdPatience) + SearchSeconds) * TickRate.TicksPerSecond);
        SendHome(group);
    }

    /// <summary>The nearest building ahead on the straight way from <paramref name="from"/> to <paramref name="to"/> that a herd knocks down: never an HQ.</summary>
    private BuildingState? FindInWay(Vector3 from, Vector3 to, int mostHp)
    {
        float whole = UnitMover.FlatDistance(from, to);
        Vector3 ahead = whole > HerdLooksAhead ? Vector3.Lerp(from, to, HerdLooksAhead / whole) : to;
        BuildingState? nearest = null;
        float best = float.MaxValue;
        foreach (BuildingState building in _buildings)
        {
            float distance = UnitMover.FlatDistance(building.Position, from);
            if (distance >= best || distance > HerdLooksAhead + building.Footprint.X + building.Footprint.Y || !building.IsAlive || !building.IsSolid
                || building.Side == SideId.Neutral || building.MaxHp > mostHp || IsHq(building))
            {
                continue;
            }

            for (int i = 0; i <= 10; i++)
            {
                if (DistanceToEdge(building, Vector3.Lerp(from, ahead, i * 0.1f)) <= HerdHalfWidth)
                {
                    nearest = building;
                    best = distance;
                    break;
                }
            }
        }

        return nearest;
    }

    /// <summary>One of the herd was killed at <paramref name="place"/>: it goes home, and never comes there again.</summary>
    private static void Shun(AnimalGroup group, WalksRound habit, Vector3 place)
    {
        if (!group.Shunned.Exists(known => UnitMover.FlatDistance(known, place) < habit.ShunRadius * 0.5f))
        {
            group.Shunned.Add(place);
            group.Route.Clear();
            group.Step = 0;
        }
    }

    /// <summary>
    /// Plans a round over the Map from home and back: from one place on a ring to the next, clear of every HQ and of where they were killed. Where there is no
    /// such way it leaves a place out, and when none leads home it comes back as it went.
    /// </summary>
    private void PlanRound(AnimalGroup group, WalksRound habit)
    {
        float clearOfHq = Environment.Wildlife[group.Kind].ClearOfHq;
        double start = SimMath.Atan2(group.Home.X, group.Home.Z);
        if (!IsClearForHerd(group, habit, group.Home, group.Home, 0f))
        {
            for (int i = 0; i < habit.Stops; i++)
            {
                if (WayToStop(group, habit, GetUnit(group.Animals[0]).Position, start + (2 * SimMath.Pi * i / habit.Stops), clearOfHq, mustKeepClear: false) is [.., Vector3 home])
                {
                    group.Home = home;
                    start = SimMath.Atan2(home.X, home.Z);
                    break;
                }
            }
        }

        group.Route.Clear();
        Vector3 at = group.Home;
        for (int i = 1; i < habit.Stops; i++)
        {
            if (WayToStop(group, habit, at, start + (2 * SimMath.Pi * i / habit.Stops), clearOfHq, mustKeepClear: true) is IReadOnlyList<Vector3> way)
            {
                group.Route.AddRange(way);
                at = way[^1];
            }
        }

        if (group.Route.Count == 0)
        {
            return;
        }

        if (ClearWay(group, habit, at, group.Home, clearOfHq, mustKeepClear: true) is IReadOnlyList<Vector3> back)
        {
            group.Route.AddRange(back);
            return;
        }

        for (int i = group.Route.Count - 2; i >= 0; i--)
        {
            group.Route.Add(group.Route[i]);
        }

        group.Route.Add(group.Home);
    }

    private IReadOnlyList<Vector3>? WayToStop(AnimalGroup group, WalksRound habit, Vector3 from, double angle, float clearOfHq, bool mustKeepClear)
    {
        Vector2 half = (Map?.Size ?? Settings.MapSize) * 0.5f;
        foreach (float share in _roundShares)
        {
            Vector3 spot = Direction(angle) * new Vector3(half.X * share, 0f, half.Y * share);
            if (TrySampleNavMesh(spot with { Y = GroundHeightAt(spot) }, HerdLooksAhead, out Vector3 place) && IsClearForHerd(group, habit, place, place, clearOfHq)
                && ClearWay(group, habit, from, place, clearOfHq, mustKeepClear) is IReadOnlyList<Vector3> way)
            {
                return way;
            }
        }

        return null;
    }

    /// <summary>The corners of the way from <paramref name="from"/> to <paramref name="to"/>, without the first; null when there is none that the herd would take.</summary>
    private IReadOnlyList<Vector3>? ClearWay(AnimalGroup group, WalksRound habit, Vector3 from, Vector3 to, float clearOfHq, bool mustKeepClear)
    {
        NavPath path = Pathfinder.FindPath(from, to);
        if (!path.IsComplete || path.Corners.Count < 2)
        {
            return null;
        }

        List<Vector3> way = [];
        for (int i = 1; i < path.Corners.Count; i++)
        {
            if (mustKeepClear && !IsClearForHerd(group, habit, path.Corners[i - 1], path.Corners[i], clearOfHq))
            {
                return null;
            }

            way.Add(path.Corners[i]);
        }

        return way;
    }

    /// <summary>True when nothing of the straight way from <paramref name="from"/> to <paramref name="to"/> is too near to an HQ or to where one of them was killed.</summary>
    private bool IsClearForHerd(AnimalGroup group, WalksRound habit, Vector3 from, Vector3 to, float clearOfHq)
    {
        foreach (Vector3 shunned in group.Shunned)
        {
            if (DistanceToWay(shunned, from, to) < habit.ShunRadius)
            {
                return false;
            }
        }

        foreach (BuildingState building in _buildings)
        {
            if (clearOfHq > 0f && IsHq(building) && DistanceToWay(building.Position, from, to) < clearOfHq)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>How far <paramref name="place"/> lies from the straight way between two others, across the ground.</summary>
    private static float DistanceToWay(Vector3 place, Vector3 from, Vector3 to)
    {
        var along = new Vector2(to.X - from.X, to.Z - from.Z);
        var away = new Vector2(place.X - from.X, place.Z - from.Z);
        float length = Vector2.Dot(along, along);
        float share = length > 0f ? SimMath.Clamp(Vector2.Dot(away, along) / length, 0f, 1f) : 0f;
        return SimMath.Length(away - (along * share));
    }
}
