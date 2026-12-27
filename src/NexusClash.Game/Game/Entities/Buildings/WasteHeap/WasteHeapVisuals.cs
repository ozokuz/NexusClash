using Godot;
using NexusClash.Data;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Goods;

namespace NexusClash.Entities.Buildings.WasteHeap;

/// <summary>What lies on a marked cell, authored in waste_heap.tscn: a heap in the colour of its waste that grows with it. An empty one is only four pegs and low boards.</summary>
public sealed partial class WasteHeapVisuals : Node
{
    [Export] private Node3D _load = null!;

    /// <summary>The mesh that takes the colour of the waste.</summary>
    [Export] private MeshInstance3D _mesh = null!;

    /// <summary>How high and wide the first load lies, as a share of a full heap.</summary>
    [Export] private float _leastSize = 0.35f;

    private Vector3 _fullSize;

    /// <summary>How much of its room the heap fills, 0 to 1.</summary>
    public float Fill { get; private set; }

    public override void _Ready() => _fullSize = _load.Scale;

    public void Show(ValueList<StoreView> stores, int room, MatchGoods goods)
    {
        Fill = 0f;
        foreach (StoreView store in stores)
        {
            if (store.Role != StoreRole.Heap || store.Held.IsEmpty)
            {
                continue;
            }

            foreach (GoodAmount held in store.Held)
            {
                Fill = Mathf.Clamp(held.Amount / (float)Mathf.Max(1, room), 0f, 1f);
                if (_mesh.MaterialOverride is StandardMaterial3D tint)
                {
                    tint.AlbedoColor = goods.Find(held.Good)?.BarColor ?? Colors.White;
                }
            }
        }

        _load.Visible = Fill > 0f;
        _load.Scale = _fullSize * Mathf.Lerp(_leastSize, 1f, Mathf.Sqrt(Fill));
    }
}
