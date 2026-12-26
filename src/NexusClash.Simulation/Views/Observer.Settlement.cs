using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>The second half of what can be seen of ways of working that research opened.</summary>
public static partial class Observer
{
    private static KnowHowView SettlementOf(Match match, BuildingState building, KnowHowView view)
    {
        view = match.ShowsRations(building) ? view with { Rations = match.RationStepOf(building.Side) } : view;
        return view;
    }
}
