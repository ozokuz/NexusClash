using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Matches;

/// <summary>What the Green Heart does to the Cover of other Glades: it grows back, or it thins.</summary>
public sealed partial class Match
{
    void IEventHost.GrowCovers(ContestResult result)
    {
        for (int i = 0; i < _glades.Count; i++)
        {
            GladeState glade = _glades[i];
            if (glade != result.Glade && glade.Gate.Count == 0 && CellToGrow(glade) is int cell)
            {
                glade.PutBack(cell);
                foreach (bool[]? known in glade.KnownCuts)
                {
                    if (known != null)
                    {
                        known[cell] = false;
                    }
                }

                foreach (GladeLane lane in glade.Lanes)
                {
                    if (lane.Cells.IndexOf(cell) is >= 0 and int at && at < lane.Next)
                    {
                        (lane.Next, lane.Work) = (at, 0);
                    }
                }

                PushCover(i);
            }
        }
    }

    /// <summary>The cell cleared last on which the Cover can stand again: nobody is there, nothing keeps the lane shut, and an open Glade still has a way in without it. Null for none.</summary>
    private int? CellToGrow(GladeState glade)
    {
        for (int i = glade.Cuts.Count - 1; i >= glade.ShutCuts; i--)
        {
            int cell = glade.Cuts[i];
            if (glade.Screen.IsOfRing(cell) && (!glade.IsOpen || HasWayIn(glade.Screen, each => each == cell || glade.Screen[each])) && !IsAnybodyOn(glade, cell))
            {
                return cell;
            }
        }

        return null;
    }

    private bool IsAnybodyOn(GladeState glade, int cell)
    {
        NavFootprint ground = GroundOf(glade, cell);
        return _units.Exists(unit => unit.IsAlive && IsAtGround(unit, ground)) || _piles.Exists(pile => glade.Screen.CellAt(pile.Position) == cell);
    }

    void IEventHost.ThinCovers(ContestResult result, int cells, int within)
    {
        if (result.Glade is not GladeState heart)
        {
            return;
        }

        SideId by = result.Winners.FirstOrDefault(SideId.Neutral);
        float reach = within * BuildGrid.CellSize;
        for (int i = 0; i < _glades.Count; i++)
        {
            GladeState glade = _glades[i];
            if (glade.Gate.Count > 0 || (within > 0 && SimMath.DistanceSquared(glade.Position, heart.Position) > reach * reach))
            {
                continue;
            }

            int before = glade.Cuts.Count;
            for (int cell = 0; cell < glade.Screen.Count; cell++)
            {
                if (glade.Screen[cell] && !glade.Screen.IsWithinRing(cell, cells))
                {
                    ((IGladeHost)this).Clear(glade, cell);
                }
            }

            if (glade.Cuts.Count > before)
            {
                PushCover(i);
                if (!glade.IsOpen && HasWayIn(glade.Screen, cell => glade.Screen[cell]))
                {
                    OpenGlade(glade, by);
                }
            }
        }

        TellEverybody(ForbiddenNewsKind.CoversThinned, by, heart, amount: cells);
    }
}
