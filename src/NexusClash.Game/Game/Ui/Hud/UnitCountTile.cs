using Godot;
using NexusClash.Entities.Units;
using NexusClash.Simulation.Definitions;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud;

/// <summary>
/// A button with a Unit's icon and how many of them there are: one count of the Idle finder
/// (idle_count.tscn) or one group of the selection panel (unit_group.tscn).
/// </summary>
public sealed partial class UnitCountTile : Node
{
    [Export] private UiButton _button = null!;
    [Export] private TextureRect _icon = null!;
    [Export] private Label _count = null!;

    /// <summary>Emitted when the player clicks the tile, carrying the Unit's definition id.</summary>
    [Signal]
    public delegate void PickedEventHandler(string unitId);

    /// <summary>The Unit this tile counts.</summary>
    public DefinitionId Type { get; private set; }
    public UiButton Button => _button;
    public string CountText => _count.Text;

    /// <summary>Makes a tile of <paramref name="scene"/> for <paramref name="unit"/> under <paramref name="parent"/>.</summary>
    public static UnitCountTile Create(PackedScene scene, Node parent, string namePrefix, UnitDefinition unit)
    {
        UiButton button = scene.Instantiate<UiButton>();
        button.Name = $"{namePrefix}_{unit.Id}";
        parent.AddChild(button);
        UnitCountTile tile = button.GetNode<UnitCountTile>("%TileLogic");
        tile.Type = unit.DefinitionId;
        tile._icon.Texture = UiIcons.Unit(unit);
        return tile;
    }

    public void SetCount(string text) => UiKit.SetText(_count, text);

    /// <summary>Connected to the tile button's pressed signal in its scene.</summary>
    public void OnPressed() => EmitSignal(SignalName.Picked, Type.Value);
}
