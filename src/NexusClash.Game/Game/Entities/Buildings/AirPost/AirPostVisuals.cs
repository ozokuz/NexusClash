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

    /// <summary>How its fire glows while it is kept low; null for one that has no fire.</summary>
    [Export] private Material? _lowLamp;

    /// <summary>The smoke of its fire, which rises only while it burns in full, so that a low fire is told apart without its colour.</summary>
    [Export] private GpuParticles3D? _smoke;

    /// <summary>True while its lamp says that people can breathe there.</summary>
    public bool IsLit { get; private set; } = true;

    /// <summary>True while its fire is kept low.</summary>
    public bool IsLow { get; private set; }

    /// <param name="stores">Its trays; nothing for a viewer who doesn't see into them.</param>
    public void Show(BuildingConditionFlags conditions, ValueList<StoreView> stores)
    {
        bool hasAir = !conditions.HasFlag(BuildingConditionFlags.NoAir);
        bool isLow = hasAir && conditions.HasFlag(BuildingConditionFlags.FireLow);
        if (hasAir != IsLit || isLow != IsLow)
        {
            IsLit = hasAir;
            IsLow = isLow;
            _lamp.MaterialOverride = !hasAir ? _darkLamp : isLow ? _lowLamp : null;
        }

        if (_smoke != null)
        {
            _smoke.Emitting = hasAir && !isLow;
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
