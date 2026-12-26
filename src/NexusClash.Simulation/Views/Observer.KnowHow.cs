using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>What can be seen of the ways of working that research opened.</summary>
public static partial class Observer
{
    private static readonly KnowHowView _noKnowHow = new();

    private static KnowHowView? KnowHowOf(Match match, BuildingState building)
    {
        KnowHowState state = building.KnowHow;
        KnowHowView view = _noKnowHow;
        view = state.PartnerOrNull is EntityId partner ? view with { Partner = partner, RestsForPartner = state.RestsForPartner } : view;
        view = match.SecondsToFallIn(building) is int left ? view with { SecondsToFallIn = left } : view;
        return ReferenceEquals(view, _noKnowHow) ? null : view;
    }
}
