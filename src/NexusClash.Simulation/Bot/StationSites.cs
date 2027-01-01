using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Bot;

/// <summary>A place for a Station among the pieces of a fill.</summary>
/// <param name="Score">How good it is, in metres of way it is worth.</param>
/// <param name="SecondsToClear">How long one Worker clears its ground; 0 for open ground.</param>
/// <param name="Nearest">The piece nearest to it.</param>
internal readonly record struct StationSite(double Score, BuildPlacement Placement, Vector3 Position, float SecondsToClear, DepositState Nearest);

/// <summary>
/// Looks for places from which the Workers of a Station have many pieces of a fill in reach, by those its Side knows, not too far from the HQ. A Station beside a single Deposit of a
/// Cluster is looked for round that instead: a wood has hundreds of pieces, and which of them is nearest says little.
/// </summary>
internal static class StationSites
{
    /// <summary>How many cells lie between two places it looks at. It bounds the search, and no tuning.</summary>
    private const int Step = 2;

    /// <summary>How far apart the middles of a Station and a piece are for a Worker that needn't walk between them, in metres.</summary>
    private const float AtThePiece = 4f;

    private static readonly Comparer<StationSite> _bestFirst = Comparer<StationSite>.Create(static (a, b) =>
    {
        int byScore = b.Score.CompareTo(a.Score);
        int byX = byScore != 0 ? byScore : a.Placement.GridX.CompareTo(b.Placement.GridX);
        return byX != 0 ? byX : a.Placement.GridZ.CompareTo(b.Placement.GridZ);
    });

    /// <param name="mayClear">Looks at the ground under pieces instead of open ground.</param>
    /// <param name="isTaken">Tells the pieces that count for nothing, as another Station has them.</param>
    /// <param name="furthest">How far from the HQ, in metres on foot, a site may lie.</param>
    /// <returns>The best <paramref name="most"/> places, the best first. What the match says about them isn't asked.</returns>
    public static List<StationSite> Find(Match match, BotFillGround ground, BuildingState hq, BuildingRecord station, float workerReach, bool mayClear, System.Predicate<DepositState>? isTaken, float furthest, int most)
    {
        BotTuningRecord tuning = match.Definitions.BotTuning;
        HashSet<EntityId> supply = [];
        foreach (DepositState piece in ground.Standing)
        {
            if (!piece.IsLeftAlone && match.IsGatherable(piece) && station.GathersAt(piece.Good) && isTaken?.Invoke(piece) != true)
            {
                supply.Add(piece.Id);
            }
        }

        float nearest = float.PositiveInfinity;
        foreach ((float meters, DepositState piece) in ground.InReach)
        {
            if (supply.Contains(piece.Id))
            {
                nearest = meters;
                break;
            }
        }

        List<StationSite> sites = [];
        if (float.IsInfinity(nearest))
        {
            return sites;
        }

        // Where each Good has to be brought home from the Station, a long way costs more than once.
        float haul = match.Stores == null ? 1f : tuning.FillStationHaulWeight;

        // Beyond that nothing makes up for the way.
        float reach = SimMath.Min(furthest, nearest + tuning.FillStationMeters);
        MapTerrain terrain = match.Map?.Terrain ?? MapTerrain.CreateFlat(match.BuildGrid.CellsX, match.BuildGrid.CellsZ);
        Vector2 footprint = BuildGrid.FootprintOf(station, BuildRotation.Deg0);
        List<DepositState> below = [];
        List<(float Distance, DepositState Piece)> near = [];
        int steps = 1 + (2 * (int)(reach / (Step * BuildGrid.CellSize)));
        for (int row = 0; row < steps; row++)
        {
            for (int column = 0; column < steps; column++)
            {
                // From the HQ outwards, as a good place near it saves looking at those far off.
                (float x, float z) = (Offset(column), Offset(row));
                if ((x * x) + (z * z) > reach * reach || tuning.FillStationMeters - (SimMath.Sqrt((x * x) + (z * z)) * haul) < Floor())
                {
                    continue;
                }

                BuildPlacement placement = match.BuildGrid.Near(station, hq.Position + new Vector3(x, 0f, z));
                Vector3 center = match.BuildGrid.CenterOf(station, placement);
                if (!match.BuildGrid.Contains(station, placement) || !ground.TryFindOn(GroundRect.Around(center, footprint), below) || below.Count > 0 != mayClear)
                {
                    continue;
                }

                float way = mayClear || !terrain.TryWorldToCell(center, out int cellX, out int cellZ) ? ground.Open.ApproachMeters(center, footprint, workerReach) : ground.Open.MetersAt(terrain.Index(cellX, cellZ));
                float seconds = 0f;
                below.ForEach(piece => seconds += piece.Fill!.SecondsToRemove);
                float price = (way * haul) + (seconds * match.Definitions.Rules.ClearingMetersPerSecond);
                if (way <= reach && tuning.FillStationMeters - price >= Floor() && Worth(match, terrain, center, supply, below, near) is > 0d and double worth)
                {
                    StationSite site = new((worth * tuning.FillStationMeters) - price, placement, center, seconds, near[0].Piece);
                    int at = sites.BinarySearch(site, _bestFirst);
                    sites.Insert(at < 0 ? ~at : at, site);
                    sites.RemoveRange(SimMath.Min(most, sites.Count), SimMath.Max(0, sites.Count - most));
                }
            }
        }

        return sites;

        static float Offset(int step) => (step + 1) / 2 * (step % 2 == 0 ? 1 : -1) * Step * BuildGrid.CellSize;

        double Floor() => sites.Count < most ? double.NegativeInfinity : sites[^1].Score;
    }

    /// <summary>
    /// How fast the Workers of a Station at <paramref name="center"/> bring in what is enough for it, taking the nearest pieces first, as a share of how fast they would without any way to go. What there
    /// isn't enough of counts as nothing.
    /// </summary>
    private static double Worth(Match match, MapTerrain terrain, Vector3 center, HashSet<EntityId> supply, List<DepositState> below, List<(float Distance, DepositState Piece)> near)
    {
        near.Clear();
        int level = terrain.LevelAt(center);
        foreach (DepositState piece in match.DepositsRoundStation(center))
        {
            if (!supply.Contains(piece.Id))
            {
                continue;
            }

            float reach = match.Definitions.Rules.StationReachTo(piece.Fill);
            float distance = BotWorld.HorizontalSqrDistance(piece.Position, center);
            if (distance <= reach * reach && terrain.LevelAt(piece.Position) == level && !below.Contains(piece))
            {
                near.Add((SimMath.Sqrt(distance), piece));
            }
        }

        near.Sort(static (a, b) => a.Distance != b.Distance ? a.Distance.CompareTo(b.Distance) : a.Piece.Id.Value.CompareTo(b.Piece.Id.Value));
        float enough = match.Definitions.BotTuning.FillStationGoods;
        float amount = 0f;
        double pace = 0d;
        for (int i = 0; i < near.Count && amount < enough; i++)
        {
            (float distance, DepositState piece) = near[i];
            float taken = SimMath.Min(piece.MaxYield, enough - amount);
            amount += taken;
            pace += taken / (1d + (SimMath.Max(0f, distance - AtThePiece) / match.Definitions.Rules.StationReachTo(piece.Fill)));
        }

        return pace / enough;
    }
}
