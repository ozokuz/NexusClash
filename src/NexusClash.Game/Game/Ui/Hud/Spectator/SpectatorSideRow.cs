using Godot;
using NexusClash.Match;
using NexusClash.Ui.Hud.TopStrip;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Spectator;

/// <summary>
/// One Side in the Spectator's side panel, authored in spectator_side_row.tscn: the Side's name
/// in its colour, its Stockpile and Robots/Robot cap (a Stockpile bar) and its building count.
/// </summary>
public sealed partial class SpectatorSideRow : HBoxContainer
{
    [Export] private Label nameLabel = null!;
    [Export] private StockpileBarView stockpile = null!;
    [Export] private Label buildingsLabel = null!;

    private SideState? side;

    public string SideName => nameLabel.Text;
    public StockpileBarView Stockpile => stockpile;
    public string BuildingCountText => buildingsLabel.Text;

    /// <summary>Shows <paramref name="sideState"/>, whose Robot cap is <paramref name="robotCap"/>.</summary>
    public void Bind(SideState sideState, int robotCap)
    {
        side = sideState;
        UiKit.SetText(nameLabel, SideNames.Of(sideState.Side));
        nameLabel.ThemeTypeVariation = (sideState.Side == SideId.Orange ? UiTextStyle.Heading2Enemy : UiTextStyle.Heading2Player).Variation;
        stockpile.Bind(sideState, robotCap);
        Refresh();
    }

    public override void _Process(double delta) => Refresh();

    /// <summary>Updates the building count; the Stockpile bar follows its Side by itself.</summary>
    public void Refresh()
    {
        if (side == null)
        {
            return;
        }

        int count = side.Buildings.Count;
        UiKit.SetText(buildingsLabel, count == 1 ? "1 building" : $"{count} buildings");
    }
}
