using Godot;
using NexusClash.Entities.Robots;
using NexusClash.Simulation.Definitions;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud;

/// <summary>
/// A button with a Robot's icon and how many of them there are: one count of the Idle finder
/// (idle_count.tscn) or one group of the selection panel (robot_group.tscn).
/// </summary>
public sealed partial class RobotCountTile : Node
{
    [Export] private UiButton _button = null!;
    [Export] private TextureRect _icon = null!;
    [Export] private Label _count = null!;

    /// <summary>Emitted when the player clicks the tile, carrying the Robot's definition id.</summary>
    [Signal]
    public delegate void PickedEventHandler(string robotId);

    /// <summary>The Robot this tile counts.</summary>
    public DefinitionId Type { get; private set; }
    public UiButton Button => _button;
    public string CountText => _count.Text;

    /// <summary>Makes a tile of <paramref name="scene"/> for <paramref name="robot"/> under <paramref name="parent"/>.</summary>
    public static RobotCountTile Create(PackedScene scene, Node parent, string namePrefix, RobotDefinition robot)
    {
        UiButton button = scene.Instantiate<UiButton>();
        button.Name = $"{namePrefix}_{robot.Id}";
        parent.AddChild(button);
        RobotCountTile tile = button.GetNode<RobotCountTile>("%TileLogic");
        tile.Type = robot.DefinitionId;
        tile._icon.Texture = UiIcons.Robot(robot);
        return tile;
    }

    public void SetCount(string text) => UiKit.SetText(_count, text);

    /// <summary>Connected to the tile button's pressed signal in its scene.</summary>
    public void OnPressed() => EmitSignal(SignalName.Picked, Type.Value);
}
