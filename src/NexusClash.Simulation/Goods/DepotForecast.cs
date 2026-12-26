using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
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
    private readonly List<float> _sharing;
    private readonly List<BuildingView> _others;

    /// <param name="reach">How far a circle reaches (<see cref="Definitions.LocalStoresRecord.DepotReach"/>).</param>
    /// <param name="sharesWithin">How far a kind of building shares what it holds; 0 for one that doesn't (<see cref="Definitions.SharingRecord"/>).</param>
    public DepotForecast(MatchView view, SideId side, float reach, Func<DefinitionId, float> sharesWithin)
    {
        _reach = reach;
        List<BuildingView> own = [.. view.Buildings.Where(building => building.Side == side && !building.IsRemembered && building.Stores.Count > 0).OrderBy(building => building.Id)];
        _depots = own.FindAll(IsDepot);
        _others = own.FindAll(building => !IsDepot(building));
        _places = [.. _depots.Select(depot => depot.Position)];
        _sharing = [.. _depots.Select(depot => sharesWithin(depot.Definition))];
    }

    /// <summary>The finished HQs and Depots of the Side.</summary>
    public IReadOnlyList<BuildingView> Depots => _depots;

    /// <summary>The buildings and Construction sites <paramref name="depot"/> serves.</summary>
    public IReadOnlyList<BuildingView> ServedBy(EntityId depot)
    {
        int index = _depots.FindIndex(each => each.Id == depot);
        return index < 0 ? [] : _others.FindAll(building => DepotCircles.Serving(_places, building.Position, _reach, _sharing) == index);
    }

    /// <summary>What one more Depot at <paramref name="place"/> would serve: what stands in no circle now, and what it would be nearer to. One that shares what it holds within <paramref name="sharesWithin"/> metres takes all of that.</summary>
    public IReadOnlyList<BuildingView> ServedFrom(Vector3 place, float sharesWithin = 0f)
    {
        List<Vector3> places = [.. _places, place];
        List<float> sharing = [.. _sharing, sharesWithin];
        return _others.FindAll(building => DepotCircles.Serving(places, building.Position, _reach, sharing) == _places.Count);
    }

    /// <summary>The HQ or Depot that would serve a building at <paramref name="place"/>; null when that lies in no circle.</summary>
    public BuildingView? Serving(Vector3 place)
    {
        int index = DepotCircles.Serving(_places, place, _reach, _sharing);
        return index < 0 ? null : _depots[index];
    }

    /// <summary>What a post with a shelf at <paramref name="place"/> would supply.</summary>
    public IReadOnlyList<BuildingView> SuppliedFrom(Vector3 place, ShelfRecord shelf) =>
        _others.FindAll(building => building.StoreFor(StoreRole.Shelf) == null && IsWithin(building, place, shelf.Reach));

    /// <summary>Whether anybody would fill a post with a shelf at <paramref name="place"/>: an HQ, a Depot or another post is close enough.</summary>
    public bool WouldFill(Vector3 place, ShelfRecord shelf) =>
        _depots.Exists(depot => IsWithin(depot, place, shelf.LinkReach)) || _others.Exists(building => building.StoreFor(StoreRole.Shelf) != null && IsWithin(building, place, shelf.LinkReach));

    private static bool IsWithin(BuildingView building, Vector3 place, float reach) =>
        Vector2.Distance(new Vector2(building.Position.X, building.Position.Z), new Vector2(place.X, place.Z)) <= reach;

    private static bool IsDepot(BuildingView building) => building.StoreFor(StoreRole.Depot) != null;
}
