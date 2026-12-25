using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings;

/// <summary>
/// The Goods that really lie in a building, on pallets along its front, authored in goods_pallets.tscn: the In-tray's on its left and the
/// Out-tray's on its right, so an empty pallet on the left is a hungry building and a full one on the right is one nobody collects from.
/// A Depot and a Construction site fill the whole front. A pallet holds one Good, as crates in its colour, one for every few Goods.
/// </summary>
public sealed partial class GoodsPallets : Node3D
{
    private const string ScenePath = "res://Game/Entities/Buildings/goods_pallets.tscn";
    private const int CratesPerLayer = 4;

    [Export] private MultiMeshInstance3D _pallets = null!;
    [Export] private MultiMeshInstance3D _crates = null!;

    /// <summary>How many Goods one crate stands for.</summary>
    [Export] private int _goodsPerCrate = 3;
    [Export] private int _mostLayers = 3;

    /// <summary>The width of a pallet with the gap to the next.</summary>
    [Export] private float _pitch = 0.95f;
    [Export] private float _crateSize = 0.36f;
    [Export] private float _palletHeight = 0.12f;

    /// <summary>How far in front of the building's edge the middle of a pallet is.</summary>
    [Export] private float _inFront = 0.45f;

    private ValueList<StoreView> _shown = [];

    /// <summary>How many crates of each Good lie here now, in the order of the pallets.</summary>
    public IReadOnlyList<(DefinitionId Good, int Crates)> Stacks { get; private set; } = [];

    public static GoodsPallets Create(Node3D building)
    {
        GoodsPallets pallets = ResourceCache.Load<PackedScene>(ScenePath).Instantiate<GoodsPallets>();
        building.AddChild(pallets);
        return pallets;
    }

    /// <summary>Shows <paramref name="stores"/> in front of a building of <paramref name="footprint"/>. It does nothing while they stay the same.</summary>
    public void Show(ValueList<StoreView> stores, Vector2 footprint, MatchGoods goods)
    {
        if (stores.Equals(_shown))
        {
            return;
        }

        _shown = stores;
        int places = Mathf.Max(2, Mathf.FloorToInt(footprint.X / _pitch));
        bool hasBothTrays = stores.Any(store => store.Role == StoreRole.InTray) && stores.Any(store => store.Role == StoreRole.OutTray);
        List<(int Place, DefinitionId Good, int Crates)> stacks = [];
        foreach (StoreView store in stores)
        {
            int room = hasBothTrays ? places / 2 : places;
            DefinitionId[] shown = [.. goods.All.Where(good => store.Held[good] > 0 || store.Limits[good] > 0).OrderByDescending(good => store.Held[good]).Take(room)];
            for (int i = 0; i < shown.Length; i++)
            {
                int place = store.Role == StoreRole.OutTray ? places - 1 - i : i;
                stacks.Add((place, shown[i], Mathf.Min(Mathf.CeilToInt(store.Held[shown[i]] / (float)_goodsPerCrate), CratesPerLayer * _mostLayers)));
            }
        }

        Stacks = [.. stacks.Select(stack => (stack.Good, stack.Crates))];
        _pallets.Multimesh.InstanceCount = stacks.Count;
        _crates.Multimesh.InstanceCount = stacks.Sum(stack => stack.Crates);
        int crate = 0;
        for (int i = 0; i < stacks.Count; i++)
        {
            (int place, DefinitionId good, int crates) = stacks[i];
            Vector3 at = new((place - ((places - 1) * 0.5f)) * _pitch, 0f, (footprint.Y * 0.5f) + _inFront);
            _pallets.Multimesh.SetInstanceTransform(i, new Transform3D(Basis.Identity, at + new Vector3(0f, _palletHeight * 0.5f, 0f)));
            for (int j = 0; j < crates; j++, crate++)
            {
                float step = _crateSize * 0.53f;
                Vector3 onPallet = new(j % 2 == 0 ? -step : step, _palletHeight + (_crateSize * ((j / CratesPerLayer) + 0.5f)), j % CratesPerLayer < 2 ? step : -step);
                _crates.Multimesh.SetInstanceTransform(crate, new Transform3D(Basis.Identity.Scaled(Vector3.One * _crateSize), at + onPallet));
                _crates.Multimesh.SetInstanceColor(crate, goods.Find(good)?.BarColor ?? Colors.White);
            }
        }
    }
}
