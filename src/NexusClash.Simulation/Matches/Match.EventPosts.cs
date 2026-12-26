using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>Workers that are sent to a spot of the open Map event and stay there (<see cref="IHasSpots"/>): at a stake, at a crate, or by a beast that walks. What being there does is up to the contest.</summary>
public sealed partial class Match
{
    /// <summary>How near its spot one has to stand, in metres: a few Workers of every Side fit.</summary>
    private const float SpotReach = 2.5f;

    /// <summary>How far one may be pushed from there, or its spot may move, before it walks again.</summary>
    private const float SpotSlack = 1f;

    /// <summary>In Unit id order.</summary>
    private readonly List<EventPost> _eventPosts = [];

    /// <summary>The spot of the open event that <paramref name="unit"/> was sent to; null when it does something else.</summary>
    internal EventPost? PostOf(EntityId unit)
    {
        int index = _eventPosts.FindIndex(post => post.Unit == unit);
        return index < 0 ? null : _eventPosts[index];
    }

    /// <summary>True while <paramref name="unit"/> does something for the open Map event.</summary>
    internal bool IsAtMapEvent(EntityId unit) => IsDelivering(unit) || (_eventPosts.Count > 0 && PostOf(unit) != null) || FetchOf(unit) != null;

    IReadOnlyList<EventPost> IEventHost.PostsAt(int spot) => _eventPosts.Exists(post => post.Spot == spot) ? [.. _eventPosts.Where(post => post.Spot == spot)] : [];

    IReadOnlyList<Vector3> IEventHost.Places => [.. _event!.Grounds.Select(ground => _eventGrounds[ground].Position)];

    bool IEventHost.EndsFair => _event!.Grounds.Count > 0 && _eventGrounds[_event.Grounds[^1]].Sharing == PlaceSharing.Everyone;

    private OrderOutcome SubmitAttend(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        if (rejection == OrderRejection.None)
        {
            rejection = _event is not { Contest: IHasSpots contest } || _event.Id != order.Target ? OrderRejection.EventNotOpen : contest.MayGoTo(this, issuer, order.Value);
        }

        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        UnitTally tally = new(tag, order.Kind);
        foreach (UnitState unit in units)
        {
            OrderRejection refused = SendToSpot(unit, (IHasSpots)_event!.Contest!, order.Value);
            if (refused == OrderRejection.None)
            {
                unit.Queue.Clear();
            }

            tally.Add(refused);
        }

        return tally.Outcome();
    }

    private OrderRejection SendToSpot(UnitState unit, IHasSpots contest, int spot)
    {
        if (unit.Gathering == null || unit.Hero != null)
        {
            return OrderRejection.OnlyWorkersThere;
        }

        if (PostOf(unit.Id)?.Spot == spot)
        {
            return OrderRejection.None;
        }

        if (contest.PlaceFor(this, new EventPost(unit.Id, unit.Side, spot, default, false)) is not Vector3 place || !TryPlanToSpot(unit, place, out Vector3 point, out Vector3[]? path))
        {
            return OrderRejection.DestinationUnreachable;
        }

        ClearOrders(unit);
        _eventPosts.Add(new EventPost(unit.Id, unit.Side, spot, place, false));
        _eventPosts.Sort((a, b) => a.Unit.CompareTo(b.Unit));
        WalkPlanned(unit, point, path);
        return OrderRejection.None;
    }

    private bool TryPlanToSpot(UnitState unit, Vector3 place, out Vector3 point, out Vector3[]? path)
    {
        point = unit.Position;
        path = null;
        return UnitMover.FlatDistance(unit.Position, place) <= SpotReach || TryFindInteractionPoint(unit, place, Vector2.Zero, SpotReach, out point, out path);
    }

    /// <summary>One tick of a Worker with a spot: it walks there, after a spot that moves too, and stays.</summary>
    private void TickPost(UnitState unit)
    {
        if (_eventPosts.Count == 0 || PostOf(unit.Id) is not EventPost post)
        {
            return;
        }

        if (_event?.Contest is not IHasSpots contest || contest.PlaceFor(this, post) is not Vector3 place)
        {
            FinishPost(unit);
            return;
        }

        float distance = UnitMover.FlatDistance(unit.Position, place);
        bool isThere = distance <= SpotReach || (post.IsThere && distance <= SpotReach + SpotSlack);
        bool isPlanned = UnitMover.FlatDistance(post.Place, place) <= SpotSlack;
        if (isThere)
        {
            if (!post.IsThere)
            {
                unit.Mover.Stop(this);
                unit.RepathCooldown = 0f;
            }

            SetPost(post with { Place = place, IsThere = true });
            return;
        }

        if (post.IsThere)
        {
            SetPost(post with { IsThere = false });
        }

        if ((unit.Mover.IsMoving && isPlanned) || unit.RepathCooldown > 0f)
        {
            return;
        }

        unit.RepathCooldown = Definitions.Rules.WorkerRepathSeconds;
        if (TryPlanToSpot(unit, place, out Vector3 point, out Vector3[]? path))
        {
            SetPost(post with { Place = place, IsThere = false });
            WalkPlanned(unit, point, path);
        }
        else
        {
            FinishPost(unit);
        }
    }

    private void SetPost(EventPost post) => _eventPosts[_eventPosts.FindIndex(each => each.Unit == post.Unit)] = post;

    /// <summary>Ends the stay of <paramref name="unit"/>, as it does something else from now on.</summary>
    private void DropPost(EntityId unit)
    {
        if (_eventPosts.Count > 0)
        {
            _eventPosts.RemoveAll(post => post.Unit == unit);
        }
    }

    private void FinishPost(UnitState unit)
    {
        DropPost(unit.Id);
        unit.Mover.Stop(this);
        if (unit.Queue.Count == 0)
        {
            SendHome(unit);
        }
    }

    /// <summary>Drops the posts of those who are gone.</summary>
    private void TickPosts() => _eventPosts.RemoveAll(post => !_unitsById.TryGetValue(post.Unit, out UnitState? unit) || !unit.IsAlive);

    private void EndPosts()
    {
        TickPosts();
        foreach (EventPost post in _eventPosts.ToArray())
        {
            FinishPost(_unitsById[post.Unit]);
        }
    }
}
