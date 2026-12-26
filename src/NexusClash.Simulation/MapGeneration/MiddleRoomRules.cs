using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>What will stand near the middle of a Map: so many cells along x and z, with so many open ones all round.</summary>
public sealed record MiddleRoomRules(int Cells, int ClearCells)
{
    /// <summary>How far from the middle it may be, in thousandths of the width of the Map.</summary>
    private const int MostAwayPerMille = 240;

    /// <summary>Gives a Map up that has so many places kept free that no room is left near its middle. One without closed places takes what there is, as it always did.</summary>
    internal static bool TryKeep(MapDraft draft, MapRandom random, out MapFailure failure)
    {
        failure = MapFailure.None;
        if (!draft.NeedsClosed || draft.Rules.MiddleRoom is not MiddleRoomRules room)
        {
            return true;
        }

        NavFootprint[] taken =
        [
            .. draft.Sides.Select(side => new NavFootprint(draft.HqPosition(side), draft.Rules.HqFootprint)),
            .. draft.Clusters.SelectMany(cluster => cluster.Deposits).Select(deposit => new NavFootprint(deposit, draft.Rules.DepositFootprint)),
            .. draft.Reserved.Select(place => place.Footprint),
        ];
        MapTerrain terrain = draft.Terrain;
        Vector2 middle = terrain.Origin + (new Vector2(terrain.CellsX, terrain.CellsZ) * MapTerrain.CellSize * 0.5f);
        if (Exchange.FindSpot(terrain, draft.Obstacles, room, draft.Rules.RampBuildClearance, taken) is Vector3 spot
            && Vector2.Distance(new Vector2(spot.X, spot.Z), middle) * 1000f <= terrain.CellsX * MapTerrain.CellSize * MostAwayPerMille)
        {
            return true;
        }

        failure = "There is no room near the middle of the Map.";
        return false;
    }
}
