using Godot;
using NexusClash.App;

namespace NexusClash.Ui.World;

/// <summary>What one building gains, above it while the placement preview touches it, authored in neighbour_label.tscn. It hangs on the ghost but stands where it is told.</summary>
public sealed partial class NeighbourLabel : Label3D
{
    public const string ScenePath = "res://Game/Ui/World/neighbour_label.tscn";

    [Export] private Color _plainColor = Colors.White;
    [Export] private Color _fitsColor = Colors.White;
    [Export] private Color _badColor = Colors.White;

    /// <summary>True while it is coloured for two buildings that fit.</summary>
    public bool ShowsFit { get; private set; }

    /// <summary>True while it is coloured for harm one does the other.</summary>
    public bool ShowsHarm { get; private set; }

    public static NeighbourLabel Create(Node3D parent)
    {
        NeighbourLabel label = ResourceCache.Load<PackedScene>(ScenePath).Instantiate<NeighbourLabel>();
        parent.AddChild(label);
        return label;
    }

    /// <param name="isGood">Coloured for two buildings that fit or help each other.</param>
    /// <param name="isBad">Coloured for smoke between them, whatever else there is.</param>
    public void ShowAt(Vector3 position, string text, bool isGood, bool isBad = false)
    {
        ShowsFit = isGood && !isBad;
        ShowsHarm = isBad;
        GlobalPosition = position;
        Text = text;
        Modulate = isBad ? _badColor : isGood ? _fitsColor : _plainColor;
        Visible = true;
    }
}
