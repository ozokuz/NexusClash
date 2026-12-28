using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.TopStrip;

/// <summary>
/// What the player's Side makes, uses and stores of power, authored in power_panel.tscn: three columns at the top of the panel of the stock. It polls the
/// <see cref="MatchView"/> each frame, and shows only in a Match mode with power.
/// </summary>
public sealed partial class PowerPanel : PanelContainer
{
    [Export] private Label _made = null!;
    [Export] private Label _used = null!;
    [Export] private Label _stored = null!;
    [Export] private UiButton _switch = null!;

    private MatchController? _match;

    /// <summary>Whose power it shows; none for a Spectator.</summary>
    private SideId? _side;
    private bool _isOff;

    /// <summary>The name of the kind of Storm that burns networks out; null where none does.</summary>
    private string? _surge;

    /// <summary>Whether this match has power.</summary>
    public bool HasPower => Visible;

    /// <summary>The main switch; hidden in a world whose Storms harm no power network.</summary>
    public UiButton SwitchButton => _switch;

    /// <summary>"90 / 60 of 80 / 25%", as the columns stand.</summary>
    public string Text => $"{_made.Text} / {_used.Text} / {_stored.Text}";

    public override void _Ready()
    {
        UiKit.AddTooltip(this, () => new TooltipContent
        {
            Title = "Power",
            Body = "Generators make it and Pylons carry it. What nobody uses is lost, unless an Accumulator stores it. Pylons that don't hang together don't share.",
        });
        UiKit.AddTooltip(_switch, () => new TooltipContent
        {
            Title = _isOff ? "Switch the power on" : "Switch the power off",
            Body = $"A {_surge} burns out the weakest point of every network that runs. While your power is off nothing of yours has any, and no {_surge} harms it.",
        });
    }

    public void Bind(MatchController? match, SideId? side)
    {
        (_match, _side) = (match, side);
        Refresh();
    }

    public override void _Process(double delta) => Refresh();

    /// <summary>Shows what the last view says.</summary>
    public void Refresh()
    {
        PowerTotalsView? power = _side is SideId side && _match != null && IsInstanceValid(_match) ? _match.LastView?.SideOf(side)?.Power : null;
        UiKit.SetActive(this, power != null);
        if (power == null)
        {
            return;
        }

        _isOff = power.IsSwitchedOff;
        _surge = _match!.Config.PlayedEnvironment.Storm?.SurgeName;
        UiKit.SetActive(_switch, _match.ControlledSide == _side && _surge != null);
        _switch.Text = _isOff ? "Switch on" : "Switch off";
        _switch.ThemeTypeVariation = _isOff ? UiStyles.HudSmallAmberButton : UiStyles.HudSmallButton;
        UiKit.SetText(_made, power.Made.ToString());
        UiKit.SetText(_used, power.IsShort ? $"{power.Used} of {power.Wanted}" : power.Used.ToString());
        UiKit.SetText(_stored, power.Room > 0 ? $"{Mathf.CeilToInt(100f * power.Stored / power.Room)}%" : "0");
        string variation = power.IsShort ? UiTextStyle.SmallBoldAmber.Variation : UiTextStyle.SmallBold.Variation;
        if (_used.ThemeTypeVariation != variation)
        {
            _used.ThemeTypeVariation = variation;
        }
    }

    /// <summary>Connected to the main switch.</summary>
    public void OnSwitchPressed()
    {
        if (_match != null && _side is SideId side)
        {
            HudOrders.Give(this, _match, MatchOrder.SwitchPower(side, on: _isOff));
        }
    }
}
