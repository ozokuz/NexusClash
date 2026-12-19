using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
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

    [Export] private UiPanel panel = null!;
    [Export] private PanelContainer robotCapEntry = null!;
    [Export] private Label robotCapUsed = null!;
    [Export] private Label robotCapMax = null!;

    private readonly Dictionary<GoodType, Label> amounts = new();
    private readonly Dictionary<GoodType, TextureRect> icons = new();
    private SideState? side;
    private int maxRobots = 24;

    public UiPanel Panel => panel;
    public string AmountText(GoodType good) => amounts.TryGetValue(good, out Label? label) ? label.Text : string.Empty;
    public TextureRect? IconOf(GoodType good) => icons.TryGetValue(good, out TextureRect? rect) ? rect : null;
    public string RobotCapText => robotCapUsed.Text + robotCapMax.Text;
    public Color RobotCapColor => robotCapUsed.GetThemeColor("font_color");
    public bool IsAtRobotCap => side != null && side.UsedRobotCap >= maxRobots;

    public override void _Ready()
    {
        foreach (Node child in panel.Content.GetChildren())
        {
            if (child is not StockpileEntry entry)
            {
                continue;
            }

            GoodType good = entry.Good;
            amounts[good] = entry.Amount;
            icons[good] = entry.Icon;
            entry.Icon.Texture = UiIcons.Good(good);
            UiKit.AddTooltip(entry, () => GoodTooltip(good));
        }

        _ = new UiHoverHighlight(robotCapEntry, UiStyles.StockpileEntry, UiStyles.StockpileEntryHover);
        UiKit.AddTooltip(robotCapEntry, RobotCapTooltip);
    }

    public void Bind(SideState? sideState, int robotCap)
    {
        if (side != null)
        {
            side.RobotCapChanged -= HandleRobotCapChanged;
            side.Stockpile.Changed -= HandleStockpileChanged;
        }

        side = sideState;
        maxRobots = robotCap;
        if (side != null)
        {
            side.RobotCapChanged += HandleRobotCapChanged;
            side.Stockpile.Changed += HandleStockpileChanged;
        }

        Refresh();
    }

    public override void _ExitTree()
    {
        Bind(null, maxRobots);
    }

    private void HandleRobotCapChanged(SideState _) => Refresh();
    private void HandleStockpileChanged(Stockpile _) => Refresh();

    public void Refresh()
    {
        if (side == null)
        {
            return;
        }

        Stockpile stockpile = side.Stockpile;
        for (int i = 0; i < GoodCatalog.All.Length; i++)
        {
            GoodType good = GoodCatalog.All[i];
            UiKit.SetText(amounts[good], stockpile.Get(good).ToString());
        }

        UiKit.SetText(robotCapUsed, side.UsedRobotCap.ToString());
        UiKit.SetText(robotCapMax, "/" + maxRobots);
        string capVariation = (IsAtRobotCap ? UiTextStyle.StockpileAmountAmber : UiTextStyle.StockpileAmount).Variation;
        if (robotCapUsed.ThemeTypeVariation != capVariation)
        {
            robotCapUsed.ThemeTypeVariation = capVariation;
        }
    }

    public TooltipContent GoodTooltip(GoodType good)
    {
        return new TooltipContent { Title = GoodCatalog.GetDisplayName(good), Body = GoodCatalog.GetUse(good) };
    }

    public TooltipContent RobotCapTooltip()
    {
        int alive = side != null ? side.LiveRobotCount : 0;
        int building = side != null ? side.ReservedRobotSlots : 0;
        return new TooltipContent
        {
            Title = "Robot cap",
            Body = $"{alive + building} of {maxRobots} Robots: {alive} alive, {building} being built. Robots waiting in a Production queue do not count.",
            Warning = IsAtRobotCap ? "Robot cap reached" : null!
        };
    }
}
