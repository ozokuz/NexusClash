using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Views;

/// <summary>Claims as a viewer knows them: everyone the stakes and offers, only the Side itself and Spectators how many Claims and how much room it has.</summary>
public static partial class Observer
{
    private static LandView? LandOf(Match match, SideId? viewer) => match.Mode.Economy?.Land == null
        ? null
        : new LandView(
            [.. match.Stakes.Select(stake => new StakeView(
                stake.Id,
                stake.Side,
                IsTeam(match.Settings.Format, viewer, stake.Side) ? stake.Building : null,
                stake.Position,
                stake.Footprint,
                SimMath.Max(0f, TickRate.SecondsOf(stake.ExpiresAt - match.Tick))))],
            [.. match.ForSale.Select(offer =>
            {
                BuildingState building = match.GetBuilding(offer.Building);
                return new OfferView(building.Id, building.Side, building.Definition, building.Position, offer.Price, building.Works.IsEnlarged);
            })]);

    private static SideLandView? LandViewOf(Match match, SideId side) => match.Mode.Economy == null
        ? null
        : new SideLandView(match.ClaimsOf(side), match.ClaimsInUseOf(side), match.LandOf(side)?.Charters ?? 0, match.RoomOf(side));

    /// <summary>What a Worker under way to a stake is doing; null when it isn't.</summary>
    private static UnitActivity? StakeActivityOf(Match match, UnitState unit) => match.StakeErrandOf(unit.Id) is not StakeErrand errand ? null
        : errand.IsPull ? new UnitActivity(UnitActivityKind.PullingStake)
        : new UnitActivity(UnitActivityKind.MovingToStake, errand.Building);

    private static RoutePoint? StakePointOf(Match match, UnitState unit)
    {
        if (match.StakeErrandOf(unit.Id) is not StakeErrand errand)
        {
            return null;
        }

        return errand.IsPull
            ? match.TryGetStake(errand.Stake, out StakeState? stake) ? new RoutePoint(Orders.MatchOrderKind.PullStake, stake.Position) : null
            : new RoutePoint(Orders.MatchOrderKind.SetStake, match.BuildGrid.CenterOf(match.Definitions.GetBuilding(errand.Building), errand.Placement));
    }
}
