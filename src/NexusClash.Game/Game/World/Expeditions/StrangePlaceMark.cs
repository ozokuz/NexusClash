using Godot;

namespace NexusClash.World.Expeditions;

/// <summary>A strange place on the ground, authored in strange_place_mark.tscn: a piece of what lies there in a ring, and what it is by name for who looks for one.</summary>
public sealed partial class StrangePlaceMark : Node3D
{
    [Export] private Label3D _name = null!;

    public string NameText => _name.Visible ? _name.Text : string.Empty;

    public void Show(string name, bool isNamed) => (_name.Text, _name.Visible) = (name, isNamed);
}
