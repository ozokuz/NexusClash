using System.Collections.Generic;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;

namespace NexusClash.Entities.Parcels;

/// <summary>What a Unit carries from store to store, as one parcel in front of its chest in the colour of the Good, authored in carried_load.tscn.</summary>
public sealed partial class CarriedLoad : Node3D
{
    private const string ScenePath = "res://Game/Entities/Parcels/carried_load.tscn";

    /// <summary>Every Unit with the same Good shares a material, so the renderer draws them together.</summary>
    private static readonly Dictionary<Color, StandardMaterial3D> _tints = [];

    [Export] private PackedScene _parcels = null!;
    [Export] private StandardMaterial3D _tint = null!;

    /// <summary>The part of a parcel that takes the Good's colour, and what is round it on some.</summary>
    [Export] private MeshInstance3D _goods = null!;
    [Export] private MeshInstance3D _body = null!;

    /// <summary>The Good that is drawn; none with empty hands.</summary>
    public DefinitionId? Good { get; private set; }

    public static CarriedLoad Create(Node3D unit)
    {
        CarriedLoad load = ResourceCache.Load<PackedScene>(ScenePath).Instantiate<CarriedLoad>();
        unit.AddChild(load);
        return load;
    }

    /// <summary>Shows a parcel of <paramref name="good"/>, or nothing for null.</summary>
    public void Show(DefinitionId? good, MatchGoods goods)
    {
        if (good == Good)
        {
            return;
        }

        Good = good;
        Visible = good != null;
        if (good is not { } carried)
        {
            return;
        }

        GoodDefinition? look = goods.Find(carried);
        _body.Mesh = null;
        foreach ((string _, Mesh mesh, bool isTinted) in ParcelMeshes.Of(_parcels, look?.Parcel ?? ParcelKind.Crate))
        {
            (isTinted ? _goods : _body).Mesh = mesh;
        }

        _goods.MaterialOverride = TintOf(look?.BarColor ?? Colors.White);
    }

    private StandardMaterial3D TintOf(Color color)
    {
        if (!_tints.TryGetValue(color, out StandardMaterial3D? tint))
        {
            tint = (StandardMaterial3D)_tint.Duplicate();
            tint.AlbedoColor = color;
            _tints.Add(color, tint);
        }

        return tint;
    }
}
