using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Simulation.Views;
using NexusClash.World.Environments;

namespace NexusClash.Entities.Buildings;

/// <summary>
/// The snow on a building and the ice on one that froze shut, in a world that has any (<see cref="EnvironmentLook.RoofSnow"/>). A warm roof carries a little, a cold one much. The colour
/// of its Side, its lamps and its Goods stay bare, so that whose it is and whether it is at work show as everywhere.
/// </summary>
public sealed class RoofSnow
{
    /// <summary>How much of a roof the snow covers: as a rule, in the cold, and on a building that is frozen shut.</summary>
    private const float Usual = 0.44f;
    private const float InTheCold = 0.62f;
    private const float FrozenShut = 0.85f;

    /// <summary>How far apart what grows out of the foot of a frozen building is, in metres, and how far from its corners it ends.</summary>
    private const float FootSpacing = 1.7f;

    private static readonly string[] _bare = ["Lamp", "Goods"];
    private static readonly StringName _snow = "snow";
    private static readonly StringName _ice = "ice";
    private static readonly StringName _base = "base";

    private readonly Node3D _building;
    private readonly Node3D _visuals;
    private readonly MeshInstance3D?[] _ofSide;
    private readonly bool _isBare;
    private readonly EnvironmentLook _look;
    private readonly List<MeshInstance3D> _covered = [];
    private Node3D? _foot;
    private bool _isCold;

    /// <param name="ofSide">The parts in the colour of the building's Side.</param>
    /// <param name="isBare">True for a building without snow, which still shows that it froze shut.</param>
    public RoofSnow(Node3D building, Node3D visuals, MeshInstance3D?[] ofSide, EnvironmentLook look, bool isBare)
    {
        ArgumentNullException.ThrowIfNull(look);
        (_building, _visuals, _ofSide, _look, _isBare) = (building, visuals, ofSide, look, isBare);
        if (!isBare)
        {
            Cover();
            Tell();
        }
    }

    /// <summary>True while ice grows out of its foot.</summary>
    public bool IsFrozen => _foot != null;

    /// <summary>The parts with snow or ice on them.</summary>
    public IReadOnlyList<MeshInstance3D> Covered => _covered;

    public void Show(BuildingConditionFlags conditions, Vector2 footprint)
    {
        bool isFrozen = conditions.HasFlag(BuildingConditionFlags.Frozen);
        bool isCold = conditions.HasFlag(BuildingConditionFlags.Cold);
        if (isFrozen == IsFrozen && isCold == _isCold)
        {
            return;
        }

        _isCold = isCold;
        if (isFrozen && !IsFrozen)
        {
            _foot = FootOf(footprint);
            _building.AddChild(_foot);
        }
        else if (!isFrozen)
        {
            _foot?.QueueFree();
            _foot = null;
        }

        if (_covered.Count == 0 && isFrozen)
        {
            Cover();
        }

        Tell();
    }

    private void Cover()
    {
        foreach (MeshInstance3D part in _visuals.FindChildren("*", nameof(MeshInstance3D), recursive: true, owned: false).OfType<MeshInstance3D>())
        {
            if (!_ofSide.Contains(part) && !_bare.Contains(part.Name.ToString()))
            {
                part.MaterialOverlay = _look.RoofSnow;
                _covered.Add(part);
            }
        }
    }

    private void Tell()
    {
        float snow = _isBare ? 0f : IsFrozen ? FrozenShut : _isCold ? InTheCold : Usual;
        foreach (MeshInstance3D part in _covered.Where(GodotObject.IsInstanceValid))
        {
            part.SetInstanceShaderParameter(_snow, snow);
            part.SetInstanceShaderParameter(_ice, IsFrozen ? 1f : 0f);
            part.SetInstanceShaderParameter(_base, _building.Position.Y);
        }
    }

    /// <summary>Ice along all four sides, a little different from piece to piece.</summary>
    private Node3D FootOf(Vector2 footprint)
    {
        Node3D foot = new() { Name = "FrozenFoot" };
        for (int side = 0; side < 4 && _look.FrozenFoot != null; side++)
        {
            (float along, float away) = side % 2 == 0 ? (footprint.X, footprint.Y) : (footprint.Y, footprint.X);
            int count = Math.Max(1, Mathf.RoundToInt(along / FootSpacing));
            Basis turned = new(Vector3.Up, side * Mathf.Pi / 2f);
            for (int i = 0; i < count; i++)
            {
                Node3D piece = _look.FrozenFoot.Instantiate<Node3D>();
                float size = 0.75f + (((i * 5) + (side * 3)) % 4 * 0.13f);
                piece.Transform = new Transform3D(
                    turned.Scaled(Vector3.One * size),
                    turned * new Vector3(((i + 0.5f) / count * along) - (along * 0.5f), 0f, (away * 0.5f) - 0.12f));
                foot.AddChild(piece);
            }
        }

        return foot;
    }
}
