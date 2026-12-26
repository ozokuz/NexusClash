using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Links;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Matches;

/// <summary>Pipes: a trench that lies open for a while, and then one Good that flows from the building at one end to that at the other. When one of the two falls, the pipe is dead for good.</summary>
public sealed partial class Match
{
    /// <summary>The building an end of a pipe belongs to: the one of its Side that it stands right beside, the first of several; null without one that holds Goods.</summary>
    internal BuildingState? HostOf(BuildingState end) => HostBeside(end.Side, end.Position, end.Footprint);

    private BuildingState? HostBeside(SideId side, System.Numerics.Vector3 position, System.Numerics.Vector2 footprint) => _buildings.Find(each =>
        each.Side == side && each.IsStanding && LinkRuleOf(each) == null && PipeSites.AreFlush(position, footprint, each.Position, each.Footprint) && _stores?.At(each.Id)?.All.Any() == true);

    internal int DigTicksOf(GoodsLink link) => (int)TicksOf(LinkRuleOf(link).DigSecondsPerMetre * LengthOf(link));

    private void BeginPipe(GoodsLink link, LinkRecord rule)
    {
        (link.HostA, link.HostB) = (HostOf(_buildingsById[link.A])!.Id, HostOf(_buildingsById[link.B])!.Id);
        DefinitionId[] goods = [.. GoodsFor(link, rule)];
        link.Good = goods.Length == 1 ? goods[0] : null;
    }

    /// <summary>What could flow between the two: what one of them gives or keeps and the other takes.</summary>
    internal IEnumerable<DefinitionId> GoodsFor(GoodsLink link, LinkRecord rule) =>
        rule.Goods.Where(good => Definitions.HasGood(good) && ((Gives(link.HostA, good) && Takes(link.HostB, good)) || (Gives(link.HostB, good) && Takes(link.HostA, good))));

    private bool Gives(EntityId host, DefinitionId good) =>
        _stores!.At(host) is BuildingStores at && (at.Depot != null || at.OutTray?.LimitOf(_stores.IndexOf(good)) > 0 || at.Larder?.LimitOf(_stores.IndexOf(good)) > 0);

    private bool Takes(EntityId host, DefinitionId good) =>
        _stores!.At(host) is BuildingStores at && (at.Depot != null || at.Taker?.LimitOf(_stores.IndexOf(good)) > 0 || at.Larder?.LimitOf(_stores.IndexOf(good)) > 0);

    /// <summary>Says once and for all what the pipe at <paramref name="end"/> is for.</summary>
    private OrderRejection ChoosePipeGood(BuildingState end, DefinitionId? wanted)
    {
        if (LinkAt(end.Id) is not GoodsLink { Kind: LinkKind.Pipe } link)
        {
            return OrderRejection.CannotJoin;
        }

        if (link.Good != null)
        {
            return OrderRejection.AlreadySet;
        }

        if (wanted is not DefinitionId good || !GoodsFor(link, LinkRuleOf(link)).Contains(good))
        {
            return OrderRejection.InvalidOrder;
        }

        link.Good = good;
        return OrderRejection.None;
    }

    private void TickPipe(LocalStores stores, GoodsLink link, LinkRecord rule)
    {
        if (link.Dug < DigTicksOf(link))
        {
            link.Dug++;
        }

        if ((_tick + link.Id.Value) % TickRate.TicksPerSecond != 0)
        {
            return;
        }

        if (!_buildingsById.ContainsKey(link.HostA) || !_buildingsById.ContainsKey(link.HostB) || _buildingsById[link.HostA].Side != link.Side || _buildingsById[link.HostB].Side != link.Side)
        {
            (BuildingState a, BuildingState b) = (_buildingsById[link.A], _buildingsById[link.B]);
            DropLink(link);
            Remove(a);
            Remove(b);
            return;
        }

        if (WhyIdle(link) != null || !IsOpenForGoods(link.HostA) || !IsOpenForGoods(link.HostB))
        {
            return;
        }

        DefinitionId good = link.Good!.Value;
        if (Flow(link.HostA, link.HostB) is > 0 and int there)
        {
            link.NoteDelivered(atB: true, there);
        }
        else if (Flow(link.HostB, link.HostA) is > 0 and int back)
        {
            link.NoteDelivered(atB: false, back);
        }

        int Flow(EntityId from, EntityId to)
        {
            int room = stores.At(to)?.Depot != null ? RoomToBring(to, good) : stores.RoomAt(to, good);
            int amount = stores.FlowBetween(from, to, stores.IndexOf(good), rule.Load, room);
            if (amount <= 0 || (amount = stores.Reserve(link.Id, good, from, to, amount)) <= 0)
            {
                return 0;
            }

            stores.PickUp(link.Id);
            stores.PutDown(link.Id);
            NoteBroughtOtherwise(link.Side, to, good);
            return amount;
        }
    }
}
