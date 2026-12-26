using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Roads;

namespace NexusClash.Simulation.Matches;

/// <summary>The deeds of those who move and store Goods: Carts lost on the road, who brings loads, how much a Side has and how fast it builds.</summary>
public sealed partial class Match
{
    /// <summary>A Cart is destroyed or taken by <paramref name="by"/>; nobody for a Storm. An empty one teaches nothing, and neither does one that its own Team destroyed.</summary>
    private void NoteCartLost(CartState cart, SideId? by, bool isTaken = false)
    {
        if (cart.Load == null || (by is SideId side && AreAllies(side, cart.Side)))
        {
            return;
        }

        NoteDeed(cart.Side, DeedKind.LoseLoadedCart, what: cart.Id.Value);
        NoteDeedBy(by, cart.Side, DeedKind.LoseLoadToRobbers, what: cart.Id.Value);
        if (!isTaken && by is SideId enemy && enemy != SideId.Neutral)
        {
            NoteDeed(enemy, DeedKind.DestroyLoadedCart, of: (int)cart.Side + 1, what: cart.Id.Value);
        }
    }

    /// <summary><paramref name="by"/> tore up the road on <paramref name="cell"/>: whoever has a loaded Cart there has lost the way.</summary>
    private void NoteRoadCut(RoadNetwork roads, int cell, SideId by)
    {
        foreach (CartState cart in _fleet == null ? [] : _fleet.Carts)
        {
            if (cart is { Load: not null, IsOnRoad: true } && roads.Grid.TryCellAt(cart.Position, out int x, out int z) && roads.IndexOf(x, z) == cell)
            {
                NoteDeedBy(by, cart.Side, DeedKind.LoseLoadedCart, what: cart.Id.Value);
            }
        }
    }

    /// <summary><paramref name="building"/> is finished: it was quick when the deed's time isn't over since it was placed.</summary>
    private void NoteBuilt(BuildingState building)
    {
        if (WantsDeed(building.Side, DeedKind.BuildQuickly))
        {
            NoteDeed(building.Side, DeedKind.BuildQuickly, BillOf(building).Count, what: building.Id.Value, since: building.KnowHow.PlacedAt);
        }
    }

    /// <summary>Whether <paramref name="deed"/>, one of these, can be done by <paramref name="side"/> at all.</summary>
    private bool CanMoveGoods(SideId side, DeedRecord deed) => _stores != null && deed.Kind switch
    {
        DeedKind.LoseLoadedCart => Mode.Carts != null,
        DeedKind.LoseLoadToRobbers or DeedKind.DestroyLoadedCart => Mode.Carts != null && HasEnemies(side),
        DeedKind.HoldGoods => Definitions.Goods.Count >= deed.Amount,
        DeedKind.BuildQuickly => CanPlaceAny(side, building => building.Cost.Count >= deed.Amount),
        _ => true,
    };
}
