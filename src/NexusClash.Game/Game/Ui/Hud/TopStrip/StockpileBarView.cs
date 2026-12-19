using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Goods;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.TopStrip;

/// <summary>
/// The HUD's Stockpile bar ("StockpileBar"), authored in stockpile_bar.tscn: a rounded pill at
/// top centre with an icon and number per good, then the Robot cap as used/cap (amber at the cap).
/// The script binds the Stockpile and Robot cap to the authored entries.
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
    private int _maxRobots = 24;

    public UiPanel Panel => _panel;
    public string AmountText(GoodType good) => _amounts.TryGetValue(good, out Label? label) ? label.Text : string.Empty;
    public TextureRect? IconOf(GoodType good) => _icons.TryGetValue(good, out TextureRect? rect) ? rect : null;
    public string RobotCapText => _robotCapUsed.Text + _robotCapMax.Text;
    public Color RobotCapColor => _robotCapUsed.GetThemeColor("font_color");
    public bool IsAtRobotCap => _side != null && _side.UsedRobotCap >= _maxRobots;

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

    public void Bind(SideState? sideState, int robotCap)
    {
        if (_side != null)
        {
            _side.RobotCapChanged -= HandleRobotCapChanged;
            _side.Stockpile.Changed -= HandleStockpileChanged;
        }

        _side = sideState;
        _maxRobots = robotCap;
        if (_side != null)
        {
            _side.RobotCapChanged += HandleRobotCapChanged;
            _side.Stockpile.Changed += HandleStockpileChanged;
        }

        Refresh();
    }

    public override void _ExitTree()
    {
        Bind(null, _maxRobots);
    }

    private void HandleRobotCapChanged(SideState _) => Refresh();
    private void HandleStockpileChanged(Stockpile _) => Refresh();

    public void Refresh()
    {
        if (_side == null)
        {
            return;
        }

        Stockpile stockpile = _side.Stockpile;
        for (int i = 0; i < GoodCatalog.All.Length; i++)
        {
            GoodType good = GoodCatalog.All[i];
            UiKit.SetText(_amounts[good], stockpile.Get(good).ToString());
        }

        UiKit.SetText(_robotCapUsed, _side.UsedRobotCap.ToString());
        UiKit.SetText(_robotCapMax, "/" + _maxRobots);
        string capVariation = (IsAtRobotCap ? UiTextStyle.StockpileAmountAmber : UiTextStyle.StockpileAmount).Variation;
        if (_robotCapUsed.ThemeTypeVariation != capVariation)
        {
            _robotCapUsed.ThemeTypeVariation = capVariation;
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
