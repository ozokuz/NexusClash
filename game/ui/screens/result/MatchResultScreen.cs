using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Systems.Goods;
using NexusClash.Ui.Kit;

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

    [Export] private UiPanel card = null!;
    [Export] private Label heading = null!;
    [Export] private Label reasonText = null!;
    [Export] private Label standingsText = null!;
    [Export] private Label summaryText = null!;
    [Export] private HBoxContainer stockpileContainer = null!;
    [Export] private UiCostRow stockpileRow = null!;
    [Export] private Label statusText = null!;
    [Export] private UiButton restartButton = null!;
    [Export] private UiButton backToMatchSetupButton = null!;
    [Export] private UiButton watchReplayButton = null!;
    [Export] private UiButton quitToTitleButton = null!;

    public Control Root => this;
    public UiPanel Card => card;
    public Label Heading => heading;
    public Label ReasonText => reasonText;
    /// <summary>The winning Team with its Sides (1v1, 2v2) or the FFA placings.</summary>
    public Label StandingsText => standingsText;
    public Label SummaryText => summaryText;
    public HBoxContainer StockpileContainer => stockpileContainer;
    public UiCostRow StockpileRow => stockpileRow;
    /// <summary>The LAN session's state under the summary ("Waiting for Host…", "Guest left."); hidden when empty.</summary>
    public Label StatusText => statusText;
    public UiButton RestartButton => restartButton;
    public UiButton BackToMatchSetupButton => backToMatchSetupButton;
    /// <summary>Shown once the match's Replay is saved: on the Host at once, on a LAN Guest when it arrives.</summary>
    public UiButton WatchReplayButton => watchReplayButton;
    public UiButton QuitToTitleButton => quitToTitleButton;

    public override void _Ready()
    {
        stockpileRow.Configure(16f, 14);
        stockpileRow.ShowZeros = true;
        stockpileRow.SetCost(default);
    }

    /// <summary>
    /// Solo offers Restart, Back to Match setup and Quit to title. The LAN Host offers Back to Match
    /// setup and Quit to title; the LAN Guest only Leave, since the Host decides what happens next.
    /// <paramref name="status"/> shows the LAN session's state, hidden when empty.
    /// </summary>
    public void ConfigureFor(ResultScreenRole role, string status)
    {
        restartButton.Visible = role == ResultScreenRole.Solo;
        backToMatchSetupButton.Visible = role != ResultScreenRole.LanGuest;
        quitToTitleButton.Text = role == ResultScreenRole.LanGuest ? "Leave" : "Quit to title";
        UiKit.SetText(statusText, status);
        statusText.Visible = !string.IsNullOrEmpty(status);
    }

    /// <summary>Shows Watch Replay when the match's Replay can be watched.</summary>
    public void ShowWatchReplay(bool available) => watchReplayButton.Visible = available;

    /// <summary>
    /// Heads the screen with the winning Team ("Cyan wins", "Lime + Magenta win"), for a Spectator
    /// who played no Side, or "Draw" when nobody won.
    /// </summary>
    public void ShowWinner(IReadOnlyList<SideId> winningSides) => UiKit.SetText(heading, MatchStandings.WinnerLine(winningSides));

    /// <summary>Heads the screen "Draw": the last Teams standing fell in the same tick.</summary>
    public void ShowDraw() => UiKit.SetText(heading, "Draw");

    /// <summary>Shows the winning Team with its Sides for 1v1 and 2v2, or the placings for FFA.</summary>
    public void ShowStandings(MatchFormat format, IReadOnlyList<SideId> winningSides, IReadOnlyList<IReadOnlyList<SideId>> placings)
    {
        string text = MatchStandings.Format(format, winningSides, placings);
        UiKit.SetText(standingsText, text);
        standingsText.Visible = !string.IsNullOrEmpty(text);
    }

    /// <summary>States why the match ended: "HQ destroyed" or "&lt;side&gt; surrendered".</summary>
    public void ShowReason(MatchEndReason reason, SideId? losingSide)
    {
        reasonText.Text = reason == MatchEndReason.Surrendered && losingSide.HasValue
            ? $"{SideNames.Of(losingSide.Value)} surrendered"
            : "HQ destroyed";
    }

    /// <summary>Fills the summary line and, when known, the final Stockpile.</summary>
    public void ShowSummary(string summary, GoodAmounts? stockpile)
    {
        summaryText.Text = summary;
        stockpileContainer.Visible = stockpile.HasValue;
        if (stockpile.HasValue)
        {
            stockpileRow.SetCost(stockpile.Value);
        }
    }

    public void OnRestartPressed() => EmitSignal(SignalName.RestartRequested);

    public void OnBackToMatchSetupPressed() => EmitSignal(SignalName.BackToMatchSetupRequested);

    public void OnWatchReplayPressed() => EmitSignal(SignalName.WatchReplayRequested);

    public void OnQuitToTitlePressed() => EmitSignal(SignalName.QuitToTitleRequested);
}
