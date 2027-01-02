using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>What will stand near the middle of a Map: so many cells along x and z, with so many open ones all round.</summary>
public sealed record MiddleRoomRules(int Cells, int ClearCells)
{
    private static readonly DefinitionId _use = new("middle_room");

    private const string NoRoom = "There is no room near the middle of the Map.";

    /// <summary>Keeps the room free before anything else of the Map stands, where it is made of islands: the one in the middle is the only ground there, and everybody wants it.</summary>
    internal static bool TryTake(MapDraft draft, MapRandom random, out MapFailure failure)
    {
        failure = MapFailure.None;
        if (draft.Rules.TimedLand?.Land.Islands == null || draft.Rules.MiddleRoom is not MiddleRoomRules room)
        {
            return true;
        }

        if (room.FindSpot(draft) is not Vector3 spot || !IsNearMiddle(draft, spot))
        {
            failure = NoRoom;
            return false;
        }

        draft.MiddleSet = draft.NextReservedSet;
        draft.Reserve([new ReservedPlace(_use, draft.NextReservedSet, PlaceSharing.Everyone, [.. draft.Sides], spot, new Vector2((room.Cells + (2 * room.ClearCells)) * MapTerrain.CellSize))]);
        return true;
    }

    /// <summary>Gives a Map up that has so many places kept free that no room is left near its middle. One without closed places takes what there is, as it always did.</summary>
    internal static bool TryKeep(MapDraft draft, MapRandom random, out MapFailure failure)
    {
        failure = MapFailure.None;
        if (draft.MiddleSet is int taken)
        {
            draft.Release(taken);
            return true;
        }

        if (!draft.NeedsClosed || draft.Rules.MiddleRoom is not MiddleRoomRules room)
        {
            return true;
        }

        if (room.FindSpot(draft) is Vector3 spot && IsNearMiddle(draft, spot))
        {
            return true;
        }

        failure = NoRoom;
        return false;
    }

    private static bool IsNearMiddle(MapDraft draft, Vector3 spot)
    {
        MapTerrain terrain = draft.Terrain;
        Vector2 middle = terrain.Origin + (new Vector2(terrain.CellsX, terrain.CellsZ) * MapTerrain.CellSize * 0.5f);
        return Vector2.Distance(new Vector2(spot.X, spot.Z), middle) * 1000f <= terrain.CellsX * MapTerrain.CellSize * draft.Rules.MiddleRoomPerMille;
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
