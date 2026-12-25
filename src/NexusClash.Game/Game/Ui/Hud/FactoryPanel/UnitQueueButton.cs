using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Units;
using NexusClash.Player;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.FactoryPanel;

/// <summary>
/// One button of <see cref="ProductionBuildingPanelView"/> that queues a Unit, or of the selection panel
/// that picks a job to Retrain for, authored in unit_queue_button.tscn: the Unit's icon, name, hotkey and live cost.
/// </summary>
public sealed partial class UnitQueueButton : Node
{
    [Export] private UiButton _button = null!;
    [Export] private TextureRect _icon = null!;
    [Export] private Label _name = null!;
    [Export] private UiHotkeyBadge _badge = null!;
    [Export] private UiCostRow _costRow = null!;
    [Export] private Label _free = null!;

    /// <summary>Emitted when the player clicks the button, carrying the Unit's definition id.</summary>
    [Signal]
    public delegate void PickedEventHandler(string unitId);

    private Func<TooltipContent?>? _tooltip;

    /// <summary>The Unit this button queues.</summary>
    public DefinitionId Type { get; private set; }
    public UiButton Button => _button;
    public UiCostRow CostRow => _costRow;
    public bool IsShownFree => _free.Visible;

    /// <summary>What its tooltip says now.</summary>
    public TooltipContent? Tooltip() => _tooltip?.Invoke();

    /// <summary>Binds the icon, name, hotkey (its place among what the factory has <paramref name="produced"/>) and tooltip of the button's Unit.</summary>
    public void Bind(UnitDefinition unit, IReadOnlyList<DefinitionId> produced, Func<TooltipContent?> tooltip)
    {
        Type = unit.DefinitionId;
        _icon.Texture = UiIcons.Unit(unit);
        _name.Text = unit.DisplayName;
        _costRow.SetCost(default);
        Key hotkey = ControlBindings.QueueUnitKey(Type, produced);
        _badge.Visible = hotkey != Key.None;
        _badge.Key = hotkey != Key.None ? ControlBindings.KeyLabel(hotkey) : string.Empty;
        _tooltip = tooltip;
        UiKit.AddTooltip(_button, tooltip!);
    }

    /// <summary>Shows <paramref name="cost"/> against the Goods <paramref name="available"/>, or "Free" when it costs nothing.</summary>
    public void ShowCost(GoodAmounts cost, GoodAmounts? available, MatchGoods? goods)
    {
        _costRow.SetCost(cost, available, goods);
        UiKit.SetActive(_costRow, !cost.IsEmpty);
        UiKit.SetActive(_free, cost.IsEmpty);
    }

    /// <summary>Connected to the button's pressed signal in unit_queue_button.tscn.</summary>
    public void OnPressed() => EmitSignal(SignalName.Picked, Type.Value);
}
