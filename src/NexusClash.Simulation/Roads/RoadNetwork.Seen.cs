using System;
using System.Linq;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Roads;

/// <summary>What each Team knows of the roads: as it last saw each cell.</summary>
public sealed partial class RoadNetwork
{
    private readonly System.Collections.Generic.Dictionary<int, (int Version, RoadsView View)> _views = [];

    /// <summary>The roads as Team <paramref name="team"/> last saw them.</summary>
    internal byte[] SeenBy(int team) => _seen[team];

    /// <summary>Has <paramref name="team"/> look at every road in its sight.</summary>
    internal void Look(TeamFog team)
    {
        byte[] seen = _seen[team.Team.Index];
        VisibilityState[] cells = team.MutableCells;
        bool changed = false;
        foreach (int cell in _touched)
        {
            if (seen[cell] != _codes[cell] && cells[cell] == VisibilityState.Visible)
            {
                seen[cell] = _codes[cell];
                changed = true;
            }
        }

        if (changed)
        {
            ViewVersion++;
        }
    }

    /// <summary>
    /// The roads for a view: those that Team <paramref name="team"/> has seen, or all when it is null, with what <paramref name="planners"/>
    /// have planned. The same object as last time under <paramref name="key"/> while nothing changed.
    /// </summary>
    internal RoadsView ViewFor(int? team, SideId[] planners, int key)
    {
        if (_views.TryGetValue(key, out (int Version, RoadsView View) known) && known.Version == ViewVersion)
        {
            return known.View;
        }

        byte[] codes = team is int index ? _seen[index] : _codes;
        RoadPlanView[] plans = [.. planners.SelectMany(side => PlansOf(side).Select(plan => new RoadPlanView(plan.Key, side, plan.Value.Becomes)))];
        RoadsView view = new(Grid.CellsX, Grid.CellsZ, codes.AsSpan().ToArray(), [.. plans]);
        _views[key] = (ViewVersion, view);
        return view;
    }
}
