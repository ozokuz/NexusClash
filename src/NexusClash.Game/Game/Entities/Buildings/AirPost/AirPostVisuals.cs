using Godot;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings.AirPost;

/// <summary>What an Air Post makes air of lies in it as high as its In-tray is full. Its lamp is lit for as long as people can breathe there.</summary>
public sealed partial class AirPostVisuals : Node
{
    /// <summary>How high the stock is with the last of it left, of its full height.</summary>
    private const float LowestStock = 0.25f;

    [Export] private Node3D _stock = null!;
    [Export] private MeshInstance3D _lamp = null!;
    [Export] private Material _darkLamp = null!;

    /// <summary>True while its lamp says that people can breathe there.</summary>
    public bool IsLit { get; private set; } = true;

    /// <param name="stores">Its trays; nothing for a viewer who doesn't see into them.</param>
    public void Show(BuildingConditionFlags conditions, ValueList<StoreView> stores)
    {
        bool hasAir = !conditions.HasFlag(BuildingConditionFlags.NoAir);
        if (hasAir != IsLit)
        {
            IsLit = hasAir;
            _lamp.MaterialOverride = hasAir ? null : _darkLamp;
        }

        float share = hasAir ? 1f : 0f;
        foreach (StoreView store in stores)
        {
            if (store.Role == StoreRole.InTray)
            {
                share = store.Held.Total / (float)Mathf.Max(1, store.Limits.Total > 0 ? store.Limits.Total : store.Room);
            }
        }

        _stock.Visible = share > 0f;
        _stock.Scale = new Vector3(1f, Mathf.Lerp(LowestStock, 1f, Mathf.Min(1f, share)), 1f);
    }
}
