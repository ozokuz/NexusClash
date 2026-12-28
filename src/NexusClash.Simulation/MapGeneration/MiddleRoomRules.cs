using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>What will stand near the middle of a Map: so many cells along x and z, with so many open ones all round.</summary>
public sealed record MiddleRoomRules(int Cells, int ClearCells)
{
    /// <summary>Gives a Map up that has so many places kept free that no room is left near its middle. One without closed places takes what there is, as it always did.</summary>
    internal static bool TryKeep(MapDraft draft, MapRandom random, out MapFailure failure)
    {
        failure = MapFailure.None;
        if (!draft.NeedsClosed || draft.Rules.MiddleRoom is not MiddleRoomRules room)
        {
            return true;
        }

        MapTerrain terrain = draft.Terrain;
        Vector2 middle = terrain.Origin + (new Vector2(terrain.CellsX, terrain.CellsZ) * MapTerrain.CellSize * 0.5f);
        if (room.FindSpot(draft) is Vector3 spot
            && Vector2.Distance(new Vector2(spot.X, spot.Z), middle) * 1000f <= terrain.CellsX * MapTerrain.CellSize * draft.Rules.MiddleRoomPerMille)
        {
            return true;
        }

        failure = "There is no room near the middle of the Map.";
        return false;
    }

    /// <summary>Where it will stand on the Map of <paramref name="draft"/>: the match looks for the same spot; null where none has room.</summary>
    internal Vector3? FindSpot(MapDraft draft)
    {
        NavFootprint[] taken =
        [
            .. draft.Sides.Select(side => new NavFootprint(draft.HqPosition(side), draft.Rules.HqFootprint)),
            .. draft.Clusters.SelectMany(cluster => cluster.Deposits).Select(deposit => new NavFootprint(deposit, draft.Rules.DepositFootprint)),
            .. draft.Reserved.Select(place => place.Footprint),
        ];
        return Exchange.FindSpot(draft.Terrain, draft.Obstacles, this, draft.Rules.RampBuildClearance, taken);
    }
}
