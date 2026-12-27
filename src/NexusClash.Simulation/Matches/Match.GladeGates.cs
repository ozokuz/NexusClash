using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>Covers that aren't only in the way: those people walk over, and those with a gate that anybody can shut again.</summary>
public sealed partial class Match
{
    /// <summary>How far from the gate a Worker can shut it, in metres: at arm's length, and no tuning.</summary>
    private const float ShutReach = 0.8f;

    private ValueList<int> GateIn(DefinitionId cover, CoverScreen screen) =>
        GladeRules!.GetCover(cover).HasGate ? new GladeWay(screen.Position, screen.Cells).GateCells(screen.Ring) : [];

    /// <summary>The cells of the gate that still stand, those next to whoever opens it first.</summary>
    private static List<int> GateLane(GladeState glade, bool isFromInside)
    {
        List<int> cells = [.. glade.Gate.Where(cell => glade.Screen[cell])];
        if (isFromInside)
        {
            cells.Reverse();
        }

        return cells;
    }

    /// <summary>A Glade whose Cover carries people is open as soon as somebody of a Side is inside.</summary>
    private void OpenByWalkingIn(GladeState glade)
    {
        if (glade.IsOpen || GladeRules!.Survey != null || !GladeRules.GetCover(glade.Cover).CarriesPeople)
        {
            return;
        }

        foreach (UnitState unit in _units)
        {
            if (unit.IsAlive && unit.Side != SideId.Neutral && glade.Screen.CellAt(unit.Position) is >= 0 and int cell && glade.Screen.IsInside(cell))
            {
                OpenGlade(glade, unit.Side);
                return;
            }
        }
    }

    /// <summary>What <paramref name="side"/> believes of the gate of <paramref name="glade"/>, once it sees that it was shut again or broken.</summary>
    private void LookAtGate(GladeState glade, SideId side, bool[] known)
    {
        if (glade.IsGateBroken && !glade.IsGateBrokenTo(side) && glade.Gate.Any(cell => Fog.CellAt(side, glade.Screen.CenterOf(cell)) == VisibilityState.Visible))
        {
            glade.NoteGateBrokenTo(side);
        }

        if (glade.Gate.Count > 0 && glade.Screen[glade.Gate[0]] && !glade.IsGateBroken && glade.Gate.Any(cell => known[cell] && Fog.CellAt(side, glade.Screen.CenterOf(cell)) == VisibilityState.Visible))
        {
            NoteGate(glade, known, isOpen: false);
        }
    }

    private static void NoteGate(GladeState glade, bool[] known, bool isOpen)
    {
        foreach (int cell in glade.Gate)
        {
            known[cell] = isOpen;
        }
    }

    void IGladeHost.OpenGate(GladeState glade, SideId side)
    {
        OpenGateOf(glade);
        TellOfGate(glade, side, isOpen: true);
    }

    /// <summary>The Team of <paramref name="by"/> did it, so it knows without looking.</summary>
    private void TellOfGate(GladeState glade, SideId by, bool isOpen)
    {
        foreach (SideId side in _sides)
        {
            if (AreAllies(side, by))
            {
                NoteGate(glade, glade.KnownCuts[(int)side] ??= new bool[glade.Screen.Count], isOpen);
            }
        }
    }

    private static void OpenGateOf(GladeState glade)
    {
        foreach (int cell in glade.Gate.Where(cell => glade.Screen[cell]))
        {
            glade.Screen.Set(cell, false);
            glade.Cuts.Add(cell);
        }
    }

    private OrderOutcome SubmitShutGate(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        GladeState? glade = FindGlade(order.Target);
        if (rejection == OrderRejection.None)
        {
            rejection = glade == null || GladeRules!.Survey != null ? OrderRejection.InvalidOrder
                : !units.Exists(CanWorkAtGlade) ? OrderRejection.CannotWorkAtGlade
                : SendToShut(units.Where(CanWorkAtGlade).MinBy(unit => (SimMath.DistanceSquared(unit.Position, WayOf(glade).AtGate(0)), unit.Id.Value))!, glade);
        }

        return rejection == OrderRejection.None ? new OrderOutcome(tag, order.Kind, OrderRejection.None, Accepted: 1) : OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
    }

    private static GladeWay WayOf(GladeState glade) => new(glade.Position, glade.Screen.Cells);

    private OrderRejection SendToShut(UnitState unit, GladeState glade)
    {
        // By what its Side knows: who hasn't seen that a rival shut or opened the gate isn't told so.
        bool isKnownOpen = glade.KnownCuts[(int)unit.Side] is bool[] known && glade.Gate.Any(gone => known[gone]);
        if (glade.Gate.Count == 0 || glade.IsGateBrokenTo(unit.Side))
        {
            return OrderRejection.NoGateThere;
        }

        if (!isKnownOpen)
        {
            return OrderRejection.GateIsShut;
        }

        bool isInside = glade.Screen.CellAt(unit.Position) is >= 0 and int cell && glade.Screen.IsInside(cell);
        Vector3 spot = ShutSpot(glade, isInside);
        if (!TryValidateDestination(unit.Id, spot, out Vector3 point, out Vector3[]? path) || path == null)
        {
            return OrderRejection.DestinationUnreachable;
        }

        ClearOrders(unit);
        unit.Queue.Clear();
        _gladeErrands.Add(new GladeErrand(unit.Id, unit.Side, glade.Id, GladeErrandKind.Shut, isInside ? 1 : 0, 0, 0));
        _gladeErrands.Sort((a, b) => a.Unit.CompareTo(b.Unit));
        WalkPlanned(unit, point, path);
        return OrderRejection.None;
    }

    /// <summary>Where one stands to shut the gate: just clear of it, on the side one came from.</summary>
    private static Vector3 ShutSpot(GladeState glade, bool isInside) => WayOf(glade).AtGate(isInside ? glade.Screen.Ring : -1);

    /// <summary>One tick of a Worker that shuts a gate. It waits while anybody is in the way.</summary>
    private void TickShutting(UnitState unit, GladeErrand errand, GladeState glade)
    {
        if (!glade.Gate.Any(cell => Overlaps(GroundOf(glade, cell), unit.Position, ShutReach, ShutReach)))
        {
            if (!unit.Mover.IsMoving && unit.RepathCooldown <= 0f)
            {
                unit.RepathCooldown = Definitions.Rules.WorkerRepathSeconds;
                if (!TryValidateDestination(unit.Id, ShutSpot(glade, errand.Lane == 1), out Vector3 point, out Vector3[]? path) || path == null)
                {
                    FinishGladeErrand(unit);
                    return;
                }

                WalkPlanned(unit, point, path);
            }

            return;
        }

        // One that is still in it walks on.
        if (!glade.IsGateOpen)
        {
            unit.Mover.Stop(this);
            FinishGladeErrand(unit);
        }
        else if (!IsSomebodyInGate(glade))
        {
            unit.Mover.Stop(this);
            ShutGateOf(glade, unit.Side);
            FinishGladeErrand(unit);
        }
    }

    private bool IsSomebodyInGate(GladeState glade)
    {
        foreach (int cell in glade.Gate)
        {
            NavFootprint ground = GroundOf(glade, cell);
            if (_units.Exists(unit => unit.IsAlive && Overlaps(ground, unit.Position, unit.Radius * 0.5f, unit.Radius * 0.5f))
                || (_fleet != null && _fleet.Carts.Any(cart => Overlaps(ground, cart.Position, CartState.Length * 0.25f, CartState.Length * 0.25f))))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Puts the cells of the gate back. A road through it goes, as a leaf stands on it.</summary>
    private void ShutGateOf(GladeState glade, SideId by)
    {
        foreach (int cell in glade.Gate)
        {
            glade.PutBack(cell);
            if (_roads is not null && RoadCellAt(glade.Screen.CenterOf(cell)) is >= 0 and int road)
            {
                _roads.Set(road, default);
            }
        }

        TellOfGate(glade, by, isOpen: false);
        PushCover(_glades.IndexOf(glade));
    }
}
