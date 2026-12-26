using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings.Granary;

/// <summary>The sacks around a Granary, authored in its scene: a part of them for each part of its room that is full, the first as soon as anything lies there.</summary>
public sealed partial class GranaryVisuals : Node
{
    [Export] private Node3D[] _stock = [];

    /// <summary>How many parts of the stock show.</summary>
    public int ShownParts { get; private set; }

    public void Show(ValueList<StoreView> stores, int room)
    {
        int held = 0;
        foreach (StoreView store in stores)
        {
            held += store.Role == StoreRole.Larder ? store.Held.Total : 0;
        }

        ShownParts = Mathf.Min(_stock.Length, Mathf.CeilToInt(held * _stock.Length / (float)Mathf.Max(1, room)));
        for (int i = 0; i < _stock.Length; i++)
        {
            _stock[i].Visible = i < ShownParts;
        }
    }
}
