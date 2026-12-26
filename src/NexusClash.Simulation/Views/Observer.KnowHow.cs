using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Power;

namespace NexusClash.Simulation.Views;

/// <summary>What can be seen of the ways of working that research opened.</summary>
public static partial class Observer
{
    private static readonly KnowHowView _noKnowHow = new();

    private static KnowHowView? KnowHowOf(Match match, BuildingState building, bool isOwnTeam)
    {
        KnowHowState state = building.KnowHow;
        KnowHowView view = _noKnowHow;
        view = state.PartnerOrNull is EntityId partner ? view with { Partner = partner, RestsForPartner = state.RestsForPartner } : view;
        view = match.SecondsToFallIn(building) is int left ? view with { SecondsToFallIn = left } : view;
        view = state.DrivenPercent > 0 ? view with { DrivenPercent = state.DrivenPercent } : view;
        view = match.SecondsOfRush(building) is int rush ? view with { RushSeconds = rush } : view;
        view = state.IsCopy ? view with { IsCopy = true } : view;
        view = isOwnTeam && !state.FaultAt.IsNone ? view with { FaultAt = state.FaultAt } : view;
        view = match.MasterRuleOf(building) is { } master ? view with { MasterPercent = match.MasterPercentOf(building, master), HasMaster = state.MastersNow } : view;
        if (match.DriveOf(building) == null)
        {
            return ReferenceEquals(view, _noKnowHow) ? null : view;
        }

        view = match.DriveSpotOf(building) is var spot && (spot != DriveSpot.None || state.IsLocked || state.TicksWild > 0) ? view with { Spot = spot, IsLocked = state.IsLocked, RunsWild = state.TicksWild > 0 } : view;
        view = match.PressurePercentOf(building) is int pressure
            ? view with { Pressure = new PressureView(pressure, match.IsInTheRed(building), state.WantsRed, state.TicksToBurst > 0) } : view;
        return ReferenceEquals(view, _noKnowHow) ? null : view;
    }
}
