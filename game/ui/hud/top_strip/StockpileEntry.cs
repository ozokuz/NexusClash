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
    [Export] private GoodType good;
    [Export] private TextureRect icon = null!;
    [Export] private Label amount = null!;

    public GoodType Good => good;
    public TextureRect Icon => icon;
    public Label Amount => amount;

    public override void _Ready()
    {
        _ = new UiHoverHighlight(this, UiStyles.StockpileEntry, UiStyles.StockpileEntryHover);
    }
}
