using Godot;
using NexusClash.Data;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.FactoryPanel;

/// <summary>
/// One of the five Production queue slots in <see cref="RobotFactoryPanelView"/>, authored in
/// queue_slot.tscn: empty, a waiting Robot (click to remove, with a red cross on hover) or "+N" more.
/// </summary>
public sealed partial class FactoryQueueSlot : Node
{
    [Export] private int slotIndex;
    [Export] private UiButton button = null!;
    [Export] private TextureRect icon = null!;
    [Export] private Label moreText = null!;
    [Export] private Control removeOverlay = null!;

    /// <summary>Emitted when the player clicks the slot, carrying its index for scene connections.</summary>
    [Signal]
    public delegate void ClickedEventHandler(int index);

    public UiButton Button => button;
    public TextureRect Icon => icon;
    public Label MoreText => moreText;
    public UiHoverReveal Reveal { get; private set; } = null!;
    public bool IsFull { get; private set; }
    public int MoreCount { get; private set; }
    public RobotType Type { get; private set; }

    public override void _Ready()
    {
        Reveal = new UiHoverReveal(button, removeOverlay) { Enabled = false };
    }

    /// <summary>Connected to the slot button's pressed signal in queue_slot.tscn.</summary>
    public void OnPressed() => EmitSignal(SignalName.Clicked, slotIndex);

    /// <summary>Shows a waiting Robot of <paramref name="type"/>, "+<paramref name="moreCount"/>" or nothing.</summary>
    public void Show(bool full, int moreCount, RobotType type)
    {
        bool more = moreCount > 0;
        IsFull = full;
        MoreCount = moreCount;
        if (full)
        {
            Type = type;
            Icon.Texture = UiIcons.Robot(type);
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
