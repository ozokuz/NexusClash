using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Goods;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.TopStrip;

/// <summary>
/// The HUD's Stockpile bar ("StockpileBar"), authored in stockpile_bar.tscn: a rounded pill at
/// top centre with an icon and number per good, then the Robot cap as used/cap (amber at the cap).
/// The script adds an entry (stockpile_entry.tscn) for each Good of the Good catalog, shows those the
/// Side's Faction uses and binds the Side's Goods and Robot cap. The Goods have no change
/// event: the bar polls them from the local viewer's <see cref="MatchView"/> every frame and redraws
/// only when they change.
/// </summary>
public sealed partial class StockpileBarView : Node
{
    public const float EntryIconSize = 18f;

    [Export] private PackedScene _entryScene = null!;
    [Export] private UiPanel _panel = null!;
    [Export] private PanelContainer _robotCapEntry = null!;
    [Export] private Label _robotCapUsed = null!;
    [Export] private Label _robotCapMax = null!;

    private readonly Dictionary<DefinitionId, Label> _amounts = new();
    private readonly Dictionary<DefinitionId, StockpileEntry> _entries = new();
    private SideState? _side;
    private MatchController? _match;
    private GoodAmounts? _shownGoods;

    public UiPanel Panel => _panel;
    public string AmountText(DefinitionId good) => _amounts.TryGetValue(good, out Label? label) ? label.Text : string.Empty;
    public TextureRect? IconOf(DefinitionId good) => _entries.TryGetValue(good, out StockpileEntry? entry) ? entry.Icon : null;

    /// <summary>True when the bar has an entry for <paramref name="good"/>: the Side's Faction uses it.</summary>
    public bool IsShown(DefinitionId good) => _entries.TryGetValue(good, out StockpileEntry? entry) && entry.Visible;
    public string RobotCapText => _robotCapUsed.Text + _robotCapMax.Text;
    public Color RobotCapColor => _robotCapUsed.GetThemeColor("font_color");
    public bool IsAtRobotCap => RobotCap > 0 && UsedRobotCap() >= RobotCap;
    private int RobotCap => _side?.RobotCap ?? 0;

    public override void _Ready()
    {
        foreach (DefinitionId good in GoodCatalog.All)
        {
            StockpileEntry entry = _entryScene.Instantiate<StockpileEntry>();
            entry.Name = $"Good_{good.Value.ToPascalCase()}";
            entry.ShowGood(good);
            _panel.Content.AddChild(entry);
            _panel.Content.MoveChild(entry, _amounts.Count);
            _amounts.Add(good, entry.Amount);
            _entries.Add(good, entry);
            UiKit.AddTooltip(entry, () => GoodTooltip(good));
        }

        _ = new UiHoverHighlight(_robotCapEntry, UiStyles.StockpileEntry, UiStyles.StockpileEntryHover);
        UiKit.AddTooltip(_robotCapEntry, RobotCapTooltip);
    }

    /// <summary>Shows <paramref name="sideState"/>'s Robot cap and the Goods it holds in <paramref name="match"/>.</summary>
    public void Bind(SideState? sideState, MatchController? match)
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

        _shownGoods = null;
        ShowGoodsUsed();
        if (_side != null)
        {
            _side.RobotCapChanged += HandleRobotCapChanged;
        }

        Refresh();
    }

    public override void _ExitTree()
    {
        Bind(null, null);
    }

    public override void _Process(double delta)
    {
        GoodAmounts? goods = CurrentGoods();
        if (goods.HasValue && !goods.Equals(_shownGoods))
        {
            ShowGoods(goods.Value);
        }
    }

    /// <summary>Shows an entry for each Good the Side's Faction uses, and for every Good without a match.</summary>
    private void ShowGoodsUsed()
    {
        if (_side == null || _match?.Definitions is not MatchDefinitions definitions)
        {
            return;
        }

        ValueList<DefinitionId> used = definitions.GoodsUsedBy(_match.Config.FactionOf(_side.Side));
        foreach ((DefinitionId good, StockpileEntry entry) in _entries)
        {
            entry.Visible = used.Contains(good);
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
        UiKit.SetText(_robotCapMax, "/" + RobotCap);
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

        return _match.LastView?.SideOf(_side.Side)?.Goods;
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
        foreach ((DefinitionId good, Label amount) in _amounts)
        {
            UiKit.SetText(amount, goods[good].ToString());
        }
    }

    public TooltipContent GoodTooltip(DefinitionId good)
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
            Body = $"{alive + building} of {RobotCap} Robots: {alive} alive, {building} being built. Robots waiting in a Production queue do not count.",
            Warning = IsAtRobotCap ? "Robot cap reached" : null!
        };
    }
}
