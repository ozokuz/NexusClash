using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// The work in a building with beds, a watch or a gate, authored in post_bar.tscn: one line of how it goes and, for its own player, one button: who gets the
/// Medicine first, the lamp on or off, or the gate left open. A rival who sees the building reads only what can be seen of it.
/// </summary>
public sealed partial class PostBar : VBoxContainer
{
    [Export] private Label _title = null!;
    [Export] private UiButton _button = null!;

    private MatchController? _match;
    private MatchOrder? _order;
    private TooltipContent _tooltip = new();

    public string TitleText => IsVisibleInTree() ? _title.Text : string.Empty;
    public UiButton Button => _button;

    public override void _Ready() => UiKit.AddTooltip(_button, () => _tooltip);

    /// <summary>Shows the work in <paramref name="building"/>, with its button when the player <paramref name="controls"/> it; hides for a building without any.</summary>
    public void Refresh(BuildingView building, MatchController? match, bool controls)
    {
        if (building.IsRemembered || match?.Definitions?.GetBuilding(building.Definition) is not BuildingRecord record || PostText.Of(building, record) is not { Length: > 0 } text)
        {
            Clear();
            return;
        }

        _match = match;
        UiKit.SetText(_title, text);
        (MatchOrder Order, string Label, TooltipContent Tooltip)? offered = controls ? PostText.ChoiceOf(building, record, match.Config?.Goods) : null;
        _order = offered?.Order;
        UiKit.SetActive(_button, offered != null);
        if (offered is { } choice)
        {
            _button.Text = choice.Label;
            _tooltip = choice.Tooltip;
        }

        UiKit.SetActive(this, true);
    }

    /// <summary>Hides the bar and forgets the building.</summary>
    public void Clear()
    {
        (_match, _order) = (null, null);
        UiKit.SetActive(this, false);
    }

    /// <summary>Connected to the button in post_bar.tscn.</summary>
    public void OnPressed()
    {
        if (_order is MatchOrder order)
        {
            HudOrders.Give(this, _match, order);
        }
    }
}
