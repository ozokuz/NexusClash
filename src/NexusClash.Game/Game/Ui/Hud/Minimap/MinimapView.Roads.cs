using System;
using Godot;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Ui.Hud.Minimap;

/// <summary>The roads the viewer knows, drawn into the terrain: every pixel a road runs through takes on the road's colour.</summary>
public sealed partial class MinimapView
{
    /// <summary>What a pixel's last visibility is set to for it to be drawn again.</summary>
    private const VisibilityState OutOfDate = unchecked((VisibilityState)(-1));

    private bool[] _pixelRoads = [];
    private RoadsView? _drawnRoads;

    /// <summary>Notes which pixels have a road now, and says whether any changed since the last look.</summary>
    private bool LookAtRoads()
    {
        RoadsView? roads = _match?.LastView?.Roads;
        if (roads == null || ReferenceEquals(roads, _drawnRoads) || (_drawnRoads != null && roads.Codes.SequenceEqual(_drawnRoads.Codes)))
        {
            return false;
        }

        _drawnRoads = roads;
        BuildGrid grid = BuildGrid.For(_match!.StartSettings());
        int side = _terrainCpuImage!.GetWidth();
        bool[] now = new bool[_pixelRoads.Length];
        for (int cell = 0; cell < roads.Codes.Length; cell++)
        {
            if (roads.Codes[cell] != 0)
            {
                Vector2 at = WorldToNormalizedMapPoint(grid.CellCenter(cell % roads.CellsX, cell / roads.CellsX).ToGodot());
                now[(Mathf.Clamp((int)((1f - at.Y) * side), 0, side - 1) * side) + Mathf.Clamp((int)(at.X * side), 0, side - 1)] = true;
            }
        }

        for (int pixel = 0; pixel < now.Length; pixel++)
        {
            if (now[pixel] != _pixelRoads[pixel])
            {
                _lastPixelVisibility![pixel] = OutOfDate;
            }
        }

        _pixelRoads = now;
        return true;
    }

    private Color RoadOver(Color ground, VisibilityState visibility) => visibility switch
    {
        VisibilityState.Visible => MapColor("visible_road"),
        VisibilityState.Explored => MapColor("explored_road"),
        _ => ground,
    };
}
