using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Buildings;

/// <summary>
/// The ground that the viewer's Team is about to clear, by its <see cref="MatchView"/> alone: what its Clear Orders are for, its Construction sites with the ways to them, its stakes and its planned roads.
/// A Spectator is on no Team, so there is none for one.
/// </summary>
public sealed class GroundToClear
{
    private readonly ValueList<ClearOrderView> _orders;
    private readonly ValueList<RoadPlanView> _plans;
    private readonly List<NavFootprint> _sites = [];
    private readonly List<EntityId> _ways = [];
    private readonly HashSet<int> _planned;
    private readonly BuildGrid _grid;
    private readonly float _padding;

    private GroundToClear(MatchView view, MatchDefinitions definitions, MatchStartSettings settings, SideId side)
    {
        EnvironmentRecord world = definitions.WorldOf(settings);
        TeamId? team = view.SideOf(side)?.Team;
        bool IsCleared(SideId owner, DefinitionId building) =>
            view.SideOf(owner)?.Team == team && Match.IsClearedFor(world, definitions.GetBuilding(building), PlacementPurpose.Site);
        _orders = view.ClearOrders;
        _plans = view.Roads?.Plans ?? [];
        _planned = [.. _plans.Select(plan => plan.Cell)];
        _grid = BuildGrid.For(settings);
        _padding = definitions.Rules.PlacementDepositClearancePadding;
        foreach (BuildingView building in view.Buildings)
        {
            if (building.IsUnderConstruction == true && IsCleared(building.Side, building.Definition))
            {
                _sites.Add(new NavFootprint(building.Position, building.Footprint));
                _ways.AddRange(building.Way);
            }
        }

        foreach (StakeView stake in view.Land?.Stakes ?? [])
        {
            if (stake.Building is DefinitionId planned && IsCleared(stake.Side, planned))
            {
                _sites.Add(new NavFootprint(stake.Position, stake.Footprint));
            }
        }
    }

    /// <summary>What <paramref name="view"/> tells; null for a Spectator and in a world without a fill.</summary>
    public static GroundToClear? Of(MatchView view, MatchDefinitions definitions, MatchStartSettings settings)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(definitions);
        return view.Viewer.Side is SideId side && definitions.WorldOf(settings).Fills.Count > 0 ? new GroundToClear(view, definitions, settings, side) : null;
    }

    public bool IsEmpty => _orders.Count == 0 && _planned.Count == 0 && _sites.Count == 0;

    /// <summary>True for a piece of a fill on that ground.</summary>
    public bool Holds(DepositView piece)
    {
        ArgumentNullException.ThrowIfNull(piece);
        return piece.Fill != null
            && (_ways.Contains(piece.Id)
                || _orders.Any(order => order.IsFor(piece))
                || _sites.Exists(site => Match.IsInWayOf(site, piece.Position, piece.Footprint, _padding))
                || (_planned.Count > 0 && RoadGround.CellsUnder(_grid, new NavFootprint(piece.Position, piece.Footprint)).Any(_planned.Contains)));
    }

    /// <summary>True when <paramref name="other"/> is the same ground.</summary>
    public bool IsSameAs(GroundToClear? other) => other != null && _orders.Equals(other._orders) && _plans.Equals(other._plans) && _sites.SequenceEqual(other._sites) && _ways.SequenceEqual(other._ways);
}
