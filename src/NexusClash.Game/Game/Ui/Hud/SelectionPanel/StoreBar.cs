using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// What lies in the trays, the Depot or the Construction site that is selected, authored in store_bar.tscn, and for the player's own
/// trays how much they keep: Lean, Normal or Hoard. It shows only in a Match mode without a Stockpile.
/// </summary>
public sealed partial class StoreBar : VBoxContainer
{
    [Export] private Container _rowsRoot = null!;
    [Export] private PackedScene _rowScene = null!;
    [Export] private Container _sizes = null!;
    [Export] private UiButton _leanButton = null!;
    [Export] private UiButton _normalButton = null!;
    [Export] private UiButton _hoardButton = null!;

    private readonly List<StoreRow> _rows = [];
    private BuildingView? _building;
    private MatchController? _match;

    public bool IsShown => Visible;
    public bool IsSizeShown => Visible && _sizes.Visible;
    public IReadOnlyList<StoreRow> Rows => [.. _rows.Where(row => row.Visible)];

    public UiButton SizeButton(TraySize size) => size switch
    {
        TraySize.Lean => _leanButton,
        TraySize.Hoard => _hoardButton,
        _ => _normalButton,
    };

    public override void _Ready()
    {
        foreach (TraySize size in Enum.GetValues<TraySize>())
        {
            UiKit.AddTooltip(SizeButton(size), () => Tooltip(size));
        }
    }

    /// <summary>Shows the stores of <paramref name="building"/>, with the choice of size when the player <paramref name="controls"/> it; hides without any.</summary>
    public void Refresh(BuildingView building, MatchController? match, bool controls)
    {
        // A Bill is told of by TierBar and HomeBar, for whoever knows what it asks for.
        if (match?.LastView?.SideOf(building.Side)?.Tier?.Upgrade != null || building.Detail?.Home != null)
        {
            building = building with { Stores = [.. building.Stores.Where(store => store.Role != StoreRole.Bill)] };
        }

        if (building.IsRemembered || building.Stores.Count == 0)
        {
            Clear();
            return;
        }

        (_building, _match) = (building, match);
        UiKit.SetActive(this, true);
        MatchGoods goods = match?.Config?.Goods ?? MatchGoods.Shipped;
        while (_rows.Count < building.Stores.Count)
        {
            StoreRow added = _rowScene.Instantiate<StoreRow>();
            _rowsRoot.AddChild(added);
            _rows.Add(added);
        }

        for (int i = 0; i < _rows.Count; i++)
        {
            UiKit.SetActive(_rows[i], i < building.Stores.Count);
            if (i < building.Stores.Count)
            {
                _rows[i].Show(building.Stores[i], goods, building.Conditions.HasFlag(BuildingConditionFlags.ClosedForTier));
            }
        }

        TraySize? current = controls ? building.Detail?.TraySize : null;
        UiKit.SetActive(_sizes, current != null);
        foreach (TraySize size in Enum.GetValues<TraySize>())
        {
            SizeButton(size).ThemeTypeVariation = size == current ? UiStyles.HudSmallAmberButton : UiStyles.HudSmallButton;
        }
    }

    /// <summary>Hides the bar and forgets the building.</summary>
    public void Clear()
    {
        (_building, _match) = (null, null);
        UiKit.SetActive(this, false);
    }

    public TooltipContent Tooltip(TraySize size)
    {
        int batches = _match?.Definitions is { } definitions ? definitions.ModeOrDefault(_match.Config.Mode).Stores?.BatchesOf(size) ?? 0 : 0;
        string why = size switch
        {
            TraySize.Lean => "Little is lost in a raid, but one late delivery stops the work.",
            TraySize.Hoard => "It works on for long without deliveries, but there is much to lose here.",
            _ => "Enough for most buildings.",
        };
        return new TooltipContent { Title = $"{size} trays", Body = $"Each tray holds enough for {batches} batches. {why}" };
    }

    /// <summary>Connected to the three buttons in store_bar.tscn, each bound to its <see cref="TraySize"/>.</summary>
    public void OnSizePressed(int size)
    {
        if (_building is not BuildingView building || _match is not MatchController match || building.Detail?.TraySize == (TraySize)size
            || LanSession.From(this) is { IsLanMatch: true, IsGameplayReady: false })
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        match.Submit(MatchOrder.SetTraySize(building.Side, building.Id, (TraySize)size), outcome => match.ReportRefusal(OrderRejectionText.Format(outcome)));
    }
}
