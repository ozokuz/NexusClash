using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// The Carts of the selected building, authored in lines_bar.tscn. An HQ or a Depot of the player's own has its lines, how much it keeps of what
/// leaves it, and a button to draw another line; a Cart Yard how many Carts it still makes. It shows only in a Match mode with Carts.
/// </summary>
public sealed partial class LinesBar : VBoxContainer
{
    [Export] private Control _depot = null!;
    [Export] private Container _linesRoot = null!;
    [Export] private Label _noLines = null!;
    [Export] private Container _keepsRoot = null!;
    [Export] private UiButton _drawButton = null!;
    [Export] private PackedScene _lineScene = null!;
    [Export] private PackedScene _keepScene = null!;
    [Export] private Control _yard = null!;
    [Export] private Label _queueLabel = null!;
    [Export] private UiButton _fewerButton = null!;
    [Export] private UiButton _moreButton = null!;
    [Export] private Label _yardStatus = null!;

    private readonly List<LineRow> _lines = [];
    private readonly List<KeepRow> _keeps = [];
    private BuildingView? _building;
    private MatchController? _match;

    /// <summary>Raised with the building a new line is to start at.</summary>
    public event Action<EntityId>? LineAsked;

    public bool IsShown => Visible;
    public IReadOnlyList<LineRow> Lines => [.. _lines.Where(row => row.Visible)];
    public IReadOnlyList<KeepRow> Keeps => [.. _keeps.Where(row => row.Visible)];
    public UiButton DrawButton => _drawButton;
    public UiButton MoreCartsButton => _moreButton;
    public string QueueText => _queueLabel.Text;

    /// <summary>Shows the Carts of <paramref name="building"/> when it is one the player <paramref name="controls"/>; hides without anything to say.</summary>
    public void Refresh(BuildingView building, MatchController? match, bool controls)
    {
        if (!controls || match is not { LastView.Carts: CartsView carts } || building.Detail is not BuildingDetail detail || (building.StoreFor(StoreRole.Depot) == null && detail.CartYard == null))
        {
            Clear();
            return;
        }

        (_building, _match) = (building, match);
        bool isDepot = building.StoreFor(StoreRole.Depot) != null;
        UiKit.SetActive(_depot, isDepot);
        if (isDepot)
        {
            LineView[] lines = [.. carts.Lines.Where(line => line.Side == building.Side && (line.From == building.Id || line.To == building.Id))];
            float cycle = match.Config.Carts?.CycleSeconds ?? 0f;
            Fill(_lines, _linesRoot, _lineScene, lines.Length, i => _lines[i].Show(lines[i], building, match, cycle));
            UiKit.SetActive(_noLines, lines.Length == 0);

            DefinitionId[] leaving = [.. lines.Select(line => line.From == building.Id ? line.Good : line.ReturnGood).OfType<DefinitionId>().Distinct()];
            StoreView? store = building.StoreFor(StoreRole.Depot);
            Fill(_keeps, _keepsRoot, _keepScene, store == null ? 0 : leaving.Length, i => _keeps[i].Show(building, store!, leaving[i], match));
        }

        UiKit.SetActive(_yard, detail.CartYard != null);
        if (detail.CartYard is CartYardView yard)
        {
            UiKit.SetText(_queueLabel, yard.Wanted == 0 ? "No Carts to make" : $"{yard.Wanted} {(yard.Wanted == 1 ? "Cart" : "Carts")} to make");
            _fewerButton.Interactable = yard.Wanted > 0;
            _moreButton.Interactable = yard.SideCarts < yard.MostCarts;
            string making = yard.Progress is float progress ? $"Making one: {Mathf.RoundToInt(progress * 100f)}%, {Mathf.CeilToInt(yard.SecondsLeft)} s left\n" : string.Empty;
            UiKit.SetText(_yardStatus, $"{making}{yard.SideCarts} of at most {yard.MostCarts} Carts. Broken ones nearby are repaired here.");
        }

        UiKit.SetActive(this, true);
    }

    /// <summary>Hides the bar and forgets the building.</summary>
    public void Clear()
    {
        (_building, _match) = (null, null);
        UiKit.SetActive(this, false);
    }

    /// <summary>Connected to the buttons round the number of Carts to make, bound to -1 and 1.</summary>
    public void OnQueuePressed(int by)
    {
        if (_building is { Detail.CartYard: CartYardView yard } building)
        {
            HudOrders.Give(this, _match, MatchOrder.ForBuilding(MatchOrderKind.SetCartQueue, building.Side, building.Id, yard.Wanted + by));
        }
    }

    public void OnDrawPressed()
    {
        if (_building is BuildingView building)
        {
            LineAsked?.Invoke(building.Id);
        }
    }

    private static void Fill<T>(List<T> rows, Container root, PackedScene scene, int count, Action<int> show) where T : Control
    {
        while (rows.Count < count)
        {
            T added = scene.Instantiate<T>();
            root.AddChild(added);
            rows.Add(added);
        }

        for (int i = 0; i < rows.Count; i++)
        {
            UiKit.SetActive(rows[i], i < count);
            if (i < count)
            {
                show(i);
            }
        }

        UiKit.SetActive(root, count > 0);
    }
}
