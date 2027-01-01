using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Shocks;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>The fire of a building of the player's own, authored in warmth_bar.tscn: how long its fuel lasts, and a button for what it does in a cold Storm. It shows only in a world where things freeze.</summary>
public sealed partial class WarmthBar : VBoxContainer
{
    [Export] private Label _fuelLabel = null!;
    [Export] private UiButton _burnButton = null!;

    private BuildingView? _building;
    private MatchController? _match;

    public string FuelText => Visible ? _fuelLabel.Text : string.Empty;
    public UiButton BurnButton => _burnButton;

    public override void _Ready() => UiKit.AddTooltip(_burnButton, () => new TooltipContent
    {
        Title = "In a cold Storm",
        Body = "It burns twice as much and warms as much ground as ever, or it burns as usual and warms only the ground close by.",
    });

    /// <summary>Shows the fire of <paramref name="building"/> when it has one and is one the player <paramref name="controls"/>.</summary>
    public void Refresh(BuildingView building, MatchController? match, bool controls)
    {
        if (!controls || match is not { WarmGround: not null, Definitions: MatchDefinitions definitions } || definitions.GetBuilding(building.Definition).Hearth is not HearthRecord hearth)
        {
            Clear();
            return;
        }

        (_building, _match) = (building, match);
        string fuel = match.Config.Goods.GetDisplayName(hearth.Good);
        int left = building.StoreFor(StoreRole.InTray)?.Held[hearth.Good] ?? 0;
        UiKit.SetText(_fuelLabel, building.Conditions.HasFlag(BuildingConditionFlags.NoAir) ? $"The fire is out: it needs {fuel}"
            : left > 0 ? $"{fuel} for {ShockText.Clock(left * hearth.Seconds)}" : $"Burns its last {fuel}");
        bool staysLow = building.Conditions.HasFlag(BuildingConditionFlags.FireLow);
        _burnButton.Text = staysLow ? "Burns low in a Storm" : "Burns double in a Storm";
        _burnButton.ThemeTypeVariation = staysLow ? UiStyles.HudSmallButton : UiStyles.HudSmallAmberButton;
        UiKit.SetActive(this, true);
    }

    /// <summary>Hides the bar and forgets the building.</summary>
    public void Clear()
    {
        (_building, _match) = (null, null);
        UiKit.SetActive(this, false);
    }

    /// <summary>Connected to the button: has the fire burn double in a cold Storm, or low.</summary>
    public void OnBurnPressed()
    {
        if (_building is BuildingView building)
        {
            HudOrders.Give(this, _match, MatchOrder.SetHearth(building.Side, building.Id, burnsDouble: building.Conditions.HasFlag(BuildingConditionFlags.FireLow)));
        }
    }
}
