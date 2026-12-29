using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World;

namespace NexusClash.Systems.Construction;

/// <summary>The piece of the Build grid under the ghost of a building.</summary>
public sealed partial class BuildingPlacementController
{
    private readonly List<BuildGridOverlayCell> _overlayCells = [];
    private BuildGridOverlay? _gridOverlay;

    /// <summary>The Build grid drawn under the ghost (null when not placing). For verifiers.</summary>
    public BuildGridOverlay? GridOverlay => _gridOverlay;

    /// <summary>
    /// Draws the Build grid round the checked placement: the footprint's cells and a ring of one cell
    /// round them, each tinted by whether that cell alone is free for <paramref name="side"/>.
    /// </summary>
    private void ShowGridOverlay(MatchController? match, SideId side)
    {
        if (_gridOverlay == null || match?.Config == null || !match.IsInitialized)
        {
            _gridOverlay?.Hide();
            return;
        }

        BuildGrid grid = match.Simulation?.BuildGrid ?? BuildGrid.For(match.StartSettings());
        MapTerrain? terrain = match.Map?.Terrain;
        Vector2I footprintCells = match.Config.Buildings.Find(_activeBuildingType)?.FootprintCells ?? Vector2I.One;
        (int cellsX, int cellsZ) = BuildGrid.CellsOf(footprintCells.X, footprintCells.Y, _rotation);
        BuildPlacement placement = _lastValidation.Placement;
        _overlayCells.Clear();
        for (int z = placement.GridZ - 1; z <= placement.GridZ + cellsZ; z++)
        {
            for (int x = placement.GridX - 1; x <= placement.GridX + cellsX; x++)
            {
                System.Numerics.Vector3 center = grid.CellCenter(x, z);
                if (terrain != null)
                {
                    center = terrain.OnGround(center);
                }

                bool isFootprint = x >= placement.GridX && x < placement.GridX + cellsX && z >= placement.GridZ && z < placement.GridZ + cellsZ;
                // The building may reach the edge of the wood where a cell of it alone lies too deep.
                PlacementRejection cell = BuildingPlacementService.CheckCell(side, _activeBuildingType, x, z, match);
                bool isFree = cell == PlacementRejection.None || (cell == PlacementRejection.NoWayThere && _lastValidation.Reason != PlacementRejection.NoWayThere);
                _overlayCells.Add(new BuildGridOverlayCell(center.ToGodot(), isFootprint, isFree));
            }
        }

        _gridOverlay.Show(_overlayCells);
    }
}
