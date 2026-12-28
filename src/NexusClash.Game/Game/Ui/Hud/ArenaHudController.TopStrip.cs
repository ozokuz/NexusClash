using System.Linq;
using Godot;
using NexusClash.Ui.Hud.TopStrip;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud;

/// <summary>
/// The strip along the top of the HUD: the row of buttons at the left, the clock and the Weather at the right, and between them the Stockpile bar in the middle. Many buttons take a second row
/// rather than push the bar aside, and what stands below them follows.
/// </summary>
public sealed partial class ArenaHudController
{
    private const float PlentyOfRoom = 60f;
    private const int FewestButtonsInARow = 3;

    /// <summary>The bar has less room than this only where the buttons can't take more rows for it.</summary>
    private const float LeastBarWidth = 320f;

    [Export] private Control _idleFinderRoot = null!;

    /// <summary>All Goods of the player's, in the panel of the stock.</summary>
    [Export] private StockpileBarView _stock = null!;

    /// <summary>The power of the player's Side, above them.</summary>
    [Export] private PowerPanel _power = null!;

    public StockpileBarView Stock => _stock;
    public PowerPanel Power => _power;

    /// <summary>Where the strip ends for the bar: at the Weather, or at the clock in a match without any.</summary>
    private float EndOfStrip => (_weather.HasWeather ? _weather.Pill : _matchTimer).GetGlobalRect().Position.X - PanelGap;

    private void PlaceTopStrip()
    {
        UiPanel bar = _stockpileBar.Panel;
        float width = bar.Visible ? bar.GetCombinedMinimumSize().X : 0f;
        FoldButtons(width);
        float left = _topLeftButtons.Position.X + _topLeftButtons.GetCombinedMinimumSize().X + PanelGap;
        if (bar.Visible)
        {
            _stockpileBar.Room = EndOfStrip - left;
            float half = bar.GetCombinedMinimumSize().X * 0.5f;
            float middle = Mathf.Max(left + half, Mathf.Min(_hudRoot.Size.X * 0.5f, EndOfStrip - half));
            UiKit.MoveTo(bar, new Vector2(middle - (_hudRoot.Size.X * 0.5f), bar.OffsetTop));
        }

        float below = _topLeftButtons.Position.Y + _topLeftButtons.GetCombinedMinimumSize().Y + PanelGap;
        foreach (Control under in new[] { _idleFinderRoot, _sideLines.Panel })
        {
            UiKit.MoveTo(under, new Vector2(under.OffsetLeft, below));
        }
    }

    /// <summary>Puts the buttons into one row where the bar, <paramref name="bar"/> wide, has room beside it in the middle of the screen, else into two, and into more only where it had no room at all.
    /// It goes back to fewer rows only once there is plenty of room.</summary>
    private void FoldButtons(float bar)
    {
        Control[] shown = [.. _topLeftButtons.GetChildren().OfType<Control>().Where(button => button.Visible)];
        int before = _topLeftButtons.Columns;
        float inMiddle = bar == 0f ? EndOfStrip : (_hudRoot.Size.X - bar) * 0.5f;
        float atEnd = bar == 0f ? EndOfStrip : EndOfStrip - Mathf.Min(bar, LeastBarWidth);
        int columns = Mathf.Max(shown.Length, FewestButtonsInARow);
        for (int rows = 2; columns > FewestButtonsInARow && EndOf(columns) + (columns <= before ? 0f : PlentyOfRoom) > (rows == 2 ? inMiddle : atEnd); rows++)
        {
            columns = Mathf.Max(FewestButtonsInARow, Mathf.CeilToInt(shown.Length / (float)rows));
        }

        _topLeftButtons.Columns = columns;

        float EndOf(int count) => _topLeftButtons.Position.X + PanelGap + (_topLeftButtons.GetThemeConstant("h_separation") * (count - 1))
            + Enumerable.Range(0, count).Sum(column => shown.Where((_, i) => i % count == column).Select(button => button.GetCombinedMinimumSize().X).DefaultIfEmpty().Max());
    }
}
