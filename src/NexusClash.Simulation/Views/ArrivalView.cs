using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Production;

namespace NexusClash.Simulation.Views;

/// <summary>The next <paramref name="Unit"/> a finished building brings: how far its countdown is, and whether the Side's Unit cap pauses it.</summary>
public sealed record ArrivalView(DefinitionId Unit, float Progress, float RemainingSeconds, bool IsAtUnitCap)
{
    /// <summary>The arrivals at <paramref name="building"/>; null when it brings nobody, or not while it is built or taken down.</summary>
    internal static ArrivalView? Of(Match match, BuildingState building)
    {
        if (building.Arrivals is not ArrivalState state || !building.IsOperational
            || match.Definitions.GetBuilding(building.Definition).Arrivals is not ArrivalRecord arrivals)
        {
            return null;
        }

        return new ArrivalView(
            arrivals.Unit,
            SimMath.Clamp(state.Elapsed / arrivals.Seconds, 0f, 1f),
            SimMath.Max(0f, arrivals.Seconds - state.Elapsed),
            match.UnitCountOf(building.Side) >= match.UnitCapOf(building.Side));
    }
}
