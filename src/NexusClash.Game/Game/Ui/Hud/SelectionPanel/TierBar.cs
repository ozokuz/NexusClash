using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// The Tier of an HQ, authored in tier_bar.tscn. For the main HQ of the player's own and for a colony it also has the way to the next one: what the Bill asks for and how much of
/// it was brought, what the Tier needs besides, and the button that puts the Bill on the HQ or takes it off. It shows only in a Match mode with Tiers.
/// </summary>
public sealed partial class TierBar : VBoxContainer
{
    [Export] private Label _title = null!;
    [Export] private Control _next = null!;
    [Export] private Label _nextTitle = null!;
    [Export] private UiButton _startButton = null!;
    [Export] private Container _linesRoot = null!;
    [Export] private PackedScene _lineScene = null!;
    [Export] private Label _met = null!;
    [Export] private Label _missing = null!;
    [Export] private Label _opens = null!;
    [Export] private Label _expects = null!;
    [Export] private Label _status = null!;

    private readonly List<BillRow> _lines = [];
    private BuildingView? _building;
    private MatchController? _match;
    private SideTierView? _tier;
    private BuildRights? _rights;

    public string TitleText => Visible ? _title.Text : string.Empty;
    public string NextText => _next.IsVisibleInTree() ? _nextTitle.Text : string.Empty;
    public string StatusText => _status.IsVisibleInTree() ? _status.Text : string.Empty;

    /// <summary>What the next Tier needs besides its Bill, met and missing.</summary>
    public string NeedsText => string.Join("\n", new[] { _missing, _met }.Where(label => label.IsVisibleInTree()).Select(label => label.Text));

    /// <summary>What the next Tier opens, and what its people expect from then on; both only until the Bill is on the HQ.</summary>
    public string PromiseText => string.Join("\n", new[] { _opens, _expects }.Where(label => label.IsVisibleInTree()).Select(label => label.Text));

    /// <summary>Puts the Bill on the HQ, or takes it off.</summary>
    public UiButton StartButton => _startButton;

    public IReadOnlyList<BillRow> Lines => [.. _lines.Where(row => row.IsVisibleInTree())];

    public override void _Ready() => UiKit.AddTooltip(_startButton, StartTooltip);

    /// <summary>Shows the Tier of HQ <paramref name="building"/>, with the way to the next one for whoever may know it and buttons when the player <paramref name="controls"/> it.</summary>
    public void Refresh(BuildingView building, MatchController? match, bool controls)
    {
        if (building.Tier is not int shown || match is not { LastView: MatchView view, Definitions: MatchDefinitions definitions } || view.SideOf(building.Side)?.Tier is not SideTierView tier)
        {
            Clear();
            return;
        }

        bool isColony = tier.Colony?.Upgrade?.Hq == building.Id;
        tier = isColony ? tier.Colony! : tier;
        (_building, _match, _tier) = (building, match, tier);
        _rights = definitions.RightsOf(match.Config.FactionOf(building.Side).Id, match.Config.Mode);
        bool isOther = tier.Upgrade is { } known && known.Hq != building.Id;
        UiKit.SetText(_title, isOther
            ? $"A large Depot. It takes over as {match.Config.TierNameOf(building.Side, Mathf.Max(0, tier.Tier - 1))} if you lose your main HQ"
            : isColony ? $"A colony: {match.Config.TierNameOf(building.Side, shown)}{(tier.OpenHere is DefinitionId open ? $", with {match.Config.TechnologyNameOf(open)}" : string.Empty)}"
            : $"{match.Config.TierNameOf(building.Side, shown)}: up to {_rights.Tiers[shown].UnitCap} Units");
        bool hasNext = !isOther && tier.Upgrade != null && tier.Tier + 1 < _rights.Tiers.Count;
        UiKit.SetActive(_next, hasNext);
        if (hasNext)
        {
            ShowNext(tier.Upgrade!, _rights.Tiers[tier.Tier + 1], view, controls, isColony);
        }

        UiKit.SetActive(this, true);
    }

    /// <summary>Hides the bar and forgets the building.</summary>
    public void Clear()
    {
        (_building, _match, _tier, _rights) = (null, null, null, null);
        UiKit.SetActive(this, false);
    }

    /// <summary>Connected to the button in tier_bar.tscn.</summary>
    public void OnStartPressed()
    {
        if (_building is BuildingView building && _tier?.Upgrade is TierUpgradeView upgrade)
        {
            HudOrders.Give(this, _match, upgrade.IsRunning ? MatchOrder.CancelUpgrade(building.Side, building.Id) : MatchOrder.StartUpgrade(building.Side, building.Id));
        }
    }

    private void ShowNext(TierUpgradeView upgrade, TierRecord next, MatchView view, bool controls, bool isColony)
    {
        BuildingView building = _building!;
        MatchConfig config = _match!.Config;
        string name = config.TierNameOf(building.Side, _tier!.Tier + 1);
        bool isClosed = _tier.ClosedSeconds > 0f;
        UiKit.SetText(_nextTitle, isColony ? $"Next: {name}" : $"Next: {name}, up to {next.UnitCap} Units");
        UiKit.SetActive(_startButton, controls && !isClosed);
        _startButton.Text = upgrade.IsRunning ? "Take the Bill back" : $"Grow to {name}";
        _startButton.ThemeTypeVariation = upgrade.IsRunning ? UiStyles.HudSmallAmberButton : UiStyles.HudSmallButton;

        GoodAmounts? brought = upgrade.IsRunning ? building.StoreFor(StoreRole.Bill)?.Held ?? [] : null;
        GoodAmounts? stored = view.SideOf(building.Side)?.Goods;
        while (_lines.Count < next.Bill.Count)
        {
            int index = _lines.Count;
            BillRow added = _lineScene.Instantiate<BillRow>();
            added.Name = $"Line{index}";
            _linesRoot.AddChild(added);
            added.Chosen += good => Choose(index, good);
            _lines.Add(added);
        }

        bool isPaid = upgrade.IsRunning;
        UiKit.SetActive(_linesRoot, !isClosed);
        for (int i = 0; i < _lines.Count; i++)
        {
            UiKit.SetActive(_lines[i], i < next.Bill.Count);
            if (i < next.Bill.Count)
            {
                GoodAmount due = next.Bill[i].Choices[upgrade.Choices[i]];
                _lines[i].Show(next.Bill[i], upgrade.Choices[i], brought?[due.Good], stored?[due.Good], controls, config.Goods);
                isPaid &= brought?[due.Good] >= due.Amount;
            }
        }

        ShowNeeds(_missing, "Still needs", upgrade.Needs.Where(need => !need.IsMet), isClosed, config, building.Side);
        ShowNeeds(_met, "Also needs, and has", upgrade.Needs.Where(need => need.IsMet), isClosed, config, building.Side);
        bool isOpen = !upgrade.IsRunning && !isClosed;
        ShowLine(_opens, "Opens", isOpen ? TierText.Opens(_match, building.Side, _tier.Tier + 1) : string.Empty);
        ShowLine(_expects, $"From then on {config.PeopleOf(building.Side)} always expect", isOpen ? TierText.Expects(_match, building.Side, _tier.Tier + 1) : string.Empty);
        string status = TierText.Status(_tier, isPaid, name);
        UiKit.SetActive(_status, status.Length > 0);
        UiKit.SetText(_status, status);
    }

    private static void ShowNeeds(Label label, string lead, IEnumerable<TierNeedView> needs, bool isClosed, MatchConfig config, SideId side) =>
        ShowLine(label, lead, isClosed ? string.Empty : string.Join(", ", needs.Select(need => TierText.Of(need, config, side))));

    private static void ShowLine(Label label, string lead, string list)
    {
        string text = list.Length > 0 ? $"{lead}: {list}" : string.Empty;
        UiKit.SetActive(label, text.Length > 0);
        UiKit.SetText(label, text);
    }

    private void Choose(int line, DefinitionId good)
    {
        if (_building is BuildingView building)
        {
            HudOrders.Give(this, _match, MatchOrder.ChooseBillLine(building.Side, building.Id, line, good));
        }
    }

    private TooltipContent StartTooltip()
    {
        if (_building is not BuildingView building || _match is not { Definitions: MatchDefinitions definitions } match || _tier is not { Upgrade: TierUpgradeView upgrade } tier)
        {
            return new TooltipContent();
        }

        float seconds = definitions.ModeOrDefault(match.Config.Mode).Tiers?.UpgradeSeconds ?? 0f;
        string opens = TierText.Opens(match, building.Side, tier.Tier + 1);
        return upgrade.IsRunning
            ? new TooltipContent { Title = "Take the Bill back", Body = "What was brought goes back into the HQ." }
            : new TooltipContent
            {
                Title = $"Grow to {match.Config.TierNameOf(building.Side, tier.Tier + 1)}",
                Body = $"Haulers bring the Bill to the HQ, before anything else it needs. Then the HQ is closed for {seconds:0}s: it stores nothing, heals nobody and shelters nobody. Everybody hears it and sees where."
                    + (opens.Length > 0 ? $"\nOpens: {opens}." : string.Empty),
            };
    }
}
