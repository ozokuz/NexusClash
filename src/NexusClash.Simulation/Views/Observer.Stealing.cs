using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Views;

/// <summary>What the Team of a Unit that steals knows of its Order.</summary>
public static partial class Observer
{
    /// <summary>What a Unit has in its hands, or took from an enemy.</summary>
    private static GoodAmount? LoadOf(UnitState unit) =>
        unit.Gathering is { HasCargo: true, CargoType: DefinitionId carried } hands ? new GoodAmount(carried, hands.CargoAmount)
        : unit.Stolen is StolenGoods stolen ? new GoodAmount(stolen.Good, stolen.Amount)
        : null;

    private static UnitActivity? StealingActivityOf(Match match, UnitState unit, SideId? viewer)
    {
        if (unit.Stealing is not { IsUnderWay: true } theft)
        {
            return null;
        }

        if (theft.Phase == StealingPhase.MovingToBuilding && SeesPile(match, theft.Building, viewer, out GroundPile? crate))
        {
            return new UnitActivity(UnitActivityKind.MovingToPile, null, crate.Good);
        }

        if (theft.Phase is StealingPhase.MovingToTake or StealingPhase.Taking)
        {
            return new UnitActivity(UnitActivityKind.TakingCart);
        }

        bool carries = theft.Phase == StealingPhase.CarryingHome;
        EntityId at = carries ? theft.Home : theft.Building;
        DefinitionId? subject = TryLocateRobbed(match, at, viewer, out _, out DefinitionId? known) ? known : null;
        return new UnitActivity(
            theft.Phase switch
            {
                StealingPhase.CarryingHome => UnitActivityKind.CarryingStolenGoods,
                StealingPhase.Robbing => UnitActivityKind.Stealing,
                StealingPhase.WaitingForTurn => UnitActivityKind.WaitingToSteal,
                _ => UnitActivityKind.MovingToSteal,
            },
            subject,
            carries ? unit.Stolen?.Good : null);
    }

    /// <summary>
    /// Where the building, Cart or crate <paramref name="id"/> of a Steal Order is and what building, as far as the viewer knows. One that was
    /// destroyed out of sight is still where it was remembered, so the Order doesn't tell that it is gone before the Unit gets there.
    /// </summary>
    private static bool TryLocateRobbed(Match match, EntityId id, SideId? viewer, out Vector3 position, out DefinitionId? building)
    {
        if (TryLocate(match, id, viewer, out position))
        {
            building = DefinitionOf(match, id);
            return true;
        }

        bool isRemembered = false;
        building = null;
        if (viewer is SideId side && !id.IsNone && match.Fog.TeamOf(side).TryGetRememberedBuilding(id, out RememberedBuilding memory))
        {
            (isRemembered, position, building) = (true, memory.Position, memory.Definition);
        }

        return isRemembered;
    }

    private static bool SeesPile(Match match, EntityId id, SideId? viewer, [NotNullWhen(true)] out GroundPile? pile) =>
        match.TryGetPile(id, out pile) && TryLocate(match, id, viewer, out _);
}
