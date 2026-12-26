using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>Posts by the road (<see cref="ShelfRecord"/>): what lies on their shelves, and how an army takes one. How Goods get there and on is in <see cref="LocalStores"/>.</summary>
public sealed partial class Match
{
    private ShelfRecord? ShelfOf(BuildingState building) => Definitions.GetBuilding(building.Definition).Shelf;

    /// <summary>True for a post that stands: whoever could have it doesn't shoot it down on the way.</summary>
    private bool IsThereToTake(BuildingState building) => ShelfOf(building) is { TakenAfterSeconds: > 0 } && building.IsStanding && _stores != null;

    private OrderRejection StockShelf(SideId issuer, MatchOrder order)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out BuildingState? building);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        if (LinkRuleOf(building!) is { Kind: LinkKind.Pipe })
        {
            return ChoosePipeGood(building!, order.Definition);
        }

        if (_stores is not LocalStores stores || stores.At(order.Target)?.OnShelf is not GoodsStore shelf || ShelfOf(building!) is not ShelfRecord rule)
        {
            return OrderRejection.TakesNoGoods;
        }

        if (order.Definition is not DefinitionId good || !Definitions.HasGood(good))
        {
            return OrderRejection.InvalidOrder;
        }

        int index = stores.IndexOf(good);
        bool isOn = order.Value != 0;
        if (shelf.LimitOf(index) > 0 == isOn)
        {
            return OrderRejection.AlreadySet;
        }

        if (isOn && Enumerable.Range(0, stores.Goods.Count).Count(each => shelf.LimitOf(each) > 0) >= rule.Goods)
        {
            return OrderRejection.ShelfFull;
        }

        shelf.SetLimit(index, isOn ? rule.RoomPerGood : 0);
        ShareShelfPlan(stores, building!);
        return OrderRejection.None;
    }

    /// <summary>Once a second: enemy fighters at a post with nobody there to defend it get hold of it, and after a while it is theirs.</summary>
    private void TickPost(BuildingState post, ShelfRecord rule)
    {
        if ((_tick + post.Id.Value) % TickRate.TicksPerSecond != 0 || !IsThereToTake(post))
        {
            return;
        }

        KnowHowState state = post.KnowHow;
        UnitState? nearest = null;
        float closest = float.PositiveInfinity;
        foreach (UnitState unit in _units)
        {
            float distance = DistanceToEdge(post, unit.Position);
            if (!unit.IsAlive || unit.Weapon == null || unit.Side == SideId.Neutral || distance > rule.Reach || IsInPort(unit.Position))
            {
                continue;
            }

            if (AreAllies(unit.Side, post.Side))
            {
                state.TicksTaken = 0;
                return;
            }

            if (distance < closest && IsHostile(post, unit.Side))
            {
                (nearest, closest) = (unit, distance);
            }
        }

        state.TicksTaken = nearest == null ? 0 : state.TakenBy == nearest.Side ? state.TicksTaken + TickRate.TicksPerSecond : TickRate.TicksPerSecond;
        state.TakenBy = nearest?.Side ?? default;
        if (nearest != null && state.TicksTaken >= TicksOf(rule.TakenAfterSeconds))
        {
            NoteHarmOnRoad(nearest.Side, post.Side);
            _tickEvents.Add(new PostTaken(_tick, post.Side, post.Position, post.Id, nearest.Side));
            state.TicksTaken = 0;
            ChangeOwner(post, nearest.Side);
        }
    }
}
