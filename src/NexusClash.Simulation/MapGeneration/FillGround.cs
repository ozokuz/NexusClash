using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>What a fill has to leave alone on one Map, however often it is laid: the ground that stays open and the places a path has to lead to.</summary>
internal sealed class FillGround
{
    /// <summary>Round spots that stay open, with how far.</summary>
    public List<(Vector3 Center, float Radius)> Clearings { get; } = [];

    /// <summary>Squares and rectangles that stay open.</summary>
    public List<GroundRect> Kept { get; } = [];

    /// <summary>Where a path has to lead: any corner of the grid within reach of one of these will do.</summary>
    public List<Errand> Errands { get; } = [];

    /// <summary>The corners of the grid a Unit can pass before anything grows (<see cref="GroundDistanceField"/>).</summary>
    public bool[] Clear { get; }

    /// <summary>The pairs of HQs with ways between them: a ring through all of them, the shortest there is.</summary>
    public IReadOnlyList<(int From, int To)> Ring { get; }

    /// <param name="Center">The middle of it.</param>
    /// <param name="Size">X by Z, in metres.</param>
    /// <param name="Reach">How far from its edge will do, in metres.</param>
    /// <param name="IsFaced">True when the path has to come to the middle of a side, not only to a corner.</param>
    public readonly record struct Errand(Vector3 Center, Vector2 Size, float Reach, bool IsFaced = false);

    /// <summary>The path to an open place comes right up to its edge: with a tree between them nobody would get onto it.</summary>
    public static Errand ErrandTo(ReservedPlace place) => new(place.Position, place.Size, 0f, IsFaced: place.WayRound == 0f);

    public static Errand ErrandTo(Vector3 landing) => new(landing, Vector2.Zero, MapTerrain.CellSize);

    public FillGround(MapDraft draft)
    {
        MapTerrain terrain = draft.Terrain;
        MapGenerationRules rules = draft.Rules;
        FillLayoutRules layout = rules.FillLayout;
        Vector3[] deposits = [.. draft.Clusters.SelectMany(cluster => cluster.Deposits)];
        float half = SimMath.Max(rules.DepositFootprint.X, rules.DepositFootprint.Y) * 0.5f;
        List<GroundRect> solids = [.. deposits.Select(deposit => GroundRect.Around(deposit, rules.DepositFootprint))];
        foreach (GeneratedCluster cluster in draft.Clusters)
        {
            float site = (rules.RawResources.FirstOrDefault(raw => raw.Good == cluster.Good)?.SiteCells ?? 0) * MapTerrain.CellSize * 0.5f;
            foreach (Vector3 deposit in cluster.Deposits)
            {
                Clearings.Add((deposit, SimMath.Max(half, site) + layout.DepositClearing));
                Errands.Add(new Errand(deposit, rules.DepositFootprint, rules.InteractionReach));
                if (site > 0f)
                {
                    // The corners of a site reach out of the round clearing, and nothing may touch them.
                    Kept.Add(GroundRect.Around(deposit, new Vector2(2f * (site + MapTerrain.CellSize))));
                }
            }

            if (StationRoom.Nearest(terrain, rules, cluster.Deposits, deposits, cell => !draft.IsReserved(terrain.CellCenter(cell), rules.StationFootprint.X * 0.5f, rules.StationFootprint.Y * 0.5f)) is Vector3 station)
            {
                Kept.Add(GroundRect.Around(station, rules.StationFootprint + new Vector2(2f * layout.StationClearing)));
                Errands.Add(new Errand(station, rules.StationFootprint, 0f));
            }
        }

        foreach (ReservedPlace place in draft.Reserved)
        {
            // Houses, wagons and more come to stand on open places as well, so no way leads across one either.
            bool isShut = place.Use == rules.ClosedRamp?.Use;
            // The house of a people fills its place but for a strip, which trees all round it would shut in.
            float round = rules.Reserved.Any(set => set.IsLast && set.Use == place.Use) ? SimMath.Max(place.WayRound, MapTerrain.CellSize) : place.WayRound;
            Kept.Add(GroundRect.Around(place.Position, place.Size + new Vector2(2f * (round + layout.PlaceClearing))));
            solids.Add(GroundRect.Around(place.Position, place.Size));
            if (!isShut)
            {
                Errands.Add(ErrandTo(place));
            }
        }

        foreach (MapRamp ramp in terrain.Ramps)
        {
            Vector2 size = new Vector2(ramp.SizeX, ramp.SizeZ) * MapTerrain.CellSize;
            Kept.Add(new GroundRect(terrain.Origin + (new Vector2(ramp.MinX, ramp.MinZ) * MapTerrain.CellSize) - new Vector2(layout.RampClearing), size + new Vector2(2f * layout.RampClearing)));
            Errands.Add(ErrandTo(ramp.BottomLanding(terrain)));
            Errands.Add(ErrandTo(ramp.TopLanding(terrain)));
        }

        if (rules.MiddleRoom is MiddleRoomRules room && room.FindSpot(draft) is Vector3 middle)
        {
            Vector2 size = new((room.Cells + (2 * room.ClearCells)) * MapTerrain.CellSize);
            Kept.Add(GroundRect.Around(middle, size));
            Errands.Add(new Errand(middle, new Vector2(room.Cells * MapTerrain.CellSize), rules.InteractionReach));
        }

        Clear = GroundDistanceField.ClearCorners(terrain, solids);
        Ring = RingOf(draft);
    }

    /// <summary>The shortest round through all HQs. Two are one pair, and three have only one.</summary>
    private static (int, int)[] RingOf(MapDraft draft)
    {
        int count = draft.HqCells.Count;
        if (count == 2)
        {
            return [(0, 1)];
        }

        if (count == 3)
        {
            return [(0, 1), (1, 2), (0, 2)];
        }

        int[][] rounds = [[0, 1, 2, 3], [0, 1, 3, 2], [0, 2, 1, 3]];
        int[] best = rounds.MinBy(round => Enumerable.Range(0, 4).Sum(i => (long)draft.HqFields[round[i]].CostAt(draft.HqCells[round[(i + 1) % 4]])))!;
        return [.. Enumerable.Range(0, 4).Select(i => (best[i], best[(i + 1) % 4]))];
    }
}
