using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Roads;

namespace NexusClash.Simulation.Matches;

/// <summary>Ways that come out of Glades: straight through one on the Map, and shorter ones for Survey parties.</summary>
public sealed partial class Match
{
    /// <summary>The ways of Survey parties, in the order they were made.</summary>
    private readonly List<SurveyWay> _surveyWays = [];

    void IEventHost.OpenWay(ContestResult result, SideId side, OpenWay open)
    {
        if (result.Glade is not GladeState glade || glade.HasWay || _roads is not RoadNetwork roads)
        {
            return;
        }

        GladeWay way = new(glade.Position, glade.Screen.Cells);
        glade.HasWay = true;

        // One end of the way is where the gate of an Old wall is: whoever opened it before, nobody shuts it across the way.
        glade.IsGateBroken |= glade.Gate.Count > 0;
        foreach (int cell in way.CellsOf())
        {
            if (glade.Screen[cell])
            {
                ((IGladeHost)this).Clear(glade, cell);
            }
        }

        PushCover(_glades.IndexOf(glade));

        // Whoever sees it done gives no Order for the gate any more, not even in this tick.
        LookIntoGlade(glade);
        for (int along = 0; along < way.Cells; along++)
        {
            LayFound(roads, way.At(along), open.Road);
        }

        foreach (int step in new[] { -1, 1 })
        {
            int first = step < 0 ? -1 : way.Cells;
            for (int i = 0; i < open.Beyond && RoadCellAt(way.At(first + (i * step))) is >= 0 and int cell && IsRoadGroundFree(roads, cell); i++)
            {
                LayFound(roads, way.At(first + (i * step)), open.Road);
            }
        }

        if (open.Gate is DefinitionId gate)
        {
            PutGate(side, Definitions.GetBuilding(gate), glade, way);
        }
    }

    /// <summary>Lays a road for nobody in particular, unless one is there.</summary>
    private void LayFound(RoadNetwork roads, Vector3 at, RoadKind kind)
    {
        if (RoadCellAt(at) is >= 0 and int cell && roads.At(cell).Kind == RoadKind.None)
        {
            roads.Set(cell, RoadCell.Of(kind));
        }
    }

    private bool CoverStandsOn(Vector3 at) => _screens.Exists(screen => screen.CellAt(at) is >= 0 and int cell && screen[cell]);

    /// <summary>Within the Cover on the side away from the HQ of <paramref name="side"/>, so that nobody gets round it.</summary>
    private void PutGate(SideId side, BuildingRecord gate, GladeState glade, GladeWay way)
    {
        int deep = glade.Screen.Ring / 2;
        (Vector3 near, Vector3 far) = (way.At(deep), way.At(way.Cells - 1 - deep));
        Vector3 home = HqPlaceOf(side);
        Vector3 at = SimMath.DistanceSquared(near, home) > SimMath.DistanceSquared(far, home) ? near : far;
        CreateBuilding(side, gate, BuildGrid.Near(gate, at, way.RunsAlongX ? BuildRotation.Deg90 : BuildRotation.Deg0), underConstruction: false);
    }

    void IEventHost.ShortenSurveys(SideId side, ShortenSurveys way) => _surveyWays.Add(new SurveyWay(side, way.PerMille, way.Toll));

    /// <summary>The way a Survey party of <paramref name="side"/> takes now, with what it pays there: the fastest of its Team, else the fastest of a rival that it can pay; null for none.</summary>
    internal (SurveyWay Way, Credits Toll)? SurveyWayOf(SideId side)
    {
        (SurveyWay Way, Credits Toll)? best = null;
        foreach (SurveyWay way in _surveyWays)
        {
            bool isOwn = AreAllies(way.Side, side);
            Credits toll = isOwn ? default : Credits.Of(way.Toll);
            bool isOpen = !IsOutOfPlay(way.Side) && (isOwn || (way.Toll > 0 && BooksOf(side) is SideBooks books && books.Credits >= toll));
            if (isOpen && (best is not (SurveyWay Way, Credits Toll) other || (isOwn, way.PerMille).CompareTo((other.Toll == default, other.Way.PerMille)) > 0))
            {
                best = (way, toll);
            }
        }

        return best;
    }

    /// <summary>Has a Survey party of <paramref name="side"/> pay for the way it takes, and says how fast it goes there, in thousandths of its usual speed.</summary>
    private int TakeSurveyWay(SideId side)
    {
        if (SurveyWayOf(side) is not (SurveyWay way, Credits toll))
        {
            return SurveyParty.UsualPace;
        }

        if (toll > default(Credits))
        {
            PassCredits(BooksOf(side)!, BooksOf(way.Side)!, toll);
        }

        return way.PerMille;
    }

    /// <summary>How much faster than usual <paramref name="unit"/> goes because its Survey party has a shorter way.</summary>
    private float SurveyPaceOf(EntityId unit) => _surveyWays.Count > 0 && SurveyOf(unit) is SurveyParty party ? party.PerMille / (float)SurveyParty.UsualPace : 1f;
}
