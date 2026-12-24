using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.FactoryPanel;

/// <summary>
/// One of the five Production queue slots in <see cref="ProductionBuildingPanelView"/>, authored in
/// queue_slot.tscn: empty, a waiting Unit (click to remove, with a red cross on hover) or "+N" more.
/// </summary>
public sealed partial class FactoryQueueSlot : Node
{
    [Export] private int _slotIndex;
    [Export] private UiButton _button = null!;
    [Export] private TextureRect _icon = null!;
    [Export] private Label _moreText = null!;
    [Export] private Control _removeOverlay = null!;

    /// <summary>Emitted when the player clicks the slot, carrying its index for scene connections.</summary>
    [Signal]
    public delegate void ClickedEventHandler(int index);

    public UiButton Button => _button;
    public TextureRect Icon => _icon;
    public Label MoreText => _moreText;
    public UiHoverReveal Reveal { get; private set; } = null!;
    public bool IsFull { get; private set; }
    public int MoreCount { get; private set; }
    public DefinitionId Type { get; private set; }

    public override void _Ready()
    {
        Reveal = new UiHoverReveal(_button, _removeOverlay) { Enabled = false };
    }

    /// <summary>Connected to the slot button's pressed signal in queue_slot.tscn.</summary>
    public void OnPressed() => EmitSignal(SignalName.Clicked, _slotIndex);

    /// <summary>Shows a waiting Unit <paramref name="type"/>, "+<paramref name="moreCount"/>" or nothing.</summary>
    public void Show(bool full, int moreCount, DefinitionId type, Texture2D? icon)
    {
        bool more = moreCount > 0;
        IsFull = full;
        MoreCount = moreCount;
        if (full)
        {
            Type = type;
            Icon.Texture = icon;
        }

        UiKit.SetActive(Icon, full);
        UiKit.SetActive(MoreText, more);
        if (more)
        {
            UiKit.SetText(MoreText, $"+{moreCount}");
        }

        Button.ThemeTypeVariation = full || more ? UiStyles.QueueSlotFullButton : UiStyles.QueueSlotButton;
        Button.Interactable = full;
        Reveal.SetEnabled(full);
    }
}
