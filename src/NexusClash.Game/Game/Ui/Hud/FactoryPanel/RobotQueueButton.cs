using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Robots;
using NexusClash.Player;
using NexusClash.Simulation.Definitions;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.FactoryPanel;

/// <summary>
/// One button of <see cref="RobotFactoryPanelView"/> that queues a Robot, authored in
/// robot_queue_button.tscn: the Robot's icon, name, hotkey and live cost.
/// </summary>
public sealed partial class RobotQueueButton : Node
{
    [Export] private UiButton _button = null!;
    [Export] private TextureRect _icon = null!;
    [Export] private Label _name = null!;
    [Export] private UiHotkeyBadge _badge = null!;
    [Export] private UiCostRow _costRow = null!;

    /// <summary>Emitted when the player clicks the button, carrying the Robot's definition id.</summary>
    [Signal]
    public delegate void PickedEventHandler(string robotId);

    /// <summary>The Robot this button queues.</summary>
    public DefinitionId Type { get; private set; }
    public UiButton Button => _button;
    public UiCostRow CostRow => _costRow;

    /// <summary>Binds the icon, name, hotkey (its place among what the factory has <paramref name="produced"/>) and tooltip of the button's Robot.</summary>
    public void Bind(RobotDefinition robot, IReadOnlyList<DefinitionId> produced, Func<TooltipContent?> tooltip)
    {
        Type = robot.DefinitionId;
        _icon.Texture = UiIcons.Robot(robot);
        _name.Text = robot.DisplayName;
        _costRow.SetCost(default);
        Key hotkey = ControlBindings.QueueRobotKey(Type, produced);
        _badge.Visible = hotkey != Key.None;
        _badge.Key = hotkey != Key.None ? ControlBindings.KeyLabel(hotkey) : string.Empty;
        UiKit.AddTooltip(_button, tooltip!);
    }

    /// <summary>Connected to the button's pressed signal in robot_queue_button.tscn.</summary>
    public void OnPressed() => EmitSignal(SignalName.Picked, Type.Value);
}
