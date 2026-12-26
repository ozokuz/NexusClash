using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>What can be seen of the ways of working that research opened.</summary>
public static partial class Observer
{
    private static readonly KnowHowView _noKnowHow = new();

    private static KnowHowView? KnowHowOf(Match match, BuildingState building)
    {
        if (match.Mode.Research == null)
        {
            return null;
        }

        KnowHowState state = building.KnowHow;
        KnowHowView view = _noKnowHow;
        view = state.PartnerOrNull is EntityId partner ? view with { Partner = partner, RestsForPartner = state.RestsForPartner } : view;
        return ReferenceEquals(view, _noKnowHow) ? null : view;
    }
}
