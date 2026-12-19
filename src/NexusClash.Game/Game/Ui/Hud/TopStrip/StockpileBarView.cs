using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Goods;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.TopStrip;

/// <summary>
/// The HUD's Stockpile bar ("StockpileBar"), authored in stockpile_bar.tscn: a rounded pill at
/// top centre with an icon and number per good, then the Robot cap as used/cap (amber at the cap).
/// The script binds the Side's Goods and Robot cap to the authored entries. The Goods have no change
/// event: the bar polls them from the local viewer's <see cref="MatchView"/> every frame and redraws
/// only when they change.
/// </summary>
public sealed partial class StockpileBarView : Node
{
    public const float EntryIconSize = 18f;

    [Export] private UiPanel _panel = null!;
    [Export] private PanelContainer _robotCapEntry = null!;
    [Export] private Label _robotCapUsed = null!;
    [Export] private Label _robotCapMax = null!;

    private readonly Dictionary<GoodType, Label> _amounts = new();
    private readonly Dictionary<GoodType, TextureRect> _icons = new();
    private SideState? _side;
    private MatchController? _match;
    private GoodAmounts? _shownGoods;
    private int _maxRobots = 24;

    public UiPanel Panel => _panel;
    public string AmountText(GoodType good) => _amounts.TryGetValue(good, out Label? label) ? label.Text : string.Empty;
    public TextureRect? IconOf(GoodType good) => _icons.TryGetValue(good, out TextureRect? rect) ? rect : null;
    public string RobotCapText => _robotCapUsed.Text + _robotCapMax.Text;
    public Color RobotCapColor => _robotCapUsed.GetThemeColor("font_color");
    public bool IsAtRobotCap => _side != null && UsedRobotCap() >= _maxRobots;

    public override void _Ready()
    {
        foreach (Node child in _panel.Content.GetChildren())
        {
            if (child is not StockpileEntry entry)
            {
                continue;
            }

            GoodType good = entry.Good;
            _amounts[good] = entry.Amount;
            _icons[good] = entry.Icon;
            entry.Icon.Texture = UiIcons.Good(good);
            UiKit.AddTooltip(entry, () => GoodTooltip(good));
        }

        _ = new UiHoverHighlight(_robotCapEntry, UiStyles.StockpileEntry, UiStyles.StockpileEntryHover);
        UiKit.AddTooltip(_robotCapEntry, RobotCapTooltip);
    }

    /// <summary>Shows <paramref name="sideState"/>'s Robot cap and the Goods it holds in <paramref name="match"/>.</summary>
    public void Bind(SideState? sideState, int robotCap, MatchController? match)
    {
        if (_side != null)
        {
            _side.RobotCapChanged -= HandleRobotCapChanged;
        }

        if (_match != null && GodotObject.IsInstanceValid(_match))
        {
            _match.ViewUpdated -= HandleViewUpdated;
        }

        _side = sideState;
        _match = match;
        if (_match != null)
        {
            _match.ViewUpdated += HandleViewUpdated;
        }

        _maxRobots = robotCap;
        _shownGoods = null;
        if (_side != null)
        {
            _side.RobotCapChanged += HandleRobotCapChanged;
        }

        Refresh();
    }

    public override void _ExitTree()
    {
        Bind(null, _maxRobots, null);
    }

    public override void _Process(double delta)
    {
        GoodAmounts? goods = CurrentGoods();
        if (goods.HasValue && !goods.Equals(_shownGoods))
        {
            ShowGoods(goods.Value);
        }
    }

    private void HandleRobotCapChanged(SideState _) => Refresh();

    private void HandleViewUpdated(MatchView _) => Refresh();

    public void Refresh()
    {
        if (_side == null)
        {
            return;
        }

        GoodAmounts? goods = CurrentGoods();
        if (goods.HasValue)
        {
            ShowGoods(goods.Value);
        }

        UiKit.SetText(_robotCapUsed, UsedRobotCap().ToString());
        UiKit.SetText(_robotCapMax, "/" + _maxRobots);
        string capVariation = (IsAtRobotCap ? UiTextStyle.StockpileAmountAmber : UiTextStyle.StockpileAmount).Variation;
        if (_robotCapUsed.ThemeTypeVariation != capVariation)
        {
            _robotCapUsed.ThemeTypeVariation = capVariation;
        }
    }

    /// <summary>The Side's Goods as the local viewer's <see cref="MatchView"/> shows them (the match itself on a LAN Guest).</summary>
    private GoodAmounts? CurrentGoods()
    {
        if (_side == null || _match == null || !GodotObject.IsInstanceValid(_match) || !_match.IsInitialized)
        {
            return null;
        }

        return _match.LastView is MatchView view ? view.SideOf(_side.Side)?.Goods : _match.GoodsOf(_side.Side);
    }

    private int UsedRobotCap()
    {
        if (_side == null)
        {
            return 0;
        }

        return _match != null && GodotObject.IsInstanceValid(_match) && _match.LastView?.SideOf(_side.Side)?.RobotCount is int count
            ? count
            : _side.UsedRobotCap;
    }

    private void ShowGoods(GoodAmounts goods)
    {
        _shownGoods = goods;
        for (int i = 0; i < GoodCatalog.All.Length; i++)
        {
            GoodType good = GoodCatalog.All[i];
            UiKit.SetText(_amounts[good], goods.Get(good).ToString());
        }
    }

    public TooltipContent GoodTooltip(GoodType good)
    {
        return new TooltipContent { Title = GoodCatalog.GetDisplayName(good), Body = GoodCatalog.GetUse(good) };
    }

    public TooltipContent RobotCapTooltip()
    {
        int alive = _side != null ? _side.LiveRobotCount : 0;
        int building = _side != null ? _side.ReservedRobotSlots : 0;
        return new TooltipContent
        {
            Title = "Robot cap",
            Body = $"{alive + building} of {_maxRobots} Robots: {alive} alive, {building} being built. Robots waiting in a Production queue do not count.",
            Warning = IsAtRobotCap ? "Robot cap reached" : null!
        };
    }
}
