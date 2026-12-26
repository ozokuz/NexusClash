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
/// The air of the selected Units, authored in air_bar.tscn: how long the emptiest tank lasts, what is wrong with the way back, and a button to go on whatever happens. It
/// shows only for Units of the player's own Team that carry air, so never in a world where nobody has to.
/// </summary>
public sealed partial class AirBar : VBoxContainer
{
    /// <summary>From how few seconds on the bar is red.</summary>
    private const int LowSeconds = 20;

    [Export] private UiBarRow _bar = null!;
    [Export] private Label _trouble = null!;
    [Export] private Control _buttons = null!;
    [Export] private UiButton _goOnButton = null!;

    private readonly List<UnitView> _units = [];
    private MatchController? _match;

    public UiButton GoOnButton => _goOnButton;
    public string LeftText => Visible ? _bar.ValueText : string.Empty;
    public string TroubleText => Visible && _trouble.Visible ? _trouble.Text : string.Empty;

    public override void _Ready() => UiKit.AddTooltip(_goOnButton, () => new TooltipContent
    {
        Title = "Go on",
        Body = "Finishes its job whatever is left in its tank. Without this it turns back in time by itself. Once the tank is empty it loses HP every second until it breathes again or dies.",
    });

    /// <summary>Shows the air of <paramref name="views"/>, with the button for the player's own.</summary>
    public void Refresh(IReadOnlyList<UnitView> views, MatchController? match, bool controls)
    {
        _units.Clear();
        _units.AddRange(views.Where(unit => unit.Detail?.Air != null));
        _match = match;
        UiKit.SetActive(this, _units.Count > 0);
        if (_units.Count == 0)
        {
            return;
        }

        AirView lowest = _units.Select(unit => unit.Detail!.Air!).MinBy(air => air.SecondsLeft)!;
        _bar.Set(lowest.PerMille / 1000f, AirText.Left(lowest), lowest.Trouble != AirTrouble.None || lowest.SecondsLeft <= LowSeconds ? UiStyles.BarFillPaused : UiStyles.BarFillGreen);
        AirView? stuck = _units.Select(unit => unit.Detail!.Air!).FirstOrDefault(air => air.IsEmpty) ?? _units.Select(unit => unit.Detail!.Air!).FirstOrDefault(air => air.Trouble != AirTrouble.None);
        string trouble = stuck == null ? string.Empty : AirText.Of(stuck);
        UiKit.SetActive(_trouble, trouble.Length > 0);
        UiKit.SetText(_trouble, trouble);

        List<AirView> own = [.. _units.Where(IsOwn).Select(unit => unit.Detail!.Air!)];
        UiKit.SetActive(_buttons, controls && own.Count > 0);
        _goOnButton.Interactable = own.Exists(air => !air.GoesOn);
        _goOnButton.ThemeTypeVariation = own.Exists(air => air.GoesOn) ? UiStyles.HudSmallAmberButton : UiStyles.HudSmallButton;
    }

    /// <summary>Hides the bar and forgets the Units.</summary>
    public void Clear()
    {
        _units.Clear();
        _match = null;
        UiKit.SetActive(this, false);
    }

    /// <summary>Connected to the Go on button.</summary>
    public void OnGoOnPressed()
    {
        List<EntityId> own = [.. _units.Where(IsOwn).Select(unit => unit.Id)];
        if (own.Count > 0)
        {
            HudOrders.Give(this, _match, MatchOrder.ForUnits(MatchOrderKind.GoOn, _match!.LocalSide, own));
        }
    }

    private bool IsOwn(UnitView unit) => _match?.ControlledSide == unit.Side;
}
