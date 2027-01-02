using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Cover;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Bot;

/// <summary>Where it is warm enough to build, and where one more fire warms most, in a world where cold buildings freeze shut.</summary>
internal sealed partial class BotPlacementPlanner
{
    /// <summary>True where a building of the Side, one under construction too, or a hot spring warms <paramref name="place"/> or will. A fire that is out counts: it only wants fuel.</summary>
    public bool IsWarmAt(BotWorld w, Vector3 place) => w.Match.Environment.Warmth is not WarmthRecord warmth || w.Match.IsCovered(warmth.Kind, place, w.Side)
        || w.Buildings.Any(building => building.IsAlive && !building.IsDeconstructing && WarmReachOf(w.Match.Definitions.GetBuilding(building.Definition), warmth) is > 0f and float reach
            && Gap(place, building.Position, building.Footprint) <= reach);

    /// <summary>Places <paramref name="fire"/> beside the first of <paramref name="cold"/> that has room for one: where it warms most of them, and of those places the one nearest the HQ.</summary>
    public bool TryPlaceFire(BotWorld w, BuildingRecord fire, List<BuildingState> cold)
    {
        float reach = WarmReachOf(fire, w.Match.Environment.Warmth!);
        Vector2 footprint = w.Footprint(fire.Id);
        foreach (BuildingState first in cold)
        {
            List<(PlacementCheck Site, int Warmed, float Meters, bool Clears)> sites = [];
            _tried.Clear();
            float near = (SimMath.Max(first.Footprint.X, first.Footprint.Y) + SimMath.Max(footprint.X, footprint.Y)) * 0.5f;
            for (float from = near + 1f; from < near + reach; from += 2f)
            {
                for (int s = 0; s < RingAngleSteps; s++)
                {
                    BuildPlacement cells = w.GridPlacementNear(fire.Id, BotWorld.OnRing(first.Position, BotWorld.GetAlternatingRingAngle(0f, s, RingAngleSteps), from));
                    if (!_tried.Add(cells))
                    {
                        continue;
                    }

                    PlacementCheck open = w.CheckPlacement(fire.Id, cells);
                    PlacementCheck site = open.IsValid ? open : w.CheckPlacement(fire.Id, cells, mayClear: true);
                    int warmed = site.IsValid ? cold.Count(building => Gap(building.Position, site.Position, footprint) <= reach) : 0;
                    if (warmed > 0 && !IsSpotThreatenedByVisibleEnemy(w, site.Position, w.Tuning.PlacementThreatRadius))
                    {
                        sites.Add((site, warmed, BotWorld.HorizontalDistance(w.RequiredHq.Position, site.Position), !open.IsValid));
                    }
                }
            }

            // A stable sort: equal places keep the order of the rings.
            if (sites.OrderBy(site => site.Clears).ThenByDescending(site => site.Warmed).ThenBy(site => site.Meters).Take(w.Tuning.NeighbourSitesTried)
                .Any(site => (site.Clears || !ClosesAnyoneIn(w, fire.Id, site.Site.Placement, site.Site.Position)) && w.PlaceBuilding(fire.Id, site.Site.Placement).Applied))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Places <paramref name="type"/> where its edge is within <paramref name="reach"/> of <paramref name="place"/>, as near to it as there is room; false when there is none.</summary>
    public bool TryPlaceWithin(BotWorld w, DefinitionId type, Vector3 place, float reach)
    {
        Vector2 footprint = w.Footprint(type);
        _tried.Clear();
        for (float from = 0f; from <= reach; from += 1f)
        {
            for (int s = 0; s < RingAngleSteps; s++)
            {
                BuildPlacement cells = w.GridPlacementNear(type, BotWorld.OnRing(place, BotWorld.GetAlternatingRingAngle(0f, s, RingAngleSteps), from));
                if (_tried.Add(cells) && w.CheckPlacement(type, cells) is { IsValid: true } site && Gap(place, site.Position, footprint) <= reach
                    && !IsSpotThreatenedByVisibleEnemy(w, site.Position, w.Tuning.PlacementThreatRadius) && !ClosesAnyoneIn(w, type, site.Placement, site.Position) && w.PlaceBuilding(type, cells).Applied)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static float WarmReachOf(BuildingRecord building, WarmthRecord warmth) => ReachOf(building, warmth.Kind);

    /// <summary>How far around itself <paramref name="building"/> gives cover of <paramref name="kind"/>, in metres; 0 for none.</summary>
    internal static float ReachOf(BuildingRecord building, DefinitionId kind)
    {
        float reach = 0f;
        foreach (CoverRecord cover in building.Covers)
        {
            reach = cover.Kind == kind && cover.Shape == CoverShape.Around ? SimMath.Max(reach, cover.Reach) : reach;
        }

        return reach;
    }

    /// <summary>How far <paramref name="place"/> is from the edge of what stands at <paramref name="center"/>, in metres.</summary>
    internal static float Gap(Vector3 place, Vector3 center, Vector2 footprint) => BotWorld.HorizontalDistance(place, Match.ClosestEdgePoint(center, footprint, place));
}
