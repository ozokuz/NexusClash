using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// How far the Bot's Workers walk from its HQ: the generated Map's ground path
/// (<see cref="GroundDistanceField"/>), which follows Ramps, never crosses a Cliff and goes around
/// Obstacles. The field is worked out once per HQ and kept by the Bot that asked, until a rock is blown up and the ground is another. Without a generated Map the straight line stands in.
/// </summary>
internal sealed class BotGroundPaths
{
    private readonly Dictionary<EntityId, GroundDistanceField> _fields = new();
    private readonly Dictionary<EntityId, BotFillGround> _filled = [];

    /// <summary>The ground round <paramref name="hq"/> as its Side knows it where a fill covers the land; null in every other match.</summary>
    public BotFillGround? FillRound(Match match, BuildingState hq)
    {
        if (!match.HasFills)
        {
            return null;
        }

        MapTerrain? terrain = match.Map?.Terrain;
        if (terrain != null && _ground != terrain)
        {
            _ground = terrain;
            _fields.Clear();
            _filled.Clear();
        }

        if (!_filled.TryGetValue(hq.Id, out BotFillGround? ground))
        {
            ground = new BotFillGround(match, hq, terrain ?? MapTerrain.CreateFlat(match.BuildGrid.CellsX, match.BuildGrid.CellsZ));
            _filled.Add(hq.Id, ground);
        }

        ground.Look();
        return ground;
    }

    /// <summary>Ground-path metres from <paramref name="hq"/> to <paramref name="point"/>; infinite when no path reaches it.</summary>
    public float FromHq(Match match, BuildingState hq, Vector3 point)
    {
        MapTerrain? terrain = match.Map?.Terrain;
        if (terrain == null)
        {
            return BotWorld.HorizontalDistance(hq.Position, point);
        }

        if (!terrain.TryWorldToCell(point, out int x, out int z))
        {
            return float.PositiveInfinity;
        }

        return (FillRound(match, hq)?.Open ?? FieldFor(terrain, hq)).MetersAt(terrain.Index(x, z));
    }

    /// <summary>
    /// Ground-path metres from <paramref name="hq"/> to where a Worker stands to use something with
    /// <paramref name="footprint"/> at <paramref name="center"/>; infinite when it can't get there.
    /// </summary>
    public float ApproachFromHq(Match match, BuildingState hq, Vector3 center, Vector2 footprint, float reach)
    {
        if (FillRound(match, hq) is BotFillGround filled)
        {
            return filled.Open.ApproachMeters(center, footprint, reach);
        }

        MapTerrain? terrain = match.Map?.Terrain;
        if (terrain == null)
        {
            return BotWorld.HorizontalDistance(hq.Position, center);
        }

        return FieldFor(terrain, hq).ApproachMeters(center, footprint, reach);
    }

    /// <summary>Forgets every field (a match restored to a keyframe may hold other HQs).</summary>
    public void Clear()
    {
        _fields.Clear();
        _filled.Clear();
    }

    private MapTerrain? _ground;

    private GroundDistanceField FieldFor(MapTerrain terrain, BuildingState hq)
    {
        if (_ground != terrain)
        {
            _ground = terrain;
            _fields.Clear();
        }

        if (!_fields.TryGetValue(hq.Id, out GroundDistanceField? field))
        {
            terrain.TryWorldToCell(hq.Position, out int x, out int z);
            field = GroundDistanceField.From(terrain, terrain.Index(x, z));
            _fields.Add(hq.Id, field);
        }

        return field;
    }
}
