using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Peoples;

/// <summary>A river without water from one edge of the Map to the other, authored in dry_river.tscn: tiles of its bed on the ground, and in one Storm the water above them.</summary>
public sealed partial class DryRiver : Node3D
{
    /// <summary>The tiles, each a scene with one mesh of 1 x 1 m: the first for most of the bed.</summary>
    [Export] private PackedScene[] _beds = [];
    [Export] private PackedScene _water = null!;

    /// <summary>One in how many tiles is another one than the first.</summary>
    [Export] private int _otherEvery = 7;

    private MultiMeshInstance3D? _flood;

    /// <summary>True while the water is there.</summary>
    public bool IsBack
    {
        get => _flood?.Visible == true;
        set => _flood?.SetVisible(value);
    }

    public int Tiles { get; private set; }

    public void Lay(RiverView river, MatchController match)
    {
        ArgumentNullException.ThrowIfNull(river);
        ArgumentNullException.ThrowIfNull(match);
        Vector3 from = river.From.ToGodot();
        Vector3 along = (river.To.ToGodot() - from) with { Y = 0f };
        int length = Mathf.FloorToInt(along.Length());
        int width = Mathf.RoundToInt(river.Width);
        along = along.Normalized();
        Vector3 aside = new(along.Z, 0f, -along.X);
        Basis turn = new(aside, Vector3.Up, along);
        List<Transform3D> all = [];
        List<Transform3D>[] beds = new List<Transform3D>[_beds.Length];
        for (int i = 0; i < beds.Length; i++)
        {
            beds[i] = [];
        }

        for (int step = 0; step < length; step++)
        {
            for (int row = 0; row < width; row++)
            {
                Vector3 at = match.OnGround(from + (along * (step + 0.5f)) + (aside * (row + 0.5f - (width * 0.5f))));
                Transform3D tile = new(turn, at);
                int kind = beds.Length > 1 && ((step * 31) + (row * 17)) % _otherEvery == 0 ? 1 + (step % (beds.Length - 1)) : 0;
                beds[kind].Add(tile);
                all.Add(tile);
            }
        }

        for (int i = 0; i < beds.Length; i++)
        {
            Spread(_beds[i], beds[i]);
        }

        _flood = Spread(_water, all);
        _flood.Visible = false;
        Tiles = all.Count;
    }

    /// <summary>Many of the one mesh of <paramref name="scene"/> cost one draw call for each of its materials.</summary>
    private MultiMeshInstance3D Spread(PackedScene scene, List<Transform3D> places)
    {
        Node model = scene.Instantiate();
        Mesh mesh = ((MeshInstance3D)model.FindChildren("*", nameof(MeshInstance3D), owned: false)[0]).Mesh;
        model.QueueFree();
        MultiMesh tiles = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = places.Count };
        for (int i = 0; i < places.Count; i++)
        {
            tiles.SetInstanceTransform(i, places[i]);
        }

        MultiMeshInstance3D shown = new() { Multimesh = tiles, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(shown);
        return shown;
    }
}
