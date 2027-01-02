using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Finds places for buildings on a Map that is full of a fill, for stagings of worlds.</summary>
internal sealed class FreeGround(ArenaBuildResult arena)
{
    private readonly List<Rect2> _taken =
    [
        Around(arena.PlayerHq.GlobalPosition, arena.PlayerHq.FootprintSize),
        .. arena.MatchController.Simulation!.Deposits.Select(deposit => Around(deposit.Position.ToGodot(), new Vector2(deposit.Footprint.X, deposit.Footprint.Y).Max(Vector2.One * 1.6f))),
    ];

    /// <summary>The free place for so large a building nearest to <paramref name="wish"/>; null when there is none near.</summary>
    public Vector3? Near(Vector3 wish, Vector2 size)
    {
        MapTerrain terrain = arena.Map.Terrain;
        for (float far = 0f; far < 14f; far++)
        {
            for (int turn = 0; turn < 16; turn++)
            {
                Vector3 at = (wish + (Vector3.Right.Rotated(Vector3.Up, turn * Mathf.Tau / 16f) * far)).Round();
                Rect2 ground = Around(at, size + (Vector2.One * 1.2f));
                if (_taken.TrueForAll(other => !other.Intersects(ground)) && terrain.TryWorldToCell(at.ToNumerics(), out int x, out int z) && !terrain.IsWater(terrain.Index(x, z)))
                {
                    _taken.Add(ground);
                    return at;
                }
            }
        }

        return null;
    }

    private static Rect2 Around(Vector3 middle, Vector2 size) => new(new Vector2(middle.X, middle.Z) - (size * 0.5f), size);

    /// <summary>A place near <paramref name="wish"/> with no Deposit, pond, Glade or Obstacle, and without the pieces of fills that lay there.</summary>
    public static Vector3 Cleared(MatchController match, Vector3 wish, float reach)
    {
        MapTerrain terrain = match.Map!.Terrain;
        Vector2 half = (match.MapSize * 0.5f) - (Vector2.One * (reach + 2f));
        List<Vector3> taken =
        [
            .. Enumerable.Range(0, terrain.CellCount).Where(cell => terrain.IsWater(cell) || !terrain.IsWalkable(cell)).Select(cell => terrain.CellCenter(cell).ToGodot()),
            .. match.LastView!.Glades!.All.SelectMany(glade => Ring(glade.Position.ToGodot(), 6f)),
            .. match.LastView.Events!.Grounds.SelectMany(ground => Ring(ground.Position.ToGodot(), 4f)),
            .. match.Simulation!.Buildings.SelectMany(building => Ring(building.Position.ToGodot(), 3f)),
            .. match.Simulation.Deposits.Where(deposit => deposit.Fill == null).Select(deposit => deposit.Position.ToGodot()),
        ];
        float step = 4f;
        Vector3 best = Enumerable.Range(0, 1024).Select(i => new Vector3(((i % 32) - 16) * step, 0f, ((i / 32) - 16) * step)).Where(at => Mathf.Abs(at.X) < half.X && Mathf.Abs(at.Z) < half.Y)
            .MinBy(at => (taken.Count(place => Mathf.Max(Mathf.Abs(place.X - at.X), Mathf.Abs(place.Z - at.Z) * 1.3f) < reach) * 20f) + at.DistanceTo(wish));
        MatchStaging.ClearGround(match, best, reach * 0.8f);
        return best;

        static IEnumerable<Vector3> Ring(Vector3 middle, float radius) => Enumerable.Range(0, 8).Select(i => middle + (Vector3.Right.Rotated(Vector3.Up, i * Mathf.Tau / 8f) * radius)).Append(middle);
    }
}
