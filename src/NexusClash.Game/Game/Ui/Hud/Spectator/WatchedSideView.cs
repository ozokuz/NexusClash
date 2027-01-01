using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Hud.TopStrip;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Spectator;

/// <summary>
/// The panel with more about the one Side that a Spectator picked from <see cref="SideLinesView"/>, authored in watched_side_panel.tscn: its Faction, buildings, Stockpile, Units and Claims.
/// </summary>
public sealed partial class WatchedSideView : Node
{
    [Export] private HudPanel _panel = null!;
    [Export] private Label _faction = null!;
    [Export] private Label _buildings = null!;
    [Export] private StockpileBarView _stockpile = null!;

    private MatchController? _match;
    private MatchView? _shown;

    /// <summary>The panels, which open and close it.</summary>
    public HudPanels? Panels { private get; set; }

    public HudPanel Panel => _panel;
    public string FactionName => _faction.Text;
    public string BuildingCountText => _buildings.Text;
    public StockpileBarView Stockpile => _stockpile;

    /// <summary>The Side it is about, open or not.</summary>
    public SideId Side { get; private set; }

    /// <summary>Has the panel while <paramref name="match"/> is spectated, with the Side it had or else the first.</summary>
    public void Bind(MatchController match)
    {
        _match = match.IsSpectating ? match : null;
        _panel.IsAvailable = _match != null;
        if (_match != null)
        {
            Show(match, match.SideIds.Contains(Side) ? Side : match.SideIds[0]);
        }
    }

    /// <summary>Opens the panel with <paramref name="side"/>, or closes it when it shows that one already.</summary>
    public void Toggle(SideId side)
    {
        if (_match == null || Panels == null)
        {
            return;
        }

        if (side == Side && Panels.IsOpen(HudPanelTable.WatchedSide))
        {
            Panels.Close(HudPanelTable.WatchedSide);
            return;
        }

        Show(_match, side);
        Panels.Open(HudPanelTable.WatchedSide);
    }

    public override void _Process(double delta)
    {
        if (_match != null && IsInstanceValid(_match) && !ReferenceEquals(_match.LastView, _shown))
        {
            Refresh();
        }
    }

    /// <summary>Redraws everything from the newest view now.</summary>
    public void Refresh()
    {
        if (_match == null || !IsInstanceValid(_match))
        {
            return;
        }

        _shown = _match.LastView;
        _panel.SetTitle(SideNames.Of(Side), UiTheme.SideInk(SidePaletteResource.Default.Of(Side).Colour));
        int count = _shown?.Buildings.Count(building => building.Side == Side && !building.IsRemembered) ?? 0;
        UiKit.SetText(_buildings, count == 1 ? "1 building" : $"{count} buildings");
        _stockpile.Refresh();
    }

    private void Show(MatchController match, SideId side)
    {
        Side = side;
        UiKit.SetText(_faction, match.Config.GetFactionDisplayName(match.Config.FactionOf(side).Id));
        _stockpile.Bind(match.GetSide(side), match);
        Refresh();
    }
}
