using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Statecraft;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Free ports (<see cref="OpenPorts"/>): a Market Post whose circle is at peace. Who is in it can neither be hurt nor robbed by anybody nor do that to others, its owner no less than the rest. Of
/// buildings only the Market Post itself has that peace: whatever else stands in the circle can still be shot at from outside. A Storm asks nobody. What others trade there is in Match.PortDeals.cs.
/// </summary>
public sealed partial class Match
{
    private readonly List<PortState> _ports = [];

    /// <summary>Every open port, in the order they opened.</summary>
    internal IReadOnlyList<PortState> Ports => _ports;

    internal PortState? PortAt(EntityId building) => _ports.Count == 0 ? null : _ports.Find(port => port.Building == building);

    /// <summary>True for a place inside the circle of a port. In an arena Heroes fight each other there too: they came for that, and nobody else is hurt.</summary>
    private bool IsInPort(Vector3 at)
    {
        if (_ports.Count == 0 || IsInArena(at))
        {
            return false;
        }

        foreach (PortState port in _ports)
        {
            if (_buildingsById.TryGetValue(port.Building, out BuildingState? post) && UnitMover.FlatDistance(at, post.Position) <= port.Reach)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True for whoever nobody can hurt or rob where they are: a Unit or a Cart in the circle of a port, and the port itself.</summary>
    private bool IsAtPeace(EntityId target) => _ports.Count > 0
        && (_buildingsById.ContainsKey(target) ? PortAt(target) != null : TryGetTarget(target, out TargetShape shape) && IsInPort(shape.Center));

    /// <summary>True when <paramref name="source"/> does no harm to <paramref name="target"/>, as one of them is in a port. What the rules themselves do comes from nobody and goes on.</summary>
    private bool IsKeptByPort(EntityId source, EntityId target) =>
        _ports.Count > 0 && !source.IsNone && (IsAtPeace(target) || (TryGetTarget(source, out TargetShape from) && IsInPort(from.Center)));

    /// <summary>True for an enemy of <paramref name="side"/> that can be hit where it is.</summary>
    private bool CanHarm(SideId side, UnitState unit) => unit.CanBeHit && !AreAllies(unit.Side, side) && !IsInPort(unit.Position);

    private OrderRejection SetPort(SideId issuer, EntityId target, bool opens)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, target, out BuildingState? post);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        if (LearnedEffect<OpenPorts>(issuer) is not OpenPorts rule)
        {
            return OrderRejection.NeedsTechnology;
        }

        if (!Definitions.GetBuilding(post!.Definition).IsMarketPost)
        {
            return OrderRejection.NeedsMarketPost;
        }

        if (opens == (PortAt(target) != null))
        {
            return OrderRejection.AlreadySet;
        }

        if (!post.IsOperational)
        {
            return OrderRejection.NotOperational;
        }

        // Nobody shuts a fight out, and nobody lets one in on their guests.
        if (_units.Exists(unit => unit.IsAlive && unit.DrawsFire && unit.Side != SideId.Neutral && !AreAllies(unit.Side, issuer) && UnitMover.FlatDistance(unit.Position, post.Position) <= rule.Reach)
            || (opens && post.Hp < post.MaxHp && post.SecondsSinceLastDamage < rule.QuietSeconds))
        {
            return OrderRejection.FightersAtPort;
        }

        if (opens)
        {
            _ports.Add(new PortState { Building = target, Reach = rule.Reach });
            NoteStatecraft(issuer, post.Position, StatecraftNewsKind.PortOpened);
        }
        else
        {
            ClosePort(PortAt(target)!, issuer, post.Position);
        }

        return OrderRejection.None;
    }

    /// <summary>Others trade there no more, and what they brought lies there until their Carts fetch it.</summary>
    private void ClosePort(PortState port, SideId owner, Vector3 at)
    {
        _ports.Remove(port);
        foreach (DealState deal in _offers?.Deals.ToArray() ?? [])
        {
            if (deal is { IsAtPort: true, End: null } && deal.Place == port.Building)
            {
                CallOff(_offers!, deal, DealEnd.PlaceLost, null);
            }
        }

        NoteStatecraft(owner, at, StatecraftNewsKind.PortClosed);
    }

    /// <summary><paramref name="building"/> leaves the match or has another owner, who opens no port by taking one.</summary>
    private void ClosePortAt(BuildingState building)
    {
        if (PortAt(building.Id) is PortState port)
        {
            ClosePort(port, building.Side, building.Position);
        }
    }

    private void NoteStatecraft(SideId side, Vector3 at, StatecraftNewsKind what, SideId? other = null, DefinitionId? about = null) =>
        _tickEvents.Add(new StatecraftNews(_tick, side, at, what, other, about));

    private void WalkPorts(IStateWalker walker) => WalkList(walker, _ports, port =>
    {
        PortState walked = port ?? new PortState();
        walked.Walk(walker);
        return walked;
    });
}
