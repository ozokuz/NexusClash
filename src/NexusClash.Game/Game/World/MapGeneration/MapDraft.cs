using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Match;

namespace NexusClash.World.MapGeneration;

/// <summary>
/// The Map one generator attempt is building, handed from stage to stage. The outline stage makes
/// <see cref="Terrain"/>; later stages reshape it (<see cref="MapElevation"/>, Obstacles #105),
/// choose one HQ per Side and place Clusters. HQ distance fields are refreshed by <see cref="SetHqs"/>.
/// </summary>
public sealed class MapDraft
{
    private readonly List<GeneratedCluster> clusters = new();
    private readonly List<GeneratedObstacle> obstacles = new();
    private int[] hqCells = [];
    private GroundDistanceField[] hqFields = [];

    public MapDraft(MapSettings settings, MapGenerationRules rules, MapTerrain terrain)
    {
        Settings = settings;
        Rules = rules;
        Terrain = terrain;
    }

    public MapSettings Settings { get; }
    public MapGenerationRules Rules { get; }
    public MapTerrain Terrain { get; }

    /// <summary>Each Side's HQ cell, in Seat order; empty until <see cref="SetHqs"/>.</summary>
    public IReadOnlyList<int> HqCells => hqCells;

    /// <summary>The ground distance from each Side's HQ, in Seat order.</summary>
    public IReadOnlyList<GroundDistanceField> HqFields => hqFields;

    public bool HasHqs => hqCells.Length > 0;

    /// <summary>The Sides the Map is for, one per HQ, in Seat order.</summary>
    public IReadOnlyList<SideId> Sides => MatchFormats.Sides(Rules.Format);

    public IReadOnlyList<GeneratedCluster> Clusters => clusters;
    public IReadOnlyList<GeneratedObstacle> Obstacles => obstacles;

    /// <summary>
    /// Optional override of each cell's Elevation level (0 = base, higher = High ground), for
    /// authored test drafts. Null in generation, where <see cref="CellElevation"/> reads
    /// <see cref="MapTerrain.LevelAt(int)"/>.
    /// </summary>
    public Func<int, int>? CellElevationProvider { get; set; }

    /// <summary>Elevation level of <paramref name="cell"/>: the terrain's, unless <see cref="CellElevationProvider"/> overrides it.</summary>
    public int CellElevation(int cell) => CellElevationProvider?.Invoke(cell) ?? Terrain.LevelAt(cell);

    /// <summary>The centre of <paramref name="side"/>'s HQ cell, on the ground.</summary>
    public Vector3 HqPosition(SideId side) => Terrain.GroundPoint(HqCell(side));

    public int HqCell(SideId side) => hqCells[(int)side];

    public GroundDistanceField FieldFor(SideId side) => hqFields[(int)side];

    /// <summary>Sets every Side's HQ cell, in Seat order, and computes the ground distance from each.</summary>
    public void SetHqs(params int[] cells)
    {
        ArgumentNullException.ThrowIfNull(cells);
        hqCells = (int[])cells.Clone();
        RefreshHqFields();
    }

    /// <summary>Recomputes the HQ distance fields after a stage changed walkability.</summary>
    public void RefreshHqFields()
    {
        hqFields = new GroundDistanceField[hqCells.Length];
        for (int i = 0; i < hqCells.Length; i++)
        {
            hqFields[i] = GroundDistanceField.From(Terrain, hqCells[i]);
        }
    }

    public void AddCluster(GeneratedCluster cluster) => clusters.Add(cluster);
    public void AddObstacle(GeneratedObstacle obstacle) => obstacles.Add(obstacle);
}
