using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Ui.Hud.Buyouts;
using NexusClash.Ui.Kit;
using NexusClash.Simulation.Victory;
using NexusClash.Simulation.Replays;

namespace NexusClash.Ui.Screens.Result;

/// <summary>
/// The Victory or Defeat screen, or for a Spectator the screen naming the winning Team: heading, why the match ended,
/// standings (the winning Team or FFA placings), match summary, final Stockpile and the way out.
/// Authored in match_result_screen.tscn; victory_screen.tscn and defeat_screen.tscn inherit it
/// and set the heading. Its buttons are raised as <see cref="RestartRequested"/>,
/// <see cref="BackToMatchSetupRequested"/>, <see cref="WatchReplayRequested"/> and <see cref="QuitToTitleRequested"/>.
/// </summary>
public sealed partial class MatchResultScreen : Panel
{
    [Signal]
    public delegate void RestartRequestedEventHandler();

    [Signal]
    public delegate void BackToMatchSetupRequestedEventHandler();

    [Signal]
    public delegate void WatchReplayRequestedEventHandler();

    [Signal]
    public delegate void QuitToTitleRequestedEventHandler();

    [Export] private UiPanel _card = null!;
    [Export] private Label _heading = null!;
    [Export] private Label _reasonText = null!;
    [Export] private Label _standingsText = null!;
    [Export] private Label _buyoutsText = null!;
    [Export] private Label _summaryText = null!;
    [Export] private HBoxContainer _stockpileContainer = null!;
    [Export] private UiCostRow _stockpileRow = null!;
    [Export] private Label _statusText = null!;
    [Export] private UiButton _restartButton = null!;
    [Export] private UiButton _backToMatchSetupButton = null!;
    [Export] private UiButton _watchReplayButton = null!;
    [Export] private UiButton _quitToTitleButton = null!;

    public Control Root => this;
    public UiPanel Card => _card;
    public Label Heading => _heading;
    public Label ReasonText => _reasonText;
    /// <summary>The winning Team with its Sides (1v1, 2v2) or the FFA placings.</summary>
    public Label StandingsText => _standingsText;
    /// <summary>Who bought whom and when, in a match where that happened.</summary>
    public Label BuyoutsText => _buyoutsText;
    public Label SummaryText => _summaryText;
    public HBoxContainer StockpileContainer => _stockpileContainer;
    public UiCostRow StockpileRow => _stockpileRow;
    /// <summary>The LAN session's state under the summary ("Waiting for Host…", "Guest left."); hidden when empty.</summary>
    public Label StatusText => _statusText;
    public UiButton RestartButton => _restartButton;
    public UiButton BackToMatchSetupButton => _backToMatchSetupButton;
    /// <summary>Shown once the match's Replay is saved: on the Host at once, on a LAN Guest when it arrives.</summary>
    public UiButton WatchReplayButton => _watchReplayButton;
    public UiButton QuitToTitleButton => _quitToTitleButton;

    public override void _Ready()
    {
        _stockpileRow.Configure(16f, 14);
        _stockpileRow.SetCost(default);
    }

    /// <summary>
    /// Solo offers Restart, Back to Match setup and Quit to title. The LAN Host offers Back to Match
    /// setup and Quit to title; the LAN Guest only Leave, since the Host decides what happens next.
    /// <paramref name="status"/> shows the LAN session's state, hidden when empty.
    /// </summary>
    public void ConfigureFor(ResultScreenRole role, string status)
    {
        _restartButton.Visible = role == ResultScreenRole.Solo;
        _backToMatchSetupButton.Visible = role != ResultScreenRole.LanGuest;
        _quitToTitleButton.Text = role == ResultScreenRole.LanGuest ? "Leave" : "Quit to title";
        UiKit.SetText(_statusText, status);
        _statusText.Visible = !string.IsNullOrEmpty(status);
    }

    /// <summary>Shows Watch Replay when the match's Replay can be watched.</summary>
    public void ShowWatchReplay(bool available) => _watchReplayButton.Visible = available;

    /// <summary>
    /// Heads the screen with the winning Team ("Cyan wins", "Lime + Magenta win"), for a Spectator
    /// who played no Side, or "Draw" when nobody won.
    /// </summary>
    public void ShowWinner(IReadOnlyList<SideId> winningSides) => UiKit.SetText(_heading, MatchStandings.WinnerLine(winningSides));

    /// <summary>Heads the screen "Draw": the last Teams standing fell in the same tick.</summary>
    public void ShowDraw() => UiKit.SetText(_heading, "Draw");

    /// <summary>Shows the winning Team with its Sides for 1v1 and 2v2, or the placings for FFA.</summary>
    public void ShowStandings(MatchFormat format, IReadOnlyList<SideId> winningSides, IReadOnlyList<IReadOnlyList<SideId>> placings)
    {
        string text = MatchStandings.Format(format, winningSides, placings);
        UiKit.SetText(_standingsText, text);
        _standingsText.Visible = !string.IsNullOrEmpty(text);
    }

    /// <summary>Lists who bought whom and when.</summary>
    public void ShowBuyouts(IReadOnlyList<Buyout> buyouts)
    {
        UiKit.SetText(_buyoutsText, BuyoutText.Lines(buyouts));
        _buyoutsText.Visible = buyouts.Count > 0;
    }

    /// <summary>States why the match ended, such as "HQ destroyed" or "&lt;side&gt; surrendered".</summary>
    public void ShowReason(MatchEndReason reason, SideId? losingSide)
    {
        _reasonText.Text = reason switch
        {
            MatchEndReason.Surrendered when losingSide.HasValue => $"{SideNames.Of(losingSide.Value)} surrendered",
            MatchEndReason.BoughtOut => "All rivals bought out",
            MatchEndReason.ClosingBell => "Closing Bell: the highest Worth wins",
            MatchEndReason.Renown => "The whole Map likes the winner",
            _ => "HQ destroyed",
        };
    }

    /// <summary>Fills the summary line and, when known, the final Stockpile: what is left, and the <paramref name="used"/> Goods even at 0.</summary>
    public void ShowSummary(string summary, GoodAmounts? stockpile, MatchGoods? goods, IReadOnlyCollection<DefinitionId> used)
    {
        _summaryText.Text = summary;
        _stockpileContainer.Visible = stockpile.HasValue;
        if (stockpile.HasValue)
        {
            _stockpileRow.ShownAtZero = used;
            _stockpileRow.SetCost(stockpile.Value, goods: goods);
        }
    }

    public void OnRestartPressed() => EmitSignal(SignalName.RestartRequested);

    public void OnBackToMatchSetupPressed() => EmitSignal(SignalName.BackToMatchSetupRequested);

    public void OnWatchReplayPressed() => EmitSignal(SignalName.WatchReplayRequested);

    public void OnQuitToTitlePressed() => EmitSignal(SignalName.QuitToTitleRequested);
}
