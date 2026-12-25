using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Conditions and forced movement for whatever in the match gives them: an ability, a Unit or a
/// building. A forced Unit keeps its Orders and takes them up again where it ends.
/// </summary>
public sealed partial class Match
{
    /// <summary>How far apart the way of a leap is looked at, in metres.</summary>
    private const float LeapLookStep = 0.25f;

    /// <summary>Does what <paramref name="effect"/> says to every Unit it works on round <paramref name="middle"/>, in entity-id order.</summary>
    private OrderRejection Affect(UnitState hero, AffectUnits effect, Vector3 middle)
    {
        List<UnitState> affected = [];
        foreach (UnitState unit in _units)
        {
            if (unit.IsAlive && IsAffected(hero, unit, effect, middle))
            {
                affected.Add(unit);
            }
        }

        foreach (UnitState unit in affected)
        {
            AffectOne(unit, effect, hero.Side, middle);
        }

        return affected.Count > 0 ? OrderRejection.None : OrderRejection.NothingToAffect;
    }

    /// <summary>Gives <paramref name="unit"/> the conditions of <paramref name="effect"/> from <paramref name="side"/>, and pushes it away from <paramref name="middle"/>.</summary>
    private static void AffectOne(UnitState unit, AffectUnits effect, SideId side, Vector3 middle)
    {
        GiveConditions(unit, effect.Conditions, side);

        if (effect.PushMetres > 0f)
        {
            PushAway(unit, middle, effect.PushMetres, effect.PushSpeed);
        }
    }

    private static void GiveConditions(UnitState unit, ValueList<UnitCondition> conditions, SideId side)
    {
        foreach (UnitCondition condition in conditions)
        {
            unit.Conditions.Give(condition, side);
        }
    }

    private bool IsAffected(UnitState hero, UnitState unit, AffectUnits effect, Vector3 middle)
    {
        if (effect.Affected == AffectedUnits.Self)
        {
            return unit == hero;
        }

        if ((unit == hero && effect.Affected != AffectedUnits.Team) || UnitEdgeDistance(unit, middle) > effect.Radius || (effect.Units.Count > 0 && !effect.Units.Contains(unit.Definition)))
        {
            return false;
        }

        bool isAlly = MatchFormats.AreAllies(Settings.Format, unit.Side, hero.Side);
        return effect.Affected switch
        {
            AffectedUnits.OwnSide => unit.Side == hero.Side,
            AffectedUnits.Team => isAlly,
            _ => !isAlly && IsVisibleTo(hero.Side, unit.Id),
        };
    }

    /// <summary>Pushes <paramref name="unit"/> straight away from <paramref name="from"/>; the way it faces away from when it stands right there.</summary>
    private static void PushAway(UnitState unit, Vector3 from, float metres, float speed)
    {
        if (!unit.CanBeForced)
        {
            return;
        }

        Vector3 away = (unit.Position - from) with { Y = 0f };
        Vector3 heading = SimMath.LengthSquared(away) > 1e-6f
            ? SimMath.Normalize(away)
            : new Vector3(-(float)SimMath.Sin(unit.Yaw), 0f, -(float)SimMath.Cos(unit.Yaw));
        unit.Forced.Push(heading, metres, speed);
    }

    /// <summary>Sends <paramref name="unit"/> to the nearest free ground at <paramref name="point"/> through the air.</summary>
    private OrderRejection Leap(UnitState unit, LeapToPoint leap, Vector3 point)
    {
        if (!IsExplored(unit.Side, point))
        {
            return OrderRejection.TargetNotVisible;
        }

        if (!TrySampleNavMesh(point, 1.5f, out Vector3 ground))
        {
            return OrderRejection.DestinationUnreachable;
        }

        Vector3 to = FreeGroundAt(unit, ground);
        if ((!leap.OverCliffs && LeadsOverCliff(unit.Position, to)) || (!leap.OverBuildings && LeadsOverFootprint(unit.Position, to)))
        {
            return OrderRejection.DestinationUnreachable;
        }

        unit.Forced.Leap(to, leap.Speed);
        return OrderRejection.None;
    }

    /// <summary><paramref name="ground"/>, or when a Unit stands there the nearest place round it that is free and has open ground to it.</summary>
    private Vector3 FreeGroundAt(UnitState unit, Vector3 ground)
    {
        if (IsFreeOfUnits(unit, ground, RadiusOf(unit), [], null) && IsBodyClear(ground, RadiusOf(unit)))
        {
            return ground;
        }

        int steps = Definitions.Rules.StepAsideAngleSteps;
        foreach (float ring in Definitions.Rules.StepAsideRings)
        {
            for (int i = 0; i < steps; i++)
            {
                if (TrySampleNavMesh(ground + (Heading(i, steps) * ring), StepAsideOnNavMesh, out Vector3 place)
                    && Pathfinder.IsStraightWalkable(ground, place) && IsBodyClear(place, RadiusOf(unit))
                    && IsFreeOfUnits(unit, place, RadiusOf(unit), [], null))
                {
                    return place;
                }
            }
        }

        return ground;
    }

    /// <summary>True when no footprint reaches into a circle of <paramref name="radius"/> round <paramref name="point"/>.</summary>
    private bool IsBodyClear(Vector3 point, float radius)
    {
        foreach (NavFootprint footprint in Pathfinder.Footprints.Values)
        {
            if (DistanceToWall(footprint, point) < radius - 0.01f)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>True when the ground on the way jumps by more than a Unit can step.</summary>
    private bool LeadsOverCliff(Vector3 from, Vector3 to)
    {
        float before = GroundHeightAt(from);
        foreach (Vector3 point in PointsOn(from, to))
        {
            float height = GroundHeightAt(point);
            if (SimMath.Abs(height - before) > MapTerrain.MaxStepHeight)
            {
                return true;
            }

            before = height;
        }

        return false;
    }

    /// <summary>True when a building, a Deposit or a Hero standing as a wall is on the way.</summary>
    private bool LeadsOverFootprint(Vector3 from, Vector3 to)
    {
        foreach (Vector3 point in PointsOn(from, to))
        {
            if (!IsBodyClear(point, 0.02f))
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<Vector3> PointsOn(Vector3 from, Vector3 to)
    {
        int steps = SimMath.Max(1, (int)SimMath.Ceiling(UnitMover.FlatDistance(from, to) / LeapLookStep));
        for (int i = 1; i <= steps; i++)
        {
            yield return Vector3.Lerp(from, to, i / (float)steps);
        }
    }

    /// <summary>
    /// The push, drag or leap of <paramref name="unit"/> is over: it finds its way on from where it is, and one that
    /// gathered or unloaded walks back when that is out of reach now. An Order it can't carry out from here ends as it would for any Unit.
    /// </summary>
    internal void EndForcedMove(UnitState unit)
    {
        bool lands = unit.Forced.IsLeap;
        unit.Forced.End();
        unit.Hero?.EndSwing();
        unit.Mover.ResumeMove(this);
        if (lands && unit.Hero != null)
        {
            StrikeWhereItLands(unit);
        }

        unit.RepathCooldown = 0f;
        if (unit.Gathering is not GatheringState job)
        {
            return;
        }

        float reach = InteractionReachOf(unit);
        if (job.Phase == GatheringPhase.Gathering && TryGetLiveDeposit(job.Deposit, out DepositState? deposit)
            && !IsWithinReach(unit, ClosestEdgePoint(deposit.Position, Settings.DepositFootprint, unit.Position), reach))
        {
            job.Phase = GatheringPhase.MovingToDeposit;
        }
        else if (job.Phase == GatheringPhase.Unloading && _buildingsById.TryGetValue(job.Station, out Buildings.BuildingState? station)
            && !IsWithinReach(unit, ClosestEdgePoint(station.Position, station.Footprint, unit.Position), reach))
        {
            job.Phase = GatheringPhase.MovingToStation;
        }
    }
}
