using Godot;
using NexusClash.Systems.Goods;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.TopStrip;

/// <summary>
/// One good in the Stockpile bar, authored in stockpile_entry.tscn: its icon and amount,
/// with the faint hover wash behind it.
/// </summary>
public sealed partial class StockpileEntry : PanelContainer
{
    [Export] private GoodType _good;
    [Export] private TextureRect _icon = null!;
    [Export] private Label _amount = null!;

    public GoodType Good => _good;
    public TextureRect Icon => _icon;
    public Label Amount => _amount;

    public override void _Ready()
    {
        _ = new UiHoverHighlight(this, UiStyles.StockpileEntry, UiStyles.StockpileEntryHover);
    }
}
