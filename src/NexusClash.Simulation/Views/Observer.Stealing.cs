using NexusClash.Simulation.Definitions;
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

        if (theft.Phase == StealingPhase.MovingToBuilding && match.TryGetPile(theft.Building, out GroundPile? crate))
        {
            return new UnitActivity(UnitActivityKind.MovingToPile, null, crate.Good);
        }

        bool carries = theft.Phase == StealingPhase.CarryingHome;
        EntityId at = carries ? theft.Home : theft.Building;
        DefinitionId? subject = TryLocate(match, at, viewer, out _) ? DefinitionOf(match, at) : null;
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
}
