using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Flow;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>One line of the selected HQ or Depot, authored in line_row.tscn: where it goes, how many Carts drive on it, what they bring there and what back.</summary>
public sealed partial class LineRow : VBoxContainer
{
    private const int IconWidth = 18;

    [Export] private Label _endLabel = null!;
    [Export] private Label _cartsLabel = null!;
    [Export] private UiButton _fewerButton = null!;
    [Export] private UiButton _moreButton = null!;
    [Export] private UiButton _removeButton = null!;
    [Export] private OptionButton _good = null!;
    [Export] private OptionButton _return = null!;
    [Export] private Label _thereLabel = null!;
    [Export] private Label _backLabel = null!;
    [Export] private Control _convoyRow = null!;
    [Export] private OptionButton _convoy = null!;
    [Export] private Label _convoyLabel = null!;

    private readonly List<DefinitionId> _goods = [];
    private readonly List<int> _departures = [];
    private MatchController? _match;

    public LineView? Line { get; private set; }

    public string EndText => _endLabel.Text;
    public string CartsText => _cartsLabel.Text;
    public OptionButton Good => _good;
    public OptionButton Return => _return;

    /// <summary>When its Carts leave: each when it is full, or together so often.</summary>
    public OptionButton Convoy => _convoy;
    public string ConvoyText => _convoyRow.Visible ? _convoyLabel.Text : string.Empty;
    public UiButton MoreButton => _moreButton;
    public UiButton RemoveButton => _removeButton;

    public override void _Ready()
    {
        UiKit.AddTooltip(_good, () => new TooltipContent { Title = "What they bring", Body = "Carts wait until they are full, but no longer than a while." });
        UiKit.AddTooltip(_return, () => new TooltipContent { Title = "What they bring back", Body = "Without it they come back empty." });
        UiKit.AddTooltip(_convoy, () => new TooltipContent
        {
            Title = "When they leave",
            Body = $"Together they go as a convoy: up to {_match?.Definitions?.ModeOrDefault(_match.Config.Mode).Carts?.Convoy?.MaxCarts} Carts, at full speed on any road. Right-click the convoy with fighters to have them walk along.",
        });
        UiKit.AddTooltip(_removeButton, () => new TooltipContent { Title = "Delete this line", Body = "Its Carts unload at the nearest Depot and wait for another line." });
    }

    /// <summary>Shows <paramref name="line"/>, which has one of its ends at <paramref name="at"/>.</summary>
    /// <param name="cycleSeconds">How long the cycles are that deliveries are counted in.</param>
    public void Show(LineView line, BuildingView at, MatchController match, float cycleSeconds)
    {
        (Line, _match) = (line, match);
        bool leaves = line.From == at.Id;
        MatchView view = match.LastView!;
        UiKit.SetText(_endLabel, view.TryGetBuilding(leaves ? line.To : line.From, out BuildingView end)
            ? $"{(leaves ? "To" : "From")} {match.Config.Buildings.GetDisplayName(end.Definition)}, {Whereabouts(at, end)}"
            : string.Empty);
        UiKit.SetText(_cartsLabel, $"{line.Carts}/{line.Wanted} {(line.Wanted == 1 ? "Cart" : "Carts")}");
        _cartsLabel.ThemeTypeVariation = (line.Carts < line.Wanted ? UiTextStyle.SmallBoldAmber : UiTextStyle.SmallBold).Variation;
        _fewerButton.Interactable = line.Wanted > 0;
        ShowChoices(match.Config.Goods);
        Choose(_good, _goods.IndexOf(line.Good));
        Choose(_return, line.ReturnGood is DefinitionId back ? _goods.IndexOf(back) + 1 : 0);
        UiKit.SetText(_thereLabel, FlowText.Rate(line, FlowText.There(line, view.Tick, cycleSeconds), view.Tick, cycleSeconds));
        UiKit.SetText(_backLabel, line.ReturnGood == null ? string.Empty : FlowText.Rate(line, FlowText.Back(line, view.Tick, cycleSeconds), view.Tick, cycleSeconds));
        ShowConvoy(line, match);
    }

    private void ShowConvoy(LineView line, MatchController match)
    {
        ConvoyRecord? rules = match.Definitions?.ModeOrDefault(match.Config.Mode).Carts?.Convoy;
        UiKit.SetActive(_convoyRow, rules != null && match.LockTextOf(line.Side, BuildRights.Convoy, place: match.LastView?.TryGetBuilding(line.From, out BuildingView from) == true ? from.Position : null) == null);
        if (rules == null || !_convoyRow.Visible)
        {
            return;
        }

        if (!_departures.SequenceEqual(rules.Departures))
        {
            _departures.Clear();
            _departures.AddRange(rules.Departures);
            _convoy.Clear();
            _convoy.AddItem("Each when it is full");
            foreach (int seconds in _departures)
            {
                _convoy.AddItem($"Together every {KnowHowText.Clock(seconds)}");
            }
        }

        Choose(_convoy, _departures.IndexOf(line.DepartEvery) + 1);
        UiKit.SetText(_convoyLabel, line.DepartEvery == 0 ? string.Empty
            : $"In {KnowHowText.Clock(line.LeavesIn)}, {(line.Escorts == 0 ? "no fighters" : line.Escorts == 1 ? "1 fighter" : $"{line.Escorts} fighters")}");
    }

    /// <summary>"24 m NE": tells two Depots apart.</summary>
    internal static string Whereabouts(BuildingView from, BuildingView to)
    {
        var way = new Vector2(to.Position.X - from.Position.X, to.Position.Z - from.Position.Z);
        string[] names = ["E", "SE", "S", "SW", "W", "NW", "N", "NE"];
        return $"{Mathf.RoundToInt(way.Length())} m {names[Mathf.PosMod(Mathf.RoundToInt(way.Angle() / (Mathf.Tau / 8f)), 8)]}";
    }

    private void ShowChoices(MatchGoods goods)
    {
        if (_goods.SequenceEqual(goods.ButPapers))
        {
            return;
        }

        _goods.Clear();
        _goods.AddRange(goods.ButPapers);
        _good.Clear();
        _return.Clear();
        _return.AddItem("Nothing");
        foreach (DefinitionId good in _goods)
        {
            foreach (OptionButton choice in new[] { _good, _return })
            {
                choice.AddIconItem(goods.GetIcon(good), goods.GetDisplayName(good));
                choice.GetPopup().SetItemIconMaxWidth(choice.ItemCount - 1, IconWidth);
            }
        }
    }

    /// <summary>Leaves an open list alone.</summary>
    private static void Choose(OptionButton choice, int index)
    {
        if (choice.Selected != index && !choice.GetPopup().Visible)
        {
            choice.Selected = index;
        }
    }

    /// <summary>Connected to the buttons round the number of Carts, bound to -1 and 1.</summary>
    public void OnCartsPressed(int by) => Give(line => MatchOrder.ForBuilding(MatchOrderKind.SetLineCarts, line.Side, line.Id, line.Wanted + by));

    public void OnRemovePressed() => Give(line => MatchOrder.ForBuilding(MatchOrderKind.RemoveLine, line.Side, line.Id));

    public void OnGoodSelected(int index) => Give(line => MatchOrder.SetLineGood(line.Side, line.Id, _goods[index]));

    public void OnReturnSelected(int index) => Give(line => MatchOrder.SetLineReturn(line.Side, line.Id, index == 0 ? null : _goods[index - 1]));

    public void OnConvoySelected(int index) => Give(line => MatchOrder.SetConvoy(line.Side, line.Id, index == 0 ? 0 : _departures[index - 1]));

    private void Give(System.Func<LineView, MatchOrder> orderFor)
    {
        if (Line is LineView line)
        {
            HudOrders.Give(this, _match, orderFor(line));
        }
    }
}
