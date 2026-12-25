using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.TopStrip;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Spectator;

/// <summary>
/// One Side in the Spectator's side panel, authored in spectator_side_row.tscn: the Side's name
/// in its colour, its Faction, its Stockpile and Units/Unit cap (a Stockpile bar) and its building count, read
/// from the spectator's <see cref="MatchView"/>.
/// </summary>
public sealed partial class SpectatorSideRow : HBoxContainer
{
    [Export] private Label _nameLabel = null!;
    [Export] private Label _factionLabel = null!;
    [Export] private StockpileBarView _stockpile = null!;
    [Export] private Label _buildingsLabel = null!;

    private SideState? _side;
    private MatchController? _match;

    public string SideName => _nameLabel.Text;
    /// <summary>The colour the name shows in.</summary>
    public Color NameColour => _nameLabel.GetThemeColor("font_color") * _nameLabel.SelfModulate;
    public string FactionName => _factionLabel.Text;
    public StockpileBarView Stockpile => _stockpile;
    public string BuildingCountText => _buildingsLabel.Text;

    /// <summary>Shows <paramref name="sideState"/>, whose Unit cap is <paramref name="unitCap"/>.</summary>
    public void Bind(SideState sideState, MatchController match)
    {
        _side = sideState;
        _match = match;
        UiKit.SetText(_nameLabel, SideNames.Of(sideState.Side));
        _nameLabel.SelfModulate = SidePaletteResource.Default.Of(sideState.Side).Colour;
        UiKit.SetText(_factionLabel, match.Config.GetFactionDisplayName(match.Config.FactionOf(sideState.Side).Id));
        _stockpile.Bind(sideState, match);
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

        int count = _match != null && GodotObject.IsInstanceValid(_match) && _match.LastView is MatchView view
            ? CountBuildings(view, _side.Side)
            : _side.Buildings.Count;
        UiKit.SetText(_buildingsLabel, count == 1 ? "1 building" : $"{count} buildings");
    }

    private static int CountBuildings(MatchView view, SideId side)
    {
        int count = 0;
        foreach (BuildingView building in view.Buildings)
        {
            count += building.Side == side && !building.IsRemembered ? 1 : 0;
        }

        return count;
    }
}
