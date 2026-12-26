using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Links;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Links (<see cref="LinkRecord"/>): what brings Goods from one end to the other without a road. A hoist is joined to its foot from the start. A mast and a pipe join the last end of their kind that
/// stands alone, when they are finished, and a player may join a mast to another one. Everything on its way counts as Goods of the match (<see cref="FindGoodsError"/>).
/// </summary>
public sealed partial class Match
{
    /// <summary>How often what stands at an end looks for a load, and how often a pipe lets something through.</summary>
    private const int LinkLookTicks = 10;

    /// <summary>How high a balloon flies over its line, in metres.</summary>
    private const float BalloonHeight = 5f;

    /// <summary>How far from its middle a balloon is hit.</summary>
    private const float BalloonRadius = 0.8f;

    private readonly List<GoodsLink> _links = [];

    internal IReadOnlyList<GoodsLink> Links => _links;

    internal GoodsLink? LinkAt(EntityId end) => _links.Find(link => link.A == end || link.B == end);

    private LinkRecord? LinkRuleOf(BuildingState building) => Definitions.GetBuilding(building.Definition).KnowHow?.Link;

    internal LinkRecord LinkRuleOf(GoodsLink link) => LinkRuleOf(_buildingsById[link.A])!;

    /// <summary>One tick of every link, after the haulers.</summary>
    private void TickLinks()
    {
        for (int i = _links.Count - 1; i >= 0 && _stores is LocalStores stores; i--)
        {
            GoodsLink link = _links[i];
            LinkRecord rule = LinkRuleOf(link);
            if (Mode.Carts is CartsRecord carts && _tick % TicksOf(carts.CycleSeconds) == 0)
            {
                link.BeginCycle();
            }

            if (link.Kind == LinkKind.Pipe)
            {
                TickPipe(stores, link, rule);
            }
            else
            {
                TickCarrier(stores, link, rule);
            }
        }
    }

    /// <summary>A hoist or a balloon: it takes a load, goes over, puts it down, and looks whether something waits here or over there.</summary>
    private void TickCarrier(LocalStores stores, GoodsLink link, LinkRecord rule)
    {
        if (link.TicksDown > 0)
        {
            link.TicksDown--;
            link.Hp = rule.MaxHp;
            return;
        }

        if (!link.IsMoving)
        {
            if ((_tick + link.Id.Value) % LinkLookTicks == 0 && WhyIdle(link) == null)
            {
                SetOffOverLink(stores, link, rule);
            }

            return;
        }

        if (++link.Moved < TripTicksOf(link, rule))
        {
            return;
        }

        (link.IsMoving, link.IsAtB, link.Moved) = (false, !link.IsAtB, 0);
        link.Hp = rule.MaxHp;
        if (link.Load is GoodAmount load)
        {
            stores.PutDown(link.Id);
            link.NoteDelivered(link.IsAtB, load.Amount);
            NoteSupplied(link.Side, link.Here, load.Good, load.Amount);
            link.SetLoad(null, 0);
        }
    }

    private void SetOffOverLink(LocalStores stores, GoodsLink link, LinkRecord rule)
    {
        if (stores.LoadBetween(link.Here, link.There, rule.Load) is var (good, amount))
        {
            int taken = stores.Reserve(link.Id, stores.Goods[good], link.Here, link.There, amount);
            if (taken > 0)
            {
                stores.PickUp(link.Id);
                link.SetLoad(stores.Goods[good], taken);
                link.IsMoving = true;
            }
        }
        else if (stores.LoadBetween(link.There, link.Here, rule.Load) != null)
        {
            link.IsMoving = true;
        }
    }

    /// <summary>What keeps a link from moving anything, whatever lies at its ends; null when nothing does.</summary>
    internal LinkTrouble? WhyIdle(GoodsLink link) =>
        link.TicksDown > 0 ? LinkTrouble.ShotDown
            : link.Kind == LinkKind.Balloon && _weather is { Phase: not WeatherPhase.Calm } ? LinkTrouble.Grounded
            : link.Kind == LinkKind.Pipe && link.Dug < DigTicksOf(link) ? LinkTrouble.BeingDug
            : link.Kind == LinkKind.Pipe && link.Good == null ? LinkTrouble.NoGood
            : !IsEndOpen(link.A) || !IsEndOpen(link.B) ? LinkTrouble.EndClosed
            : null;

    private bool IsEndOpen(EntityId end) => IsOpenForGoods(end) && !_buildingsById[end].IsUnderConstruction;

    private int TripTicksOf(GoodsLink link, LinkRecord rule) =>
        SimMath.Max(1, (int)TicksOf(rule.TripSeconds + (rule.Speed > 0f ? LengthOf(link) / rule.Speed : 0f)));

    internal float LengthOf(GoodsLink link) => Movement.UnitMover.FlatDistance(_buildingsById[link.A].Position, _buildingsById[link.B].Position);

    /// <summary>How far over what carries is, from 0 at <see cref="GoodsLink.A"/> to 1 at the other end.</summary>
    internal float ShareOf(GoodsLink link)
    {
        float share = link.IsMoving ? SimMath.Clamp(link.Moved / (float)TripTicksOf(link, LinkRuleOf(link)), 0f, 1f) : 0f;
        return link.IsAtB ? 1f - share : share;
    }

    /// <summary>Where a balloon is: over its line while it flies, at its mast else.</summary>
    internal Vector3 PlaceOf(GoodsLink link)
    {
        var at = Vector3.Lerp(_buildingsById[link.A].Position, _buildingsById[link.B].Position, ShareOf(link));
        return link.IsMoving ? at with { Y = at.Y + BalloonHeight } : at;
    }

    /// <summary>The balloon <paramref name="id"/> while it is in the air, where it can be shot at; null else.</summary>
    internal GoodsLink? FlyingBalloon(EntityId id) => _links.Count == 0 ? null : _links.Find(link => link.Id == id && link is { Kind: LinkKind.Balloon, IsMoving: true });

    private Vector3 GroundUnder(GoodsLink link)
    {
        Vector3 place = PlaceOf(link);
        return place with { Y = GroundHeightAt(place) };
    }

    /// <summary>As <see cref="IsHostile(UnitState, SideId)"/>, for a balloon: it hurts nobody, so what is neutral leaves it alone.</summary>
    private bool IsHostile(GoodsLink link, SideId side) => !AreAllies(link.Side, side) && link.Side != SideId.Neutral && side != SideId.Neutral;

    /// <summary>The nearest balloon of an enemy of <paramref name="side"/> that flies within <paramref name="range"/> and is seen; null without one.</summary>
    private GoodsLink? NearestEnemyBalloon(SideId side, Vector3 from, float range)
    {
        GoodsLink? nearest = null;
        float closest = range + BalloonRadius;
        foreach (GoodsLink link in _links)
        {
            if (link is { Kind: LinkKind.Balloon, IsMoving: true } && IsHostile(link, side)
                && Movement.UnitMover.FlatDistance(PlaceOf(link), from) is float distance && distance <= closest && IsVisibleTo(side, link.Id))
            {
                (nearest, closest) = (link, distance);
            }
        }

        return nearest;
    }

    private bool DamageBalloon(EntityId id, int amount, EntityId source)
    {
        if (FlyingBalloon(id) is not GoodsLink link)
        {
            return false;
        }

        Vector3 at = PlaceOf(link);
        link.Hp = SimMath.Max(0, link.Hp - amount);
        ForfeitPassage(source, link.Side);
        _tickEvents.Add(new EntityDamaged(_tick, link.Side, at, id, source, amount, link.Hp));
        if (link.Hp == 0)
        {
            DropLoadOf(link, OnGroundNear(at));
            (link.IsMoving, link.Moved, link.IsAtB, link.TicksDown) = (false, 0, false, SimMath.Max(1, (int)TicksOf(LinkRuleOf(link).RefitSeconds)));
            _tickEvents.Add(new EntityDestroyed(_tick, link.Side, at, id));
        }

        return true;
    }

    /// <summary>Under <paramref name="at"/>, or as near to that as somebody can walk to.</summary>
    private Vector3 OnGroundNear(Vector3 at)
    {
        Vector3 ground = at with { Y = GroundHeightAt(at) };
        foreach (float reach in new[] { 1f, 4f })
        {
            if (TrySampleNavMesh(ground, reach, out Vector3 free))
            {
                return free;
            }
        }

        return ground;
    }

    private void DropLoadOf(GoodsLink link, Vector3 at)
    {
        _stores?.Cancel(link.Id);
        if (link.Load is GoodAmount load && link.Kind != LinkKind.Pipe)
        {
            Spill([load], at);
        }

        link.SetLoad(link.Kind == LinkKind.Pipe ? link.Good : null, 0);
    }

    /// <summary>Builds the foot of a hoist below the Cliff, joined to it; nothing for any other building.</summary>
    private void OpenFootOf(BuildingState building)
    {
        if (_stores != null && LinkRuleOf(building) is LinkRecord { Foot: DefinitionId foot } rule && HoistSites.FootOf(Definitions.GetBuilding(foot), building.Position, building.Footprint, building.Placement.Rotation, Map?.Terrain, BuildGrid) is BuildPlacement place)
        {
            BuildingState below = CreateBuilding(building.Side, Definitions.GetBuilding(foot), place, underConstruction: false);
            AddLink(building, below, rule);
        }
    }

    /// <summary>The crane of the hoist that <paramref name="building"/> is the foot of, which is taken down for both; any other building itself.</summary>
    private EntityId CraneOf(EntityId building) => LinkAt(building) is GoodsLink { Kind: LinkKind.Hoist } link ? link.A : building;

    /// <summary><paramref name="building"/> is finished. An end that stands alone joins the last one of its kind that does too; one that has its other end already begins to serve it.</summary>
    private void FinishLinkEnd(BuildingState building)
    {
        if (LinkAt(building.Id) is GoodsLink { Kind: not LinkKind.Pipe } link)
        {
            _stores!.Join(link.A, link.B, isJoined: true);
            ShareShelfPlan(_stores, _buildingsById[link.OtherEnd(building.Id)]);
            return;
        }

        if (LinkRuleOf(building) is not LinkRecord { Kind: not LinkKind.Hoist })
        {
            return;
        }

        for (int i = _buildings.Count - 1; i >= 0; i--)
        {
            if (_buildings[i] != building && LinkAt(_buildings[i].Id) == null && CanJoin(building, _buildings[i]))
            {
                AddLink(_buildings[i], building, LinkRuleOf(building)!);
                return;
            }
        }
    }

    /// <summary>Whether something could go between the two: ends of one kind and one Side, finished, and not too far apart. The two of a hoist are never parted.</summary>
    internal bool CanJoin(BuildingState building, BuildingState other) =>
        building != other && building.Side == other.Side && building.IsStanding && other.IsStanding && LinkRuleOf(building) is LinkRecord { Kind: not LinkKind.Hoist } rule && LinkRuleOf(other)?.Kind == rule.Kind
        && Movement.UnitMover.FlatDistance(building.Position, other.Position) <= rule.Longest
        && (rule.Kind != LinkKind.Pipe || (HostOf(building) is BuildingState host && HostOf(other) is BuildingState far && host != far));

    private OrderRejection JoinEnds(SideId issuer, BuildingState building, EntityId other)
    {
        GoodsLink? now = LinkAt(building.Id);
        if (now?.Kind is LinkKind.Pipe or LinkKind.Hoist)
        {
            return OrderRejection.CannotJoin;
        }

        if (other.IsNone)
        {
            DropLink(now);
            return now == null ? OrderRejection.AlreadySet : OrderRejection.None;
        }

        if (now?.OtherEnd(building.Id) == other)
        {
            return OrderRejection.AlreadySet;
        }

        OrderRejection rejection = ValidateOwnBuilding(issuer, other, out BuildingState? partner);
        if (rejection != OrderRejection.None || !CanJoin(building, partner!) || LinkAt(other)?.Kind == LinkKind.Pipe)
        {
            return rejection != OrderRejection.None ? rejection : OrderRejection.CannotJoin;
        }

        DropLink(now);
        DropLink(LinkAt(other));
        AddLink(building, partner!, LinkRuleOf(building)!);
        return OrderRejection.None;
    }

    private void AddLink(BuildingState a, BuildingState b, LinkRecord rule)
    {
        GoodsLink link = new(AllocateId(), a.Side, rule, a.Id, b.Id);
        _links.Add(link);
        if (rule.Kind == LinkKind.Pipe)
        {
            BeginPipe(link, rule);
        }
        else if (_stores is LocalStores stores)
        {
            stores.Join(a.Id, b.Id, isJoined: true);
            ShareShelfPlan(stores, stores.At(a.Id)?.OnShelf is GoodsStore shelf && !stores.LimitsOf(shelf).IsEmpty ? a : b);
        }
    }

    /// <summary>Both shelves of a link hold the same Goods: those its player picked at <paramref name="chosen"/>.</summary>
    private void ShareShelfPlan(LocalStores stores, BuildingState chosen)
    {
        if (LinkAt(chosen.Id)?.OtherEnd(chosen.Id) is EntityId other && stores.At(chosen.Id)?.OnShelf is GoodsStore shelf && stores.At(other)?.OnShelf is GoodsStore far)
        {
            stores.SetLimits(far, stores.LimitsOf(shelf));
        }
    }

    /// <summary>A link ends, and what is on its way falls down.</summary>
    private void DropLink(GoodsLink? link)
    {
        if (link == null)
        {
            return;
        }

        bool hasPlace = _buildingsById.ContainsKey(link.A) && _buildingsById.ContainsKey(link.B);
        DropLoadOf(link, hasPlace ? OnGroundNear(PlaceOf(link)) : default);
        _links.Remove(link);
        _stores?.Join(link.A, link.B, isJoined: false);
    }

    /// <summary>Once a second, an end that is nothing without the other goes when that has: the foot of a hoist with its crane and the other way round, and a dead pipe. Where Goods lie nowhere in particular there are no links, and an end is a building like any other.</summary>
    private void TickLinkEnd(BuildingState building, LinkRecord rule)
    {
        if ((_tick + building.Id.Value) % TickRate.TicksPerSecond == 0 && building.IsAlive && rule.Kind == LinkKind.Hoist && _stores != null && LinkAt(building.Id) == null)
        {
            Remove(building);
        }
    }

    private void WalkLinks(IStateWalker walker)
    {
        WalkList(walker, _links, link => WalkLink(walker, link));
        if (walker.IsReading)
        {
            foreach (GoodsLink link in _links)
            {
                if (link.Kind != LinkKind.Pipe)
                {
                    _stores?.Join(link.A, link.B, isJoined: true);
                }
            }
        }
    }

    private static GoodsLink WalkLink(IStateWalker walker, GoodsLink? link)
    {
        link ??= new GoodsLink();
        link.Walk(walker);
        return link;
    }
}

/// <summary>What keeps a link from moving anything. The numbers travel over LAN.</summary>
public enum LinkTrouble : byte
{
    /// <summary>One of its ends isn't finished, or is closed.</summary>
    EndClosed = 1,

    /// <summary>A balloon stays down from the Omen to the end of the Storm.</summary>
    Grounded = 2,

    /// <summary>A balloon was shot down, and the next is being made.</summary>
    ShotDown = 3,

    /// <summary>The trench of a pipe is still open.</summary>
    BeingDug = 4,

    /// <summary>Its player has to say what a pipe is for.</summary>
    NoGood = 5,
}
