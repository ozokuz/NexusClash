using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Parcels;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Goods;

namespace NexusClash.Entities.Buildings;

/// <summary>
/// The Goods that really lie in a building, on pallets along its front, authored in goods_pallets.tscn: the In-tray's on its left and the
/// Out-tray's on its right, so an empty pallet on the left is a hungry building and a full one on the right is one nobody collects from.
/// A Depot and a Construction site fill the whole front. A pallet holds one Good, as parcels of its kind in its colour, one for every few Goods.
/// </summary>
public sealed partial class GoodsPallets : Node3D
{
    private const string ScenePath = "res://Game/Entities/Buildings/goods_pallets.tscn";
    private const int ParcelsPerLayer = 4;

    [Export] private MultiMeshInstance3D _pallets = null!;
    [Export] private PackedScene _pallet = null!;

    /// <summary>The library with a child for each <see cref="ParcelKind"/>, made of meshes.</summary>
    [Export] private PackedScene _parcels = null!;

    /// <summary>Takes the colour of each parcel.</summary>
    [Export] private Material _tint = null!;

    /// <summary>How many Goods one parcel stands for.</summary>
    [Export] private int _goodsPerParcel = 3;
    [Export] private int _mostLayers = 3;

    /// <summary>The width of a pallet with the gap to the next.</summary>
    [Export] private float _pitch = 0.95f;
    [Export] private float _parcelScale = 1.25f;

    /// <summary>How far apart parcels stand on a pallet.</summary>
    [Export] private float _parcelPitch = 0.39f;
    [Export] private float _palletHeight = 0.12f;

    /// <summary>How far in front of the building's edge the middle of a pallet is.</summary>
    [Export] private float _inFront = 0.45f;

    private readonly Dictionary<ParcelKind, List<MultiMeshInstance3D>> _drawn = [];
    private ValueList<StoreView> _shown = [];

    /// <summary>How many parcels of each Good lie here now, in the order of the pallets.</summary>
    public IReadOnlyList<(DefinitionId Good, int Parcels)> Stacks { get; private set; } = [];

    public static GoodsPallets Create(Node3D building)
    {
        GoodsPallets pallets = ResourceCache.Load<PackedScene>(ScenePath).Instantiate<GoodsPallets>();
        pallets._pallets.Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = ModelMeshes.Of(pallets._pallet) };
        building.AddChild(pallets);
        return pallets;
    }

    /// <summary>True when <paramref name="stores"/> are what it drew last, so there is nothing to do.</summary>
    public bool IsShowing(ValueList<StoreView> stores) => stores.Equals(_shown);

    /// <summary>Shows <paramref name="stores"/> in front of a building of <paramref name="footprint"/>. It does nothing while they stay the same.</summary>
    public void Show(ValueList<StoreView> stores, Vector2 footprint, MatchGoods goods)
    {
        if (IsShowing(stores))
        {
            return;
        }

        _shown = stores;
        int places = Mathf.Max(2, Mathf.FloorToInt(footprint.X / _pitch));
        static bool IsOnTheRight(StoreView store) => store.Role is StoreRole.OutTray or StoreRole.Bill;
        bool hasBothSides = stores.Any(IsOnTheRight) && !stores.All(IsOnTheRight);
        List<(int Place, DefinitionId Good, int Parcels)> stacks = [];
        foreach (StoreView store in stores)
        {
            int room = hasBothSides ? places / 2 : places;
            DefinitionId[] shown = [.. goods.ButPapers.Where(good => store.Held[good] > 0 || (store.Limits[good] > 0 && store.Role != StoreRole.Depot)).Concat(MatchGoods.PapersIn(store.Held)).OrderByDescending(good => store.Held[good]).Take(room)];
            for (int i = 0; i < shown.Length; i++)
            {
                int place = IsOnTheRight(store) ? places - 1 - i : i;
                stacks.Add((place, shown[i], Mathf.Min(Mathf.CeilToInt(store.Held[shown[i]] / (float)_goodsPerParcel), ParcelsPerLayer * _mostLayers)));
            }
        }

        Stacks = [.. stacks.Select(stack => (stack.Good, stack.Parcels))];
        _pallets.Multimesh.InstanceCount = stacks.Count;
        Dictionary<ParcelKind, List<(Transform3D At, Color Tint)>> parcels = [];
        for (int i = 0; i < stacks.Count; i++)
        {
            (int place, DefinitionId good, int count) = stacks[i];
            Vector3 at = new((place - ((places - 1) * 0.5f)) * _pitch, 0f, (footprint.Y * 0.5f) + _inFront);
            _pallets.Multimesh.SetInstanceTransform(i, new Transform3D(Basis.Identity, at));
            GoodDefinition? look = goods.Find(good);
            ParcelKind kind = look?.Parcel ?? ParcelKind.Crate;
            if (!parcels.TryGetValue(kind, out List<(Transform3D, Color)>? ofKind))
            {
                parcels.Add(kind, ofKind = []);
            }

            float layer = HeightOf(kind) * _parcelScale;
            for (int j = 0; j < count; j++)
            {
                float step = _parcelPitch * 0.5f;
                Vector3 onPallet = new(j % 2 == 0 ? -step : step, _palletHeight + (layer * (j / ParcelsPerLayer)), j % ParcelsPerLayer < 2 ? step : -step);
                ofKind.Add((new Transform3D(Basis.Identity.Scaled(Vector3.One * _parcelScale), at + onPallet), look?.BarColor ?? Colors.White));
            }
        }

        foreach ((ParcelKind kind, List<MultiMeshInstance3D> meshes) in _drawn)
        {
            List<(Transform3D At, Color Tint)> ofKind = parcels.GetValueOrDefault(kind) ?? [];
            foreach (MultiMesh mesh in meshes.Select(each => each.Multimesh))
            {
                mesh.InstanceCount = ofKind.Count;
                for (int i = 0; i < ofKind.Count; i++)
                {
                    mesh.SetInstanceTransform(i, ofKind[i].At);
                    mesh.SetInstanceColor(i, ofKind[i].Tint);
                }
            }
        }
    }

    /// <summary>How high a parcel of <paramref name="kind"/> is, unscaled; the first of a kind here also makes what draws them.</summary>
    private float HeightOf(ParcelKind kind)
    {
        if (!_drawn.TryGetValue(kind, out List<MultiMeshInstance3D>? meshes))
        {
            meshes = MakeMeshes(kind);
            _drawn.Add(kind, meshes);
        }

        return meshes.Max(each => each.Multimesh.Mesh.GetAabb().End.Y);
    }

    private List<MultiMeshInstance3D> MakeMeshes(ParcelKind kind)
    {
        List<MultiMeshInstance3D> made = [];
        foreach ((string name, Mesh mesh, bool isTinted) in ParcelMeshes.Of(_parcels, kind))
        {
            MultiMeshInstance3D drawn = new()
            {
                Name = $"{kind}{name}",
                Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = mesh },
                MaterialOverride = isTinted ? _tint : null,
            };
            AddChild(drawn);
            made.Add(drawn);
        }

        return made;
    }
}
