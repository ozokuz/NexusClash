using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Entities.Buildings.SoundingLine;

/// <summary>
/// The crew winds the weight up and lets it fall, and a marker stands on the ground over each buried Deposit that the viewer's Team has heard there. The markers don't belong to the building's
/// own place, so they hang under this node, which has none.
/// </summary>
public sealed partial class SoundingVisuals : KnowHowVisuals
{
    [Export] private Node3D _weight = null!;
    [Export] private Node3D _reel = null!;
    [Export] private PackedScene _markerScene = null!;

    /// <summary>How high the weight hangs before it falls and after, in metres, and how often the reel turns on the way up.</summary>
    [Export] private float _top = 0.9f;
    [Export] private float _bottom = 0.05f;
    [Export] private float _turns = 3f;

    private readonly Dictionary<int, Node3D> _markers = [];

    /// <summary>The markers that stand now, by <see cref="BuriedDeposit.Cell"/>.</summary>
    public IReadOnlyDictionary<int, Node3D> Markers => _markers;

    /// <summary>How far up the weight is, from 0 to 1.</summary>
    public float Lifted => Mathf.InverseLerp(_bottom, _top, _weight.Position.Y);

    protected override void Show(BuildingView building)
    {
        if (building.KnowHow?.Sounding is not SoundingView sounding)
        {
            return;
        }

        float lifted = sounding.Percent / 100f;
        _weight.Position = _weight.Position with { Y = Mathf.Lerp(_bottom, _top, lifted) };
        _reel.Rotation = new Vector3(-lifted * _turns * Mathf.Tau, 0f, 0f);
        Mark(building, sounding.Heard);
    }

    private void Mark(BuildingView building, IReadOnlyList<BuriedDeposit> heard)
    {
        foreach (int gone in _markers.Keys.Where(cell => heard.All(buried => buried.Cell != cell)).ToList())
        {
            _markers[gone].QueueFree();
            _markers.Remove(gone);
        }

        foreach (BuriedDeposit buried in heard)
        {
            if (_markers.ContainsKey(buried.Cell))
            {
                continue;
            }

            Node3D marker = _markerScene.Instantiate<Node3D>();
            AddChild(marker);
            marker.GlobalPosition = buried.Position.ToGodot();
            Paint(marker, "Goods", Match!.Config.Goods.Find(buried.Good)?.BarColor ?? Colors.White);
            if (marker.FindChild("SideColor", owned: false) is MeshInstance3D flag)
            {
                flag.MaterialOverride = SidePaletteResource.Default.Of(building.Side).BuildingMaterial;
            }

            _markers.Add(buried.Cell, marker);
        }
    }

    private static void Paint(Node marker, string part, Color color)
    {
        if (marker.FindChild(part, owned: false) is MeshInstance3D mesh && mesh.GetActiveMaterial(0) is StandardMaterial3D material)
        {
            var painted = (StandardMaterial3D)material.Duplicate();
            painted.AlbedoColor = color;
            mesh.MaterialOverride = painted;
        }
    }
}
