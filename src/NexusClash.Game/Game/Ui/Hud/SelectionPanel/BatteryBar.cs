using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// The batteries of the selected Units, authored in battery_bar.tscn: what is left in the emptiest, whether they charge by themselves, and
/// buttons to charge now or to go on whatever happens. It shows only for Units of the player's own Team that have one.
/// </summary>
public sealed partial class BatteryBar : VBoxContainer
{
    [Export] private UiBarRow _bar = null!;
    [Export] private Label _trouble = null!;
    [Export] private Control _buttons = null!;
    [Export] private UiButton _autoChargeButton = null!;
    [Export] private UiButton _chargeButton = null!;
    [Export] private UiButton _goOnButton = null!;

    private readonly List<UnitView> _units = [];
    private MatchController? _match;

    public UiButton AutoChargeButton => _autoChargeButton;
    public UiButton ChargeButton => _chargeButton;
    public UiButton GoOnButton => _goOnButton;
    public string LeftText => Visible ? _bar.ValueText : string.Empty;
    public string TroubleText => Visible && _trouble.Visible ? _trouble.Text : string.Empty;

    public override void _Ready()
    {
        UiKit.AddTooltip(_autoChargeButton, () => new TooltipContent
        {
            Title = "Auto-charge",
            Body = "A Robot with a fifth of its battery left goes to charge by itself, and comes back to its job.",
        });
        UiKit.AddTooltip(_chargeButton, () => new TooltipContent
        {
            Title = "Charge now",
            Body = "Goes to the nearest place to charge, then back to its job. A right-click on a Charging Station picks which one.",
        });
        UiKit.AddTooltip(_goOnButton, () => new TooltipContent
        {
            Title = "Go on",
            Body = "Finishes its job whatever its battery says. If that runs out first, it stands where it is until another gives it some charge.",
        });
    }

    /// <summary>Shows the batteries of <paramref name="views"/>, with buttons for the player's own.</summary>
    public void Refresh(IReadOnlyList<UnitView> views, MatchController? match, bool controls)
    {
        _units.Clear();
        _units.AddRange(views.Where(unit => unit.Detail?.Battery != null));
        _match = match;
        UiKit.SetActive(this, _units.Count > 0);
        if (_units.Count == 0)
        {
            return;
        }

        BatteryView lowest = _units.Select(unit => unit.Detail!.Battery!).MinBy(battery => battery.PerMille)!;
        _bar.Set(lowest.PerMille / 1000f, BatteryText.Left(lowest), lowest.Trouble != ChargeTrouble.None || lowest.IsFlat ? UiStyles.BarFillPaused : UiStyles.BarFillGreen);
        string trouble = _units.Select(unit => unit.Detail!.Battery!).FirstOrDefault(battery => battery.Trouble != ChargeTrouble.None) is BatteryView stuck
            ? $"Goes flat: {BatteryText.Why(stuck.Trouble)}"
            : string.Empty;
        UiKit.SetActive(_trouble, trouble.Length > 0);
        UiKit.SetText(_trouble, trouble);

        List<BatteryView> own = [.. OwnBatteries()];
        UiKit.SetActive(_buttons, controls && own.Count > 0);
        int on = own.Count(battery => battery.AutoCharge);
        _autoChargeButton.Text = on == own.Count ? "Auto-charge: On" : on == 0 ? "Auto-charge: Off" : "Auto-charge: Some";
        _chargeButton.Interactable = own.Exists(battery => battery is { Phase: ChargePhase.None, PerMille: > 0 and < 1000 });
        _goOnButton.Interactable = own.Exists(battery => !battery.GoesOn && !battery.IsFlat);
        _goOnButton.ThemeTypeVariation = own.Exists(battery => battery.GoesOn) ? UiStyles.HudSmallAmberButton : UiStyles.HudSmallButton;
    }

    /// <summary>Hides the bar and forgets the Units.</summary>
    public void Clear()
    {
        _units.Clear();
        _match = null;
        UiKit.SetActive(this, false);
    }

    /// <summary>Connected to the Auto-charge button: on for all of them unless every one has it on already.</summary>
    public void OnAutoChargePressed() => Give(MatchOrderKind.SetAutoCharge, OwnBatteries().Any(battery => !battery.AutoCharge) ? 1 : 0);

    /// <summary>Connected to the Charge button.</summary>
    public void OnChargePressed() => Give(MatchOrderKind.GoCharge);

    /// <summary>Connected to the Go on button.</summary>
    public void OnGoOnPressed() => Give(MatchOrderKind.GoOn);

    private IEnumerable<BatteryView> OwnBatteries() => _units.Where(IsOwn).Select(unit => unit.Detail!.Battery!);

    private bool IsOwn(UnitView unit) => _match?.ControlledSide == unit.Side;

    private void Give(MatchOrderKind kind, int value = 0)
    {
        List<EntityId> own = [.. _units.Where(IsOwn).Select(unit => unit.Id)];
        if (own.Count > 0)
        {
            HudOrders.Give(this, _match, MatchOrder.ForUnits(kind, _match!.LocalSide, own) with { Value = value });
        }
    }
}
