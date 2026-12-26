using System.Numerics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Views;

/// <summary>The air people carry as their Team sees it.</summary>
public static partial class Observer
{
    private static AirView? AirOf(UnitState unit) => unit.Air is not AirState air ? null
        : new AirView(air.PerMille, (int)SimMath.Ceiling(air.SecondsLeft), air.GoesOn, air.Phase, air.Trouble);

    /// <summary>What <paramref name="unit"/> does about its air; null when that is not what it is at.</summary>
    private static UnitActivity? AirActivityOf(Match match, UnitState unit) => unit.Air is not { IsAway: true } air ? null
        : new UnitActivity(air.Phase == AirPhase.Filling ? UnitActivityKind.FillingTank : UnitActivityKind.MovingToAir, DefinitionOf(match, air.Source));

    /// <summary>Where <paramref name="unit"/> goes for air; null when it doesn't.</summary>
    private static RoutePoint? AirPointOf(Match match, UnitState unit, SideId? viewer) =>
        unit.Air is { Phase: AirPhase.GoingBack } air && TryLocate(match, air.Source, viewer, out Vector3 source) ? new RoutePoint(MatchOrderKind.Move, source) : null;
}
