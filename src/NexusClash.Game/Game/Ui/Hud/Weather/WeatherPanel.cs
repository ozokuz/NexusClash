using System;
using Godot;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using NexusClash.Ui.Hud.Shocks;
using NexusClash.Ui.Kit;
using NexusClash.World;
using NexusClash.World.Environments;

namespace NexusClash.Ui.Hud.Weather;

/// <summary>
/// The Weather in the HUD, authored in weather_panel.tscn and weather_frame.tscn: a ring beside the match clock that fills until the next phase, and a panel that tells what comes and what it
/// does, from the Omen on under a board with two big numbers, the free places inside and the people outside, and the bell. A match without a Weather cycle shows neither.
/// Where ground opens and closes by a clock, the same pill tells that too, and alone where there is no Weather.
/// </summary>
public sealed partial class WeatherPanel : Node
{
    [Export] private Control _pill = null!;
    [Export] private WeatherRing _ring = null!;
    [Export] private Label _phaseText = null!;
    [Export] private Label _clockText = null!;
    [Export] private Control _weatherLines = null!;

    /// <summary>The clock of ground that opens and closes, beside the one of the Weather, as the Storms move it.</summary>
    [Export] private Control _groundLines = null!;
    [Export] private Label _groundText = null!;
    [Export] private Label _groundNext = null!;
    [Export] private StormBoard _board = null!;

    /// <summary>The patience all Sides share, in a world with one. It stands in the pill where no ground has a clock.</summary>
    [Export] private PatienceBoard _patience = null!;

    /// <summary>What the panel tells below the board, the same as the tooltip of the ring.</summary>
    [Export] private Label _body = null!;

    private MatchController? _match;

    /// <summary>Raised by a click on the ring.</summary>
    public event Action? Pressed;

    /// <summary>Whether this match has a Weather cycle.</summary>
    public bool HasWeather => _ring.Visible && _pill.Visible;

    /// <summary>Whether the panel has anything to tell.</summary>
    public bool HasPanel => HasWeather || _patience.Visible;

    public Control Pill => _pill;
    public WeatherRing Ring => _ring;
    public string PhaseText => HasWeather ? _phaseText.Text : string.Empty;
    public string ClockText => _clockText.Text;
    public string GroundText => _pill.Visible && _groundLines.Visible ? $"{_groundText.Text}: {_groundNext.Text}" : string.Empty;
    public StormBoard Board => _board;
    public PatienceBoard Patience => _patience;

    public override void _Ready()
    {
        _pill.GuiInput += input =>
        {
            if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
            {
                Pressed?.Invoke();
            }
        };
        UiKit.AddTooltip(_pill, () => _match?.LastView is { Weather: null, Ground: GroundView ground } && Words is TimedGroundDefinition words
            ? new TooltipContent { Title = words.ClockName, Body = Weather.GroundText.Body(ground, words) }
            : _match?.LastView is { Weather: null, Patience: PatienceView left } && Patient is PatienceDefinition patient
            ? new TooltipContent { Title = $"{patient.DisplayName} {left.Left} of 100", Hotkey = ControlBindings.Current.Label(GameActions.ToggleWeather), Body = patient.Description }
            : _match?.LastView?.Weather is WeatherView weather
            ? new TooltipContent { Title = weather.Phase == WeatherPhase.Calm ? "Weather: Calm" : WeatherText.Title(weather, Storm), Hotkey = ControlBindings.Current.Label(GameActions.ToggleWeather), Body = BodyOf(weather) }
            : new TooltipContent());
    }

    public override void _ExitTree() => Bind(null);

    public void Bind(MatchController? match)
    {
        if (_match != null && IsInstanceValid(_match))
        {
            _match.ViewUpdated -= Refresh;
        }

        _match = match;
        UiKit.SetActive(_pill, false);
        _board.Clear();
        _patience.Clear();
        if (match != null)
        {
            match.ViewUpdated += Refresh;
            if (match.LastView is MatchView view)
            {
                Refresh(view);
            }
        }
    }

    private StormDefinition? Storm => _match?.Config?.PlayedEnvironment.Storm;

    private PatienceDefinition? Patient => _match?.Config?.PlayedPatience;

    private TimedGroundDefinition? Words => _match?.Config?.PlayedGround;

    private string BodyOf(WeatherView weather)
    {
        string body = WeatherText.Body(weather, Storm, _match!);
        body = Patient is PatienceDefinition patient ? $"{body}\n{patient.Description}" : body;
        return _match!.LastView?.Ground is GroundView ground && Words is TimedGroundDefinition words ? $"{body}\n{words.ClockName}: {Weather.GroundText.Body(ground, words)}" : body;
    }

    private void Refresh(MatchView view)
    {
        bool hasGround = view.Ground != null && Words != null && !_match!.HasMatchEnded;
        bool hasPatience = view.Patience != null && Patient != null && !_match!.HasMatchEnded;
        UiKit.SetActive(_groundLines, hasGround || hasPatience);
        if (hasPatience)
        {
            _patience.Refresh(_match!, view, view.Patience!, Patient!);
            UiKit.SetText(_groundText, Patient!.DisplayName);
            UiKit.SetText(_groundNext, $"{view.Patience!.Left}");
            UiKit.SetText(_body, Patient!.Description);
        }
        else
        {
            _patience.Clear();
        }

        if (hasGround)
        {
            UiKit.SetText(_groundText, Weather.GroundText.Now(view.Ground!, Words!));
            UiKit.SetText(_groundNext, Weather.GroundText.Next(view.Ground!, Words!));
        }

        UiKit.SetActive(_ring, view.Weather != null);
        UiKit.SetActive(_weatherLines, view.Weather != null);
        if ((hasGround || hasPatience) && view.Weather == null)
        {
            UiKit.SetActive(_pill, true);
            _board.Clear();
            return;
        }

        if (view.Weather is not WeatherView weather || _match!.HasMatchEnded)
        {
            UiKit.SetActive(_pill, false);
            _board.Clear();
            return;
        }

        UiKit.SetActive(_pill, true);
        _ring.Show(weather.Phase, weather.PhaseSeconds > 0f ? 1f - (weather.SecondsLeft / weather.PhaseSeconds) : 0f, Storm?.SignOf(weather.KnownNumber) ?? StormSign.Cloud);
        UiKit.SetText(_phaseText, WeatherText.Phase(weather.Phase));
        UiKit.SetText(_clockText, ShockText.Clock(weather.SecondsLeft));
        UiKit.SetText(_body, BodyOf(weather));
        if (weather.Phase != WeatherPhase.Calm && _match.ControlledSeat is SideId player && view.SideOf(player)?.Shelter is SideShelterView shelter)
        {
            _board.Refresh(_match, view, weather, player, shelter, Storm);
        }
        else
        {
            _board.Clear();
        }
    }
}
