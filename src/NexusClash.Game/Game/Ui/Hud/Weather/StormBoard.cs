using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using NexusClash.Ui.Kit;
using NexusClash.World;
using NexusClash.World.Environments;

namespace NexusClash.Ui.Hud.Weather;

/// <summary>
/// What the player needs to get everybody inside, authored in storm_board.tscn: the name, the clock and the wind of the Storm, how many places are free and how many people are outside in big numbers, with those under cover,
/// who is farthest from a place when there are too few, and the bell. It stands in the panel of the Weather from the Omen until the Storm is over.
/// </summary>
public sealed partial class StormBoard : PanelContainer
{
    [Export] private Label _title = null!;
    [Export] private WindSign _wind = null!;
    [Export] private Label _outsideText = null!;
    [Export] private Label _places = null!;
    [Export] private Label _outside = null!;
    [Export] private Control _noPlaceRow = null!;
    [Export] private Label _noPlaceText = null!;
    [Export] private UiButton _bellButton = null!;
    [Export] private Color _calm = Colors.White;
    [Export] private Color _alarm = Colors.White;

    private MatchController? _match;
    private SideId _side;
    private EntityId _farthest;
    private bool _isBellOn;
    private CoverKindDefinition? _kind;

    public string Title => _title.Text;
    public string Places => _places.Text;
    public string Outside => _outside.Text;
    public string OutsideText => _outsideText.Text;
    public WindSign Wind => _wind;
    public string NoPlaceText => _noPlaceRow.Visible ? _noPlaceText.Text : string.Empty;
    public UiButton BellButton => _bellButton;

    public override void _Ready()
    {
        UiKit.AddTooltip(_wind, () => new TooltipContent
        {
            Title = _kind?.SignTitle ?? string.Empty,
            Body = _kind?.SignText ?? string.Empty,
        });
        UiKit.AddTooltip(_bellButton, () => new TooltipContent
        {
            Title = _isBellOn ? "All-clear" : "Ring the bell",
            Body = _isBellOn ? "Everybody the bell called in comes out and goes back to what they did. It sounds by itself once the Storm is over."
                : "Everybody who isn't in a crew goes to the nearest free place: a Shelter, your HQ or another building with places. Crews stay in their building. An Order you give somebody afterwards goes before the bell.",
        });
    }

    /// <summary>How many of <paramref name="side"/>'s people outside have cover from this Storm, as far as anybody knows.</summary>
    public static int CoveredIn(MatchController match, MatchView view, SideId side) => match.Cover is { IsKnown: true } cover ? view.Units.Count(unit => unit.Side == side && cover.IsCovered(unit.Position)) : 0;

    /// <summary>Hides the board.</summary>
    public void Clear()
    {
        _match = null;
        UiKit.SetActive(this, false);
    }

    /// <summary>Shows how <paramref name="player"/>'s Side is prepared for the Storm.</summary>
    public void Refresh(MatchController match, MatchView view, WeatherView weather, SideId player, SideShelterView shelter, StormDefinition? storm)
    {
        if (_isBellOn && !shelter.IsBellOn && player == _side && match == _match)
        {
            // Somebody called everybody out again before the Storm was over.
            NexusClashAudio.PlayCue(this, AudioCue.AllClear);
        }

        (_match, _side, _farthest, _isBellOn) = (match, player, shelter.Farthest, shelter.IsBellOn);
        UiKit.SetActive(this, true);
        UiKit.SetText(_title, WeatherText.Title(weather, storm));
        int inside = view.Buildings.Where(building => building.Side == player).Sum(building => building.Detail?.Interior?.Units.Count(unit => unit.IsSheltering) ?? 0);
        UiKit.SetText(_places, $"{Mathf.Max(0, shelter.Places - inside)}");
        UiKit.SetText(_outside, $"{shelter.Outside}");
        _kind = match.Config.PlayedEnvironment.CoverIn(weather.Number);
        _wind.Show(_kind?.YawIn(weather.WindYaw));
        int covered = CoveredIn(match, view, player);
        UiKit.SetText(_outsideText, WeatherText.OutsideOf(covered, _kind));
        bool isTooFew = !shelter.Farthest.IsNone;
        _outside.AddThemeColorOverride("font_color", shelter.Outside > covered && (isTooFew || weather.Phase == WeatherPhase.Storm) ? _alarm : _calm);
        UiKit.SetActive(_noPlaceRow, isTooFew);
        if (isTooFew)
        {
            // Those on their way have a place already.
            int onTheirWay = shelter.Places - inside - shelter.FreePlaces;
            string name = view.TryGetUnit(shelter.Farthest, out UnitView far) ? MatchConfig.DisplayNameOf(far.Definition, match.Config) : "Somebody";
            UiKit.SetText(_noPlaceText, WeatherText.NoPlace(shelter.Outside - onTheirWay - shelter.FreePlaces, name));
        }

        _bellButton.Text = shelter.IsBellOn ? "All-clear" : "Ring the bell";
        _bellButton.ThemeTypeVariation = shelter.IsBellOn ? UiStyles.HudSmallButton : UiStyles.HudSmallAmberButton;
    }

    /// <summary>Connected to the bell button.</summary>
    public void OnBellPressed()
    {
        if (_match != null)
        {
            HudOrders.Give(this, _match, MatchOrder.Bell(_side, !_isBellOn));
        }
    }

    /// <summary>Connected to the button that takes the camera to whoever is farthest.</summary>
    public void OnShowPressed()
    {
        if (_match?.LastView is MatchView view && view.TryGetUnit(_farthest, out UnitView far) && GetViewport()?.GetCamera3D() is RtsCameraController camera)
        {
            camera.CenterOn(far.Position.ToGodot());
        }
    }
}
