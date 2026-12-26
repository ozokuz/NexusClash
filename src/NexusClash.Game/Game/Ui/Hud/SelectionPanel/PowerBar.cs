using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Power;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// The power of the player's own building, authored in power_bar.tscn: what it makes, uses or stores, how its network does, and the circuit it
/// hangs on. It shows only in a Match mode with power, for what has a part in it.
/// </summary>
public sealed partial class PowerBar : VBoxContainer
{
    [Export] private Label _status = null!;
    [Export] private Label _network = null!;
    [Export] private Control _circuits = null!;

    /// <summary>One for each circuit, in the order power goes to them.</summary>
    [Export] private UiButton[] _circuitButtons = [];

    private BuildingView? _building;
    private MatchController? _match;

    public string StatusText => Visible ? _status.Text : string.Empty;
    public string NetworkText => Visible ? _network.Text : string.Empty;

    /// <summary>True while it offers a choice of circuit.</summary>
    public bool OffersCircuits => Visible && _circuits.Visible;

    public UiButton ButtonOf(PowerCircuit circuit) => _circuitButtons[(int)circuit];

    public override void _Ready()
    {
        AddTooltip(PowerCircuit.Vital, "Gets power before the others. For what must never stop, such as Turrets.");
        AddTooltip(PowerCircuit.Work, "Gets what Vital leaves. When that is too little, everything on it slows down alike.");
        AddTooltip(PowerCircuit.Rest, "Gets what is left over, so it goes dark first.");
    }

    /// <summary>Shows the power of <paramref name="building"/> when it is one the player <paramref name="controls"/>; hides for one without any.</summary>
    public void Refresh(BuildingView building, MatchController? match, bool controls)
    {
        if (!controls || building.Power is not { Detail: BuildingPowerDetail detail } power)
        {
            Clear();
            return;
        }

        (_building, _match) = (building, match);
        bool isDrive = match?.Definitions?.GetBuilding(building.Definition).Power?.Drive != null;
        string coldStart = PowerText.OfColdStart(detail.ColdStart);
        UiKit.SetText(_status, coldStart.Length > 0 ? coldStart : PowerText.Of(power, detail, isDrive));
        UiKit.SetActive(_network, !isDrive);
        UiKit.SetText(_network, PowerText.OfNetwork(detail.Island));
        UiKit.SetActive(_circuits, detail.Uses > 0);
        for (int i = 0; i < _circuitButtons.Length; i++)
        {
            _circuitButtons[i].ThemeTypeVariation = i == (int)detail.Circuit ? UiStyles.HudSmallAmberButton : UiStyles.HudSmallButton;
        }

        UiKit.SetActive(this, true);
    }

    /// <summary>Hides the bar and forgets the building.</summary>
    public void Clear()
    {
        (_building, _match) = (null, null);
        UiKit.SetActive(this, false);
    }

    /// <summary>Connected to the buttons, each bound to its circuit.</summary>
    public void OnCircuitPressed(int circuit)
    {
        if (_building is { Power.Detail: BuildingPowerDetail detail } building && (int)detail.Circuit != circuit)
        {
            HudOrders.Give(this, _match, MatchOrder.SetCircuit(building.Side, building.Id, (PowerCircuit)circuit));
        }
    }

    private void AddTooltip(PowerCircuit circuit, string body) =>
        UiKit.AddTooltip(ButtonOf(circuit), () => new TooltipContent { Title = $"{PowerText.NameOf(circuit)} circuit", Body = body });
}
