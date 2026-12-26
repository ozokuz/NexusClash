using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// What lies in one store of a building, authored in store_row.tscn: its name, then the icon and amount of each Good, with how many fit
/// where the viewer may know. A Good that holds the building up (none left to work with, no room for more) reads red.
/// </summary>
public sealed partial class StoreRow : VBoxContainer
{
    private const int FontSize = 12;
    private const float IconSize = 16f;

    [Export] private Label _title = null!;
    [Export] private Container _goodsRoot = null!;
    [Export] private Label _nothing = null!;
    [Export] private PackedScene _entryScene = null!;

    private readonly List<UiCostEntry> _entries = [];

    public string TitleText => _title.Text;

    /// <summary>"12/20" for a Good with a limit, "12" for any other; empty for one that isn't shown.</summary>
    public string AmountText(DefinitionId good) => _entries.FirstOrDefault(entry => entry.Visible && entry.Good == good)?.Amount.Text ?? string.Empty;

    /// <param name="store">What to show.</param>
    /// <param name="goods">The match's Goods.</param>
    /// <param name="isShut">True while nobody gets anything out of it.</param>
    public void Show(StoreView store, MatchGoods goods, bool isShut = false)
    {
        UiKit.SetText(_title, isShut ? "Locked in here until it opens" : TitleOf(store));
        DefinitionId[] shown = [.. goods.ButPapers.Where(good => store.Held[good] > 0 || (store.Limits[good] > 0 && !IsShared(store))).Concat(MatchGoods.PapersIn(store.Held))];
        while (_entries.Count < shown.Length)
        {
            UiCostEntry added = _entryScene.Instantiate<UiCostEntry>();
            added.Name = $"Good{_entries.Count}";
            _goodsRoot.AddChild(added);
            added.SetIconSize(IconSize);
            _entries.Add(added);
        }

        for (int i = 0; i < _entries.Count; i++)
        {
            UiKit.SetActive(_entries[i], i < shown.Length);
            if (i < shown.Length)
            {
                int held = store.Held[shown[i]];
                int limit = store.Limits[shown[i]];
                _entries[i].ShowGood(shown[i], goods.GetIcon(shown[i]));
                UiKit.SetText(_entries[i].Amount, limit > 0 && !IsShared(store) ? $"{held}/{limit}" : $"{held}");
                bool holdsUp = limit > 0 && (store.Role == StoreRole.InTray ? held == 0 : store.Role == StoreRole.OutTray ? held >= limit : IsForWaste(store) && WasteIn(store) >= limit);
                _entries[i].SetAmountVariation(UiStyles.CostAmount(FontSize, holdsUp ? UiCostAmountState.Short : UiCostAmountState.Normal));
            }
        }

        UiKit.SetActive(_nothing, shown.Length == 0);
    }

    /// <summary>True for a Depot and a heap, where a limit is how much waste of all kinds fits.</summary>
    private static bool IsForWaste(StoreView store) => store.Role is StoreRole.Depot or StoreRole.Heap;

    /// <summary>True for a store whose title says how full it is, as all its Goods share the room: it lists only what is there.</summary>
    private static bool IsShared(StoreView store) => IsForWaste(store) || store.Role == StoreRole.Larder;

    private static int WasteIn(StoreView store) => store.Held.Where(held => store.Limits[held.Good] > 0).Sum(held => held.Amount);

    private static string TitleOf(StoreView store) => store.Role switch
    {
        StoreRole.InTray => "In-tray",
        StoreRole.OutTray => "Out-tray",
        StoreRole.Site => "Brought so far",
        StoreRole.Bill => "Brought so far",
        StoreRole.Counter => "On the counter for guests",
        StoreRole.Guests => "Here for guests to fetch",
        StoreRole.Larder => $"Food here {store.Held.Total}/{store.Room}",
        StoreRole.Shelf => store.Limits.IsEmpty ? "Holds nothing until you pick Goods for it" : "On the shelf",
        StoreRole.Heap => $"Waste here {store.Held.Total}/{store.Room}",
        _ when WasteIn(store) is > 0 and int waste => $"Goods here {store.Held.Total}/{store.Room}, waste {waste}/{store.Limits.Max(limit => limit.Amount)}",
        _ => store.Room > 0 ? $"Goods here {store.Held.Total}/{store.Room}" : "Goods here",
    };
}
