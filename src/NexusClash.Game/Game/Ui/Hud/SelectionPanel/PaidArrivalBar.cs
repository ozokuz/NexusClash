using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// The Info card's switch for one of the player's own buildings that takes a Good to bring its next Unit sooner,
/// authored in paid_arrival_bar.tscn: it turns that on and off, and says whether it was paid this time.
/// </summary>
public sealed partial class PaidArrivalBar : HBoxContainer
{
    [Export] private Label _statusLabel = null!;
    [Export] private UiButton _button = null!;

    private BuildingView? _building;
    private MatchController? _match;

    public bool IsShown => Visible;
    public UiButton Button => _button;
    public string StatusText => _statusLabel.Text;

    private PaidArrivalView? Paid => _building?.Detail?.Arrivals?.Paid;

    public override void _Ready() => UiKit.AddTooltip(_button, Tooltip);

    /// <summary>Shows the switch for <paramref name="building"/> when it takes a Good for its arrivals and the player <paramref name="controls"/> it, or else hides it.</summary>
    public void Refresh(BuildingView building, MatchController? match, bool controls)
    {
        if (!controls || building.Detail?.Arrivals?.Paid is not PaidArrivalView paid)
        {
            Clear();
            return;
        }

        _building = building;
        _match = match;
        UiKit.SetActive(this, true);
        _button.Text = paid.IsOn ? $"Stop paying {PriceText(paid)}" : $"Pay {PriceText(paid)}";
        _button.ThemeTypeVariation = paid.IsOn ? UiStyles.HudSmallAmberButton : UiStyles.HudSmallButton;
        UiKit.SetText(_statusLabel, paid.IsPaid ? "Paid: comes sooner" : paid.IsOn ? "Not paid yet" : "Not paying");
    }

    /// <summary>Hides the switch and forgets the building.</summary>
    public void Clear()
    {
        _building = null;
        _match = null;
        UiKit.SetActive(this, false);
    }

    public TooltipContent Tooltip() => new()
    {
        Title = Paid is { IsOn: true } ? "Stop paying" : "Pay for arrivals",
        Body = Paid is not PaidArrivalView paid ? string.Empty
            : $"While this is on, it takes {PriceText(paid)} once for each new arrival, which cuts the time left by {Mathf.RoundToInt(paid.TimeCut * 100f)}%.{LateText(paid)}",
    };

    private static string LateText(PaidArrivalView paid) =>
        paid.LeastTimeLeft > 0f ? $" It takes nothing once less than {Mathf.RoundToInt(paid.LeastTimeLeft * 100f)}% of the time is left." : string.Empty;

    private string PriceText(PaidArrivalView paid) => $"{paid.Cost.Amount} {(_match?.Config?.Goods ?? MatchGoods.Shipped).GetDisplayName(paid.Cost.Good)}";

    /// <summary>Connected to the button in paid_arrival_bar.tscn.</summary>
    public void OnPayPressed()
    {
        if (_building is not BuildingView building || Paid is not PaidArrivalView paid || _match is not MatchController match
            || LanSession.From(this) is { IsLanMatch: true, IsGameplayReady: false })
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        match.Submit(
            MatchOrder.SetPaidArrivals(building.Side, building.Id, !paid.IsOn),
            outcome => match.ReportRefusal(OrderRejectionText.Format(outcome)));
    }
}
