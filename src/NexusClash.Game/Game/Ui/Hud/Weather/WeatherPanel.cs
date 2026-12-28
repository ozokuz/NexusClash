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
/// </summary>
public sealed partial class WeatherPanel : Node
{
    [Export] private Control _pill = null!;
    [Export] private WeatherRing _ring = null!;
    [Export] private Label _phaseText = null!;
    [Export] private Label _clockText = null!;
    [Export] private StormBoard _board = null!;

    /// <summary>What the panel tells below the board, the same as the tooltip of the ring.</summary>
    [Export] private Label _body = null!;

    private MatchController? _match;

    /// <summary>Raised by a click on the ring.</summary>
    public event Action? Pressed;

    /// <summary>Whether this match has a Weather cycle.</summary>
    public bool HasWeather => _pill.Visible;

    public Control Pill => _pill;
    public WeatherRing Ring => _ring;
    public string PhaseText => _pill.Visible ? _phaseText.Text : string.Empty;
    public string ClockText => _clockText.Text;
    public StormBoard Board => _board;

    public override void _Ready()
    {
        _pill.GuiInput += input =>
        {
            if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
            {
                Pressed?.Invoke();
            }
        };
        UiKit.AddTooltip(_pill, () => _match?.LastView?.Weather is WeatherView weather
            ? new TooltipContent { Title = weather.Phase == WeatherPhase.Calm ? "Weather: Calm" : WeatherText.Title(weather, Storm), Hotkey = ControlBindings.Current.Label(GameActions.ToggleWeather), Body = WeatherText.Body(weather, Storm, _match) }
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

    private void Refresh(MatchView view)
    {
        if (view.Weather is not WeatherView weather || _match!.HasMatchEnded)
        {
            UiKit.SetActive(_pill, false);
            _board.Clear();
            return;
        }

        UiKit.SetActive(_pill, true);
        _ring.Show(weather.Phase, weather.PhaseSeconds > 0f ? 1f - (weather.SecondsLeft / weather.PhaseSeconds) : 0f, Storm?.SignOf(weather.Number) ?? StormSign.Cloud);
        UiKit.SetText(_phaseText, WeatherText.Phase(weather.Phase));
        UiKit.SetText(_clockText, ShockText.Clock(weather.SecondsLeft));
        UiKit.SetText(_body, WeatherText.Body(weather, Storm, _match));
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
