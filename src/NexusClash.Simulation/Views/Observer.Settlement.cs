using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>The second half of what can be seen of ways of working that research opened.</summary>
public static partial class Observer
{
    private static KnowHowView SettlementOf(Match match, BuildingState building, KnowHowView view)
    {
        view = match.ShowsRations(building) ? view with { Rations = match.RationStepOf(building.Side) } : view;
        view = building.KnowHow is { CellarPlaces: > 0 } cellar
            ? view with { CellarPlaces = cellar.CellarPlaces, DiggingSeconds = (int)SimMath.Ceiling(TickRate.SecondsOf(cellar.TicksDigging)), IsHatchShut = match.IsHatchShut(building) } : view;
        view = match.CaughtPercentOf(building) is int full ? view with { CaughtPercent = full, Caught = building.KnowHow.Caught } : view;
        return view;
    }
}
