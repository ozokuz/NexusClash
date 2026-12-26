using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Goods;

/// <summary>
/// The circles of a Side as its view shows them, before and after another HQ or Depot stands: what a picture of them on the ground asks.
/// It answers by <see cref="DepotCircles.Serving"/>, like the match.
/// </summary>
public sealed class DepotForecast
{
    private readonly float _reach;
    private readonly List<BuildingView> _depots;
    private readonly List<Vector3> _places;
    private readonly List<BuildingView> _others;

    /// <param name="reach">How far a circle reaches (<see cref="Definitions.LocalStoresRecord.DepotReach"/>).</param>
    public DepotForecast(MatchView view, SideId side, float reach)
    {
        _reach = reach;
        List<BuildingView> own = [.. view.Buildings.Where(building => building.Side == side && !building.IsRemembered && building.Stores.Count > 0).OrderBy(building => building.Id)];
        _depots = own.FindAll(IsDepot);
        _others = own.FindAll(building => !IsDepot(building));
        _places = [.. _depots.Select(depot => depot.Position)];
    }

    /// <summary>The finished HQs and Depots of the Side.</summary>
    public IReadOnlyList<BuildingView> Depots => _depots;

    /// <summary>The buildings and Construction sites <paramref name="depot"/> serves.</summary>
    public IReadOnlyList<BuildingView> ServedBy(EntityId depot)
    {
        int index = _depots.FindIndex(each => each.Id == depot);
        return index < 0 ? [] : _others.FindAll(building => DepotCircles.Serving(_places, building.Position, _reach) == index);
    }

    /// <summary>What one more Depot at <paramref name="place"/> would serve: what stands in no circle now, and what it would be nearer to.</summary>
    public IReadOnlyList<BuildingView> ServedFrom(Vector3 place)
    {
        List<Vector3> places = [.. _places, place];
        return _others.FindAll(building => DepotCircles.Serving(places, building.Position, _reach) == _places.Count);
    }

    /// <summary>The HQ or Depot that would serve a building at <paramref name="place"/>; null when that lies in no circle.</summary>
    public BuildingView? Serving(Vector3 place)
    {
        int index = DepotCircles.Serving(_places, place, _reach);
        return index < 0 ? null : _depots[index];
    }

    private static bool IsDepot(BuildingView building) => building.StoreFor(StoreRole.Depot) != null;
}
