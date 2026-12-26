using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Fighters with a post (<see cref="PostFighters"/>). One takes Orders like any other, but comes back to a free spot round its post whenever it has nothing else to do. A post without a shelf or a Depot of its own
/// asks its haulers for what the fighters there use, and they fill their Packs out of its In-tray (Match.Supply.cs). They keep it until they are told otherwise, die or it falls.
/// </summary>
public sealed partial class Match
{
    /// <summary>How often posts are looked after, in ticks.</summary>
    private const int PostLookTicks = 15;

    /// <summary>The spots given out in one look, whose fighters haven't set off yet.</summary>
    private readonly List<Vector3> _postSpots = [];

    internal int PostPlacesOf(BuildingState building) => Definitions.GetBuilding(building.Definition).KnowHow?.PostPlaces ?? 0;

    /// <summary>True for a building whose In-tray holds what fighters use, for them to take.</summary>
    private bool ServesPosts(BuildingRecord record) => record is { KnowHow.PostPlaces: > 0, Shelf: null, DepotRoom: <= 0 };

    private OrderOutcome SubmitPostOrder(SideId issuer, MatchOrder order, OrderTag tag)
    {
        bool takes = order.Kind == MatchOrderKind.TakePost;
        BuildingState? building = null;
        OrderRejection rejection = LearnedEffect<PostFighters>(issuer) == null ? OrderRejection.NeedsTechnology
            : takes || order.Units.Count == 0 ? ValidateOwnBuilding(issuer, order.Target, out building)
            : OrderRejection.None;
        if (rejection == OrderRejection.None && building != null)
        {
            rejection = PostPlacesOf(building) == 0 ? OrderRejection.InvalidTarget : takes && !building.IsOperational ? OrderRejection.NotOperational : OrderRejection.None;
            order = order.Units.Count > 0 || PickForPost(building, takes) is not UnitState picked ? order : order with { Units = [picked.Id] };
        }

        List<UnitState> units = [];
        rejection = rejection == OrderRejection.None ? ResolveOwnUnits(issuer, order, out units) : rejection;
        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        UnitTally tally = new(tag, order.Kind);
        foreach (UnitState unit in units)
        {
            if (takes)
            {
                AcceptReplacing(tally, unit, TakePost(unit, building!));
            }
            else
            {
                unit.Post = EntityId.None;
                tally.Accept();
            }
        }

        CountPosts();
        return tally.Outcome();
    }

    private OrderRejection TakePost(UnitState unit, BuildingState building)
    {
        if (!IsFighter(unit) || unit is not { Hero: null, Muster: null })
        {
            return OrderRejection.CannotAttack;
        }

        if (unit.Post != building.Id && CountPostedAt(building.Id) >= PostPlacesOf(building))
        {
            return OrderRejection.CrewFull;
        }

        if (!TryPlanWalkTo(unit, building, out _, out _))
        {
            return OrderRejection.TargetUnreachable;
        }

        // It sets off with the next look.
        ClearOrders(unit);
        unit.Mover.Stop(this);
        unit.Post = building.Id;
        return OrderRejection.None;
    }

    /// <summary>The nearest fighter without a post or anything to do for <paramref name="building"/>, or the last that got a post there.</summary>
    private UnitState? PickForPost(BuildingState building, bool takes)
    {
        UnitState? best = null;
        float closest = float.MaxValue;
        foreach (UnitState unit in _units)
        {
            float distance = UnitMover.FlatDistance(unit.Position, building.Position);
            if (unit.Side != building.Side || !unit.IsAlive || (takes && (distance >= closest || !unit.Post.IsNone || !IsFighter(unit) || unit is not { Hero: null, Muster: null, Refuge: null, Hurt: null } || !IsUnitIdle(unit.Id)))
                || (!takes && unit.Post != building.Id))
            {
                continue;
            }

            (best, closest) = (unit, distance);
        }

        return best;
    }

    private int CountPostedAt(EntityId building)
    {
        int count = 0;
        foreach (UnitState unit in EveryUnit())
        {
            count += unit.Post == building && unit.IsAlive ? 1 : 0;
        }

        return count;
    }

    /// <summary>Now and then sends everybody back who has nothing else to do, and sees to what the posts ask for.</summary>
    private void TickPosts()
    {
        if (!HasKnowHow || _tick % PostLookTicks != 0)
        {
            return;
        }

        bool isAny = false;
        _postSpots.Clear();
        foreach (UnitState unit in EveryUnit())
        {
            if (unit.Post.IsNone)
            {
                continue;
            }

            isAny = true;
            if (!_buildingsById.TryGetValue(unit.Post, out BuildingState? post) || !post.IsAlive || post.Side != unit.Side)
            {
                unit.Post = EntityId.None;
            }
            else if (unit is { IsAlive: true, Inside.IsNone: true, Refuge: null, Hurt: null, Queue.Count: 0, CanAct: true } && IsStandingIdle(unit) && !HasCurrentOrder(unit) && LearnedEffect<PostFighters>(unit.Side) is PostFighters rule
                && DistanceToEdge(post, unit.Position) > rule.Reach && TryFindPostSpot(unit, post, rule.Reach, out Vector3 point))
            {
                _postSpots.Add(point);
                unit.Queue.Append(new QueuedOrder(UnitOrderKind.AttackMove, point, EntityId.None, Definitions.Rules.CombatStoppingDistance));
            }
        }

        if (isAny || _buildings.Exists(building => building.KnowHow.Posted > 0))
        {
            CountPosts();
        }
    }

    /// <summary>
    /// The nearest spot beside <paramref name="post"/> where nobody stands or is going, so that those with a post there don't push each other away. While all are taken, whoever is far off comes near
    /// and waits there.
    /// </summary>
    private bool TryFindPostSpot(UnitState unit, BuildingState post, float reach, out Vector3 point)
    {
        float radius = RadiusOf(unit);
        CollectNearbyUnits(unit, post.Position, radius + (post.Footprint.Length() / 2f), counts: null);
        float angle = PreferredAngle(unit.Position, post.Position);
        for (float standoff = radius + Definitions.Rules.StepAsideClearance; standoff < reach; standoff += (2f * radius) + Definitions.Rules.StepAsideClearance)
        {
            for (int i = 0; i < Definitions.Rules.StepAsideAngleSteps; i++)
            {
                Vector3 direction = Direction(angle, i, Definitions.Rules.StepAsideAngleSteps);
                Vector3 beside = ProjectRayToBoxEdge(post.Position, post.Footprint.X / 2f, post.Footprint.Y / 2f, direction) + (direction * standoff);
                if (IsFree(beside, radius, _postSpots) && IsBodyClear(beside, radius) && unit.Mover.TryValidateDestination(this, beside, out point, out _, StepAsideOnNavMesh)
                    && UnitMover.FlatDistance(point, beside) <= StepAsideOnNavMesh)
                {
                    return true;
                }
            }
        }

        point = unit.Position;
        return DistanceToEdge(post, unit.Position) > 2f * reach && TryPlanWalkTo(unit, post, out point, out _);
    }

    private void CountPosts()
    {
        foreach (BuildingState building in _buildings)
        {
            if (PostPlacesOf(building) > 0 && CountPostedAt(building.Id) is int count && count != building.KnowHow.Posted)
            {
                building.KnowHow.Posted = count;
                SizeTrays(building);
            }
        }
    }

    /// <summary>What the In-tray of <paramref name="building"/> should hold for the fighters with a post there: for each a full Magazine and a full Pack.</summary>
    private List<GoodAmount> PostNeedsOf(BuildingState building)
    {
        List<GoodAmount> needs = [];
        if (building.KnowHow.Posted == 0 || !ServesPosts(Definitions.GetBuilding(building.Definition)))
        {
            return needs;
        }

        foreach (UnitState unit in EveryUnit())
        {
            if (unit.Post == building.Id && unit.IsAlive)
            {
                if (WeaponGoodOf(unit) is DefinitionId shot)
                {
                    needs.Add(new GoodAmount(shot, unit.Weapon!.MagazineCapacity));
                }

                if (FedBy(unit) is (PackState pack, UpkeepRecord food))
                {
                    needs.Add(new GoodAmount(food.Good, pack.MostMeals));
                }
            }
        }

        return needs;
    }

    /// <summary>How much of <paramref name="good"/> fighters can take out of <paramref name="building"/>.</summary>
    private int SupplyIn(LocalStores stores, BuildingState building, DefinitionId good) =>
        stores.SupplyAt(building.Id, good, withInTray: ServesPosts(Definitions.GetBuilding(building.Definition)));

    private int TakeSupplyFrom(LocalStores stores, EntityId building, DefinitionId good, int most) =>
        stores.TakeSupply(building, good, most, withInTray: _buildingsById.TryGetValue(building, out BuildingState? at) && ServesPosts(Definitions.GetBuilding(at.Definition)));

    /// <summary>What <paramref name="unit"/> uses up in this tick where another would use up <paramref name="amount"/>.</summary>
    private int UsedAtPost(UnitState unit, int amount) => unit.Post.IsNone || LearnedEffect<PostFighters>(unit.Side) is not PostFighters rule ? amount
        : (int)(((_tick + 1) * amount * rule.EatsPercent / 100) - (_tick * amount * rule.EatsPercent / 100));

    /// <summary>An enemy hit <paramref name="building"/>, which counts once that attack is over and it still stands.</summary>
    private static void NoteAttacked(BuildingState building) => building.KnowHow.WasAttacked = true;

    /// <summary>True for a <paramref name="place"/> outside the circle of every HQ of <paramref name="side"/>.</summary>
    private bool IsFarFromHome(SideId side, System.Numerics.Vector3 place) =>
        !_buildings.Exists(hq => hq.Side == side && IsHq(hq) && UnitMover.FlatDistance(hq.Position, place) <= Mode.Stores!.DepotReach);

    /// <summary>Counts each building outside the circle of an HQ of <paramref name="side"/> that has just held out against an attack.</summary>
    private void LookForHeldPlaces(SideId side)
    {
        foreach (BuildingState building in WantsDeed(side, DeedKind.HoldFarPlace) ? _buildings : [])
        {
            if (building.Side != side || !building.KnowHow.WasAttacked || building.SecondsSinceLastDamage < Definitions.Rules.RecoveryDelaySeconds)
            {
                continue;
            }

            building.KnowHow.WasAttacked = false;
            if (building.IsAlive && IsFarFromHome(side, building.Position))
            {
                NoteDeed(side, DeedKind.HoldFarPlace, of: building.Id.Value, what: building.Id.Value);
            }
        }
    }
}
