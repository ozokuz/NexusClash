using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Power;

namespace NexusClash.Simulation.Views;

/// <summary>What can be seen of the ways of working that research opened.</summary>
public static partial class Observer
{
    private static readonly KnowHowView _noKnowHow = new();

    private static KnowHowView? KnowHowOf(Match match, BuildingState building, bool team, SideId? viewer)
    {
        KnowHowState state = building.KnowHow;
        KnowHowView view = _noKnowHow;
        view = state.PartnerOrNull is EntityId partner ? view with { IsTied = true, Partner = team || match.Fog.IsVisibleTo(viewer!.Value, partner) ? partner : EntityId.None, RestsForPartner = state.RestsForPartner } : view;
        view = match.SecondsToFallIn(building) is int left ? view with { SecondsToFallIn = left } : view;
        view = state.DrivenPercent > 0 ? view with { DrivenPercent = state.DrivenPercent } : view;
        view = match.SecondsOfRush(building) is int rush ? view with { RushSeconds = rush } : view;
        view = state.IsCopy ? view with { IsCopy = true } : view;
        view = team && !state.FaultAt.IsNone ? view with { FaultAt = state.FaultAt } : view;
        view = match.MasterRuleOf(building) is { } master ? view with { MasterPercent = team ? match.MasterPercentOf(building, master) : state.MastersNow ? 100 : 0, HasMaster = state.MastersNow } : view;
        view = SettlementOf(match, building, view, team);
        if (match.DriveOf(building) == null)
        {
            return ReferenceEquals(view, _noKnowHow) ? null : view;
        }

        view = match.DriveSpotOf(building) is var spot && (spot != DriveSpot.None || state.IsLocked || state.TicksWild > 0) ? view with { Spot = spot, IsLocked = state.IsLocked, RunsWild = state.TicksWild > 0 } : view;
        view = match.PressurePercentOf(building) is int pressure
            ? view with { Pressure = new PressureView(pressure, match.IsInTheRed(building), team && state.WantsRed, state.TicksToBurst > 0) } : view;
        return ReferenceEquals(view, _noKnowHow) ? null : view;
    }
}
