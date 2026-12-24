using Godot;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.TopStrip;

/// <summary>
/// One good in the Stockpile bar, authored in stockpile_entry.tscn: its icon and amount,
/// with the faint hover wash behind it.
/// </summary>
public sealed partial class StockpileEntry : PanelContainer
{
    [Export] private TextureRect _icon = null!;
    [Export] private Label _amount = null!;

    /// <summary>The Good whose amount this shows; none until <see cref="ShowGood"/>.</summary>
    public DefinitionId Good { get; private set; }
    public TextureRect Icon => _icon;
    public Label Amount => _amount;

    /// <summary>Makes this the entry of <paramref name="good"/>, with its <paramref name="icon"/>.</summary>
    public void ShowGood(DefinitionId good, Texture2D? icon)
    {
        Good = good;
        _icon.Texture = icon;
    }

    public override void _Ready()
    {
        _ = new UiHoverHighlight(this, UiStyles.StockpileEntry, UiStyles.StockpileEntryHover);
    }
}
