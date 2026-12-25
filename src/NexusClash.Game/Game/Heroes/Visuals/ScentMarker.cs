using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Heroes.Visuals;

/// <summary>One place a Hero smells (see <see cref="ScentMarkers"/>), authored in scent_marker.tscn.</summary>
public sealed partial class ScentMarker : Node3D
{
    [Export] private Sprite3D _good = null!;
    [Export] private Label3D _name = null!;

    /// <summary>What it says is brought there.</summary>
    public string Text => _name.Text;

    public void Show(ScentView scent)
    {
        Position = scent.Position.ToGodot();
        _good.Texture = GoodCatalog.GetIcon(scent.Good);
        _name.Text = $"Smells {GoodCatalog.GetDisplayName(scent.Good)}";
        _name.Modulate = SidePaletteResource.Default.Of(scent.Side).Colour;
    }
}
