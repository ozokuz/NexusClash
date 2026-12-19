using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Ui.Hud.TopStrip;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Spectator;

/// <summary>
/// One Side in the Spectator's side panel, authored in spectator_side_row.tscn: the Side's name
/// in its colour, its Stockpile and Robots/Robot cap (a Stockpile bar) and its building count.
/// </summary>
public sealed partial class SpectatorSideRow : HBoxContainer
{
    [Export] private Label _nameLabel = null!;
    [Export] private StockpileBarView _stockpile = null!;
    [Export] private Label _buildingsLabel = null!;

    private SideState? _side;

    public string SideName => _nameLabel.Text;
    public StockpileBarView Stockpile => _stockpile;
    public string BuildingCountText => _buildingsLabel.Text;

    /// <summary>Shows <paramref name="sideState"/>, whose Robot cap is <paramref name="robotCap"/>.</summary>
    public void Bind(SideState sideState, int robotCap, MatchController match)
    {
        _side = sideState;
        UiKit.SetText(_nameLabel, SideNames.Of(sideState.Side));
        _nameLabel.ThemeTypeVariation = (sideState.Side == SideId.Orange ? UiTextStyle.Heading2Enemy : UiTextStyle.Heading2Player).Variation;
        _stockpile.Bind(sideState, robotCap, match);
        Refresh();
    }

    public override void _Process(double delta) => Refresh();

    /// <summary>Updates the building count; the Stockpile bar follows its Side by itself.</summary>
    public void Refresh()
    {
        if (_side == null)
        {
            return;
        }

        int count = _side.Buildings.Count;
        UiKit.SetText(_buildingsLabel, count == 1 ? "1 building" : $"{count} buildings");
    }
}
