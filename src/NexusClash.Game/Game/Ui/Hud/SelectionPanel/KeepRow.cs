using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>How much of a Good the selected HQ or Depot keeps when Carts come for it, authored in keep_row.tscn. The Order goes out when the slider is let go.</summary>
public sealed partial class KeepRow : HBoxContainer
{
    [Export] private TextureRect _icon = null!;
    [Export] private HSlider _slider = null!;
    [Export] private Label _label = null!;

    private BuildingView? _depot;
    private DefinitionId _good;
    private MatchController? _match;
    private bool _isHeld;

    public HSlider Slider => _slider;
    public string LabelText => _label.Text;

    public override void _Ready() => UiKit.AddTooltip(this, () => new TooltipContent
    {
        Title = "Keep",
        Body = $"Carts take only what is over this from here, so that the buildings around still get their {_match?.Config.Goods.GetDisplayName(_good)}.",
    });

    public void Show(BuildingView depot, StoreView store, DefinitionId good, MatchController match)
    {
        bool isOther = _depot?.Id != depot.Id || _good != good;
        (_depot, _good, _match) = (depot, good, match);
        _icon.Texture = match.Config.Goods.GetIcon(good);
        _slider.MaxValue = store.Room;
        if (!_isHeld || isOther)
        {
            _isHeld = false;
            _slider.SetValueNoSignal(store.Keeps[good]);
            ShowAmount();
        }
    }

    public void OnDragStarted() => _isHeld = true;

    /// <summary>Connected to the slider: the wheel and the keys change it without a drag.</summary>
    public void OnValueChanged(double value)
    {
        ShowAmount();
        if (!_isHeld)
        {
            Give();
        }
    }

    public void OnDragEnded(bool changed)
    {
        _isHeld = false;
        if (changed)
        {
            Give();
        }
    }

    private void Give()
    {
        if (_depot is BuildingView depot)
        {
            HudOrders.Give(this, _match, MatchOrder.SetKeep(depot.Side, depot.Id, _good, (int)_slider.Value));
        }
    }

    private void ShowAmount() => UiKit.SetText(_label, _slider.Value > 0 ? $"Keep {(int)_slider.Value}" : "Keep none");
}
