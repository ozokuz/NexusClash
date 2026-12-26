using System;
using Godot;
using NexusClash.Cards;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Shocks;

/// <summary>
/// The board with the forecast in the deals panel, authored in forecast_bar.tscn: the shock that is on and the one that is coming, each with its icon, a sentence and a clock, and for the coming one
/// what is known of its strength and the button that pays to read it. A sentence too long for its line is whole in the tooltip. It takes no room while there is neither.
/// </summary>
public sealed partial class ForecastBar : VBoxContainer
{
    [Export] private Control _currentRow = null!;
    [Export] private TextureRect _currentIcon = null!;
    [Export] private Label _currentText = null!;
    [Export] private Label _currentClock = null!;
    [Export] private Control _forecastRow = null!;
    [Export] private TextureRect _forecastIcon = null!;
    [Export] private Label _forecastText = null!;
    [Export] private Label _forecastClock = null!;
    [Export] private Label _knownText = null!;
    [Export] private UiButton _readButton = null!;

    private MatchController? _match;
    private MatchView? _before;
    private TooltipContent _currentTooltip = new();
    private TooltipContent _forecastTooltip = new();

    /// <summary>Raised with what the player should be told in a word: a forecast is out, or a shock hits.</summary>
    public event Action<string>? NewsHeard;

    public string CurrentText => _currentRow.IsVisibleInTree() ? _currentText.Text : string.Empty;
    public string ForecastText => _forecastRow.IsVisibleInTree() ? _forecastText.Text : string.Empty;
    public string ForecastClock => _forecastClock.Text;
    public string KnownText => _knownText.Text;
    public UiButton ReadButton => _readButton;

    public override void _Ready()
    {
        UiKit.AddTooltip(_currentRow, () => _currentTooltip);
        UiKit.AddTooltip(_forecastRow, () => _forecastTooltip);
    }

    /// <summary>Shows what <paramref name="view"/> knows of shocks.</summary>
    public void Refresh(MatchController match, MatchView view)
    {
        ShocksView? before = ReferenceEquals(_match, match) ? _before?.Shocks : null;
        bool isNews = before != null && _before!.Tick < view.Tick && !match.EffectsSuppressed;
        _match = match;
        _before = view;
        ShockView? current = view.Shocks?.Current;
        ForecastView? forecast = view.Shocks?.Forecast;
        ShockDefinition? here = current != null ? MatchConfig.FindShock(current.Shock) : null;
        ShockDefinition? coming = forecast != null ? MatchConfig.FindShock(forecast.Shock) : null;
        UiKit.SetActive(_currentRow, here != null);
        UiKit.SetActive(_forecastRow, coming != null);
        UiKit.SetActive(this, here != null || coming != null);
        if (here != null)
        {
            _currentIcon.Texture = here.Icon;
            UiKit.SetText(_currentText, ShockText.Current(here, current!.IsHard));
            _currentTooltip = new TooltipContent { Title = $"{here.DisplayName}, {ShockText.Strength(current!.IsHard)}", Body = here.DescribeStrength(current.IsHard) };
            UiKit.SetText(_currentClock, $"{ShockText.Clock(current.SecondsLeft)} left");
            if (isNews && before!.Current == null)
            {
                NewsHeard?.Invoke($"{here.DisplayName}: it is {ShockText.Strength(current.IsHard)}");
            }
        }

        if (coming != null)
        {
            ShowForecast(match, view, forecast!, coming);
            if (isNews && before!.Forecast == null)
            {
                NewsHeard?.Invoke($"Forecast: {coming.DisplayName} in {ShockText.Clock(forecast!.HitsInSeconds)}");
            }
        }
    }

    private void ShowForecast(MatchController match, MatchView view, ForecastView forecast, ShockDefinition coming)
    {
        _forecastIcon.Texture = coming.Icon;
        UiKit.SetText(_forecastText, ShockText.Forecast(coming));
        _forecastTooltip = new TooltipContent
        {
            Title = $"Forecast: {coming.DisplayName}",
            Body = $"{coming.Description}\nA shock is mild or hard, and nobody is told which before it hits. You can pay to read it. The others see that you did, but not what you read.",
        };
        UiKit.SetText(_forecastClock, $"in {ShockText.Clock(forecast.HitsInSeconds)}");
        UiKit.SetText(_knownText, ShockText.Known(forecast, match.ControlledSeat));
        bool canRead = forecast.IsHard == null && match.ControlledSeat != null;
        UiKit.SetActive(_readButton, canRead);
        if (canRead && match.Definitions?.ModeOrDefault(match.Config.Mode).Economy?.Shocks is ShocksRecord rules)
        {
            _readButton.Text = $"Read it ({rules.ReadCredits})";
            _readButton.Interactable = view.SideOf(match.ControlledSeat!.Value)?.Books is SideBooksView books && books.SpendingRoom >= Credits.Of(rules.ReadCredits);
        }
    }

    /// <summary>Connected to the button that pays to read the forecast.</summary>
    public void OnReadPressed()
    {
        if (_match?.ControlledSeat is SideId player)
        {
            HudOrders.Give(this, _match, MatchOrder.ReadForecast(player));
        }
    }
}
