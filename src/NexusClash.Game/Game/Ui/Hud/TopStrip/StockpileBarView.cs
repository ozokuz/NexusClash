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
using NexusClash.Systems.Production;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.TopStrip;

/// <summary>
/// The HUD's Stockpile bar ("StockpileBar"), authored in stockpile_bar.tscn: a rounded pill at
/// top centre, or for the Side a Spectator picked the content of a panel (stockpile_list.tscn), with an icon and number per good, then the Unit cap as used/cap (amber at the cap).
/// The script adds an entry (stockpile_entry.tscn) for each Good of the match, shows those the
/// Side's Faction uses and those the Side has held (without those on the Market, which lists them itself), and
/// binds the Side's Goods and Unit cap. A few Goods stand in one row in catalogue order, as in Short Combat. More are grouped by <see cref="GoodStep"/>
/// (stockpile_group.tscn), in as many rows as it takes to fit beside the rest of the top strip. The Goods have no change
/// event: the bar polls them from the local viewer's <see cref="MatchView"/> every frame and redraws
/// only when they change.
/// </summary>
public sealed partial class StockpileBarView : Node
{
    public const float EntryIconSize = 18f;

    [Export] private PackedScene _entryScene = null!;
    [Export] private PackedScene _groupScene = null!;

    /// <summary>The most Goods that stand in one row without groups.</summary>
    [Export] private int _mostUngrouped = 8;

    /// <summary>The widest it may be and still leave room for the rest of the top strip; when it is wider, the Goods take another row.</summary>
    [Export] private float _mostWidth = 860f;

    /// <summary>Holds the entries of the Goods that don't show.</summary>
    [Export] private Control _unshown = null!;
    [Export] private Control _groupsRoot = null!;
    [Export] private UiPanel _panel = null!;
    [Export] private PanelContainer _unitCapEntry = null!;
    [Export] private Label _unitCapUsed = null!;
    [Export] private Label _unitCapMax = null!;

    private readonly Dictionary<DefinitionId, Label> _amounts = new();
    private readonly Dictionary<DefinitionId, StockpileEntry> _entries = new();
    private readonly List<StockpileGroup> _groups = [];
    private readonly HashSet<DefinitionId> _shown = [];

    /// <summary>The Goods the Market lists, with what the Side has of them.</summary>
    private readonly HashSet<DefinitionId> _onMarket = [];
    private SideState? _side;
    private MatchController? _match;
    private GoodAmounts? _shownGoods;
    private int _rows = 1;
    private bool _isGrouped;
    private MatchGoods? _goods;

    public UiPanel Panel => _panel;
    public string AmountText(DefinitionId good) => _amounts.TryGetValue(good, out Label? label) ? label.Text : string.Empty;
    public TextureRect? IconOf(DefinitionId good) => _entries.TryGetValue(good, out StockpileEntry? entry) ? entry.Icon : null;

    /// <summary>True when the bar shows <paramref name="good"/>: the Side's Faction uses it, or the Side has held it.</summary>
    public bool IsShown(DefinitionId good) => _shown.Contains(good);

    /// <summary>The Goods it shows as they stand, group by group.</summary>
    public IReadOnlyList<IReadOnlyList<DefinitionId>> ShownGroups =>
        [.. _groups.Where(group => group.Visible).Select(group => group.Grid.GetChildren().OfType<StockpileEntry>().Select(entry => entry.Good).ToArray())];
    public string UnitCapText => _unitCapUsed.Text + _unitCapMax.Text;
    public Color UnitCapColor => _unitCapUsed.GetThemeColor("font_color");
    public bool IsAtUnitCap => UnitCap > 0 && HalfPlacesUsed() >= UnitCap * UnitRecord.WholePlace;
    private int UnitCap => _side?.UnitCap ?? 0;

    public override void _Ready()
    {
        MakeEntries(MatchGoods.Shipped);
        _ = new UiHoverHighlight(_unitCapEntry, UiStyles.StockpileEntry, UiStyles.StockpileEntryHover);
        UiKit.AddTooltip(_unitCapEntry, UnitCapTooltip);
        _ = new UiHoverHighlight(_booksEntry, UiStyles.StockpileEntry, UiStyles.StockpileEntryHover);
        UiKit.AddTooltip(_booksEntry, BooksTooltip);
        _ = new UiHoverHighlight(_foodEntry, UiStyles.StockpileEntry, UiStyles.StockpileEntryHover);
        UiKit.AddTooltip(_foodEntry, FoodTooltip);
        _ = new UiHoverHighlight(_moodEntry, UiStyles.StockpileEntry, UiStyles.StockpileEntryHover);
        _moodEntry.GuiInput += ReadMoodClick;
    }

    /// <summary>Gives the bar an entry for each of <paramref name="goods"/>, none of which shows yet.</summary>
    private void MakeEntries(MatchGoods goods)
    {
        foreach (StockpileEntry old in _entries.Values)
        {
            old.GetParent().RemoveChild(old);
            old.QueueFree();
        }

        _entries.Clear();
        _amounts.Clear();
        _shown.Clear();
        _goods = goods;
        foreach (DefinitionId good in goods.All)
        {
            StockpileEntry entry = _entryScene.Instantiate<StockpileEntry>();
            entry.Name = $"Good_{good.Value.ToPascalCase()}";
            entry.ShowGood(good, goods.GetIcon(good));
            _unshown.AddChild(entry);
            _amounts.Add(good, entry.Amount);
            _entries.Add(good, entry);
            UiKit.AddTooltip(entry, () => GoodTooltip(good));
        }
    }

    /// <summary>Shows <paramref name="sideState"/>'s Unit cap and the Goods it holds in <paramref name="match"/>.</summary>
    public void Bind(SideState? sideState, MatchController? match)
    {
        if (_side != null)
        {
            _side.UnitCapChanged -= HandleUnitCapChanged;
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
        if (_match?.Config?.Goods is MatchGoods goods && !ReferenceEquals(goods, _goods))
        {
            MakeEntries(goods);
        }

        ShowGoodsUsed();
        if (_side != null)
        {
            _side.UnitCapChanged += HandleUnitCapChanged;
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

    /// <summary>Shows the Goods the Side's Faction uses, and none that only an earlier Side had.</summary>
    private void ShowGoodsUsed()
    {
        if (_side == null || _match?.Definitions is not MatchDefinitions definitions)
        {
            return;
        }

        _onMarket.Clear();
        if (definitions.ModeOrDefault(_match.Config.Mode).Economy != null)
        {
            _onMarket.UnionWith(definitions.Goods.Where(good => good.IsOnMarket).Select(good => good.Id));
        }

        _shown.Clear();
        _shown.UnionWith(_match.GoodsUsedBy(_side.Side));
        _shown.ExceptWith(_onMarket);
        Arrange();
    }

    /// <summary>Puts the entries of the shown Goods into their groups.</summary>
    private void Arrange()
    {
        MatchGoods goods = _goods ?? MatchGoods.Shipped;
        DefinitionId[] shown = [.. goods.All.Where(_shown.Contains)];
        DefinitionId[][] groups = shown.Length <= _mostUngrouped
            ? [shown]
            : [.. shown.GroupBy(good => FirstOfGroup(goods.Find(good)?.Step ?? GoodStep.Faction)).OrderBy(group => group.Key).Select(group => group.ToArray())];
        _isGrouped = groups.Length > 1;
        foreach (StockpileEntry entry in _entries.Values)
        {
            entry.Reparent(_unshown, keepGlobalTransform: false);
        }

        while (_groups.Count < groups.Length)
        {
            StockpileGroup added = _groupScene.Instantiate<StockpileGroup>();
            _groupsRoot.AddChild(added);
            _groups.Add(added);
        }

        for (int i = 0; i < _groups.Count; i++)
        {
            _groups[i].Visible = i < groups.Length;
            if (i >= groups.Length)
            {
                continue;
            }

            foreach (DefinitionId good in groups[i])
            {
                _entries[good].Reparent(_groups[i].Grid, keepGlobalTransform: false);
            }
        }

        SetRows(1);
        AddRowsToFit();
    }

    /// <summary>The steps with few Goods share a group with those next to them: Fine with Wonder, and all that stand beside the steps.</summary>
    private static GoodStep FirstOfGroup(GoodStep step) => step switch
    {
        GoodStep.Wonder => GoodStep.Fine,
        GoodStep.Luxury or GoodStep.Faction => GoodStep.ByProduct,
        _ => step,
    };

    /// <summary>Adds rows until the bar is narrow enough. It takes none away when amounts shrink, so it doesn't jump back and forth.</summary>
    private void AddRowsToFit()
    {
        while (_rows < _shown.Count && _panel.GetCombinedMinimumSize().X > _mostWidth)
        {
            SetRows(_rows + 1);
        }
    }

    private void SetRows(int rows)
    {
        _rows = rows;
        for (int i = 0; i < _groups.Count; i++)
        {
            int goods = _groups[i].Grid.GetChildCount();
            _groups[i].Configure(Mathf.Max(1, (goods + rows - 1) / rows), isFirst: i == 0, isCompact: _isGrouped);
        }
    }

    private void HandleUnitCapChanged(SideState _) => Refresh();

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

        RefreshBooks();
        RefreshLand();
        RefreshFood();
        RefreshMood();
        UiKit.SetText(_unitCapUsed, UnitPlaces.Format(HalfPlacesUsed()));
        UiKit.SetText(_unitCapMax, "/" + UnitCap);
        string capVariation = (IsAtUnitCap ? UiTextStyle.StockpileAmountAmber : UiTextStyle.StockpileAmount).Variation;
        if (_unitCapUsed.ThemeTypeVariation != capVariation)
        {
            _unitCapUsed.ThemeTypeVariation = capVariation;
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

    /// <summary>The room the Side's Units take, in half places, as the newest view has it.</summary>
    private int HalfPlacesUsed()
    {
        if (_side == null)
        {
            return 0;
        }

        return _match != null && GodotObject.IsInstanceValid(_match) && _match.LastView?.SideOf(_side.Side)?.HalfPlacesUsed is int used
            ? used
            : _side.HalfPlacesUsed;
    }

    private void ShowGoods(GoodAmounts goods)
    {
        _shownGoods = goods;
        bool isNew = false;
        foreach ((DefinitionId good, Label amount) in _amounts)
        {
            int held = good == _goods?.Paper ? MatchGoods.PapersIn(goods).Sum(paper => goods[paper]) : goods[good];
            isNew |= held > 0 && !_onMarket.Contains(good) && _shown.Add(good);
            UiKit.SetText(amount, held.ToString());
        }

        if (isNew)
        {
            Arrange();
        }

        AddRowsToFit();
    }

    public TooltipContent GoodTooltip(DefinitionId good)
    {
        MatchGoods goods = _goods ?? MatchGoods.Shipped;
        string where = good != goods.Paper ? WhereText(good)
            : string.Join("\n", MatchGoods.PapersIn(CurrentGoods() ?? []).Select(paper => $"{goods.GetDisplayName(paper)}: {WhereText(paper)}"));
        string use = goods.GetUse(good);
        return new TooltipContent { Title = goods.GetDisplayName(good), Body = where.Length > 0 ? $"{use}\n\n{where}" : use };
    }

    /// <summary>"40 at the HQ and Depots, 12 in Out-trays, 8 in In-trays"; empty where Goods lie in a Stockpile.</summary>
    private string WhereText(DefinitionId good)
    {
        if (_side == null || _match?.LastView is not MatchView view)
        {
            return string.Empty;
        }

        Dictionary<StoreRole, int> held = [];
        foreach (StoreView store in view.Buildings.Where(building => building.Side == _side.Side).SelectMany(building => building.Stores))
        {
            held[store.Role] = held.GetValueOrDefault(store.Role) + store.Held[good];
        }

        (StoreRole Role, string Place)[] places =
        [
            (StoreRole.Depot, "at the HQ and Depots"), (StoreRole.OutTray, "in Out-trays"), (StoreRole.InTray, "in In-trays"), (StoreRole.Site, "at Construction sites"), (StoreRole.Bill, "brought for a Bill or a House"), (StoreRole.Larder, "in Granaries"), (StoreRole.Shelf, "in Waystations"), (StoreRole.Counter, "on the counter of a Market Post"),
        ];
        string[] parts = [.. places.Where(place => held.GetValueOrDefault(place.Role) > 0).Select(place => $"{held[place.Role]} {place.Place}")];
        return parts.Length > 0 ? string.Join(", ", parts) + "." : string.Empty;
    }

    public TooltipContent UnitCapTooltip()
    {
        int alive = _side != null ? _side.LiveUnitCount : 0;
        int inside = _side != null ? _side.InsideUnitCount : 0;
        int building = _side != null ? _side.ReservedUnitSlots : 0;
        FactionRecord? faction = _side != null && _match?.Config is MatchConfig config ? config.FactionOf(_side.Side) : null;
        string source = faction != null && _match?.Definitions?.HasHousing(faction) == true
            ? $"Your finished buildings have Housing for {UnitCap}; {_match.MostUnitsOf(_side!.Side)} is the most you can have{(_match.LastView?.SideOf(_side.Side)?.Tier != null ? " at this Tier" : string.Empty)}."
            : "Units waiting in a Production queue do not count.";
        int units = alive + inside + building;
        int halfPlaces = HalfPlacesUsed();
        string used = halfPlaces == units * UnitRecord.WholePlace
            ? $"{units} of {UnitCap} Units"
            : $"{units} Units take {UnitPlaces.Format(halfPlaces)} of {UnitCap} places";
        string living = inside > 0 ? $"{alive + inside} alive ({inside} inside buildings)" : $"{alive} alive";
        return new TooltipContent
        {
            Title = "Unit cap",
            Body = $"{used}: {living}, {building} being built. {source}",
            Warning = IsAtUnitCap ? "Unit cap reached" : null!
        };
    }
}
