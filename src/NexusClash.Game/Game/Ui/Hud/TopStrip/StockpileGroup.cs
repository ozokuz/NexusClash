using Godot;

namespace NexusClash.Ui.Hud.TopStrip;

/// <summary>Goods of one step side by side in the Stockpile bar, in as many rows as the bar has, behind a divider unless it is the first (stockpile_group.tscn).</summary>
public sealed partial class StockpileGroup : HBoxContainer
{
    [Export] private Control _divider = null!;
    [Export] private GridContainer _grid = null!;

    public GridContainer Grid => _grid;

    public void Configure(int columns, bool isFirst, bool isCompact)
    {
        if (isCompact)
        {
            _grid.AddThemeConstantOverride("h_separation", 0);
        }

        _grid.Columns = columns;
        _divider.Visible = !isFirst;
    }
}
