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
/// binds the Side's Goods and Unit cap. The bar is always one row: <see cref="GoodsInOneRow"/> picks the Goods of a Side
/// that has more than <c>_mostGoods</c>, or more than there is <see cref="Room"/> for. The list in a panel has them all by <see cref="GoodStep"/>, in as many rows as it takes. The Goods have no change
/// event: the bar polls them from the local viewer's <see cref="MatchView"/> every frame and redraws
/// only when they change.
/// </summary>
public sealed partial class StockpileBarView : Node
{
    public const float EntryIconSize = 18f;
    private const float PlentyOfRoom = 60f;

    /// <summary>The bar has room for amounts this wide from the start, so that nothing in it moves while they grow. The list is never in anything's way.</summary>
    private const string UsualAmount = "000";

    [Export] private PackedScene _entryScene = null!;

    /// <summary>The most Goods in the one row of the bar; 0 for the list, which has them all in rows.</summary>
    [Export] private int _mostGoods;

    /// <summary>The widest the list may be, which then takes another row.</summary>
    [Export] private float _mostWidth = 310f;

    /// <summary>Holds the entries of the Goods that don't show.</summary>
    [Export] private Control _unshown = null!;
    [Export] private GridContainer _grid = null!;
    [Export] private UiPanel _panel = null!;
    [Export] private PanelContainer _unitCapEntry = null!;
    [Export] private Label _unitCapUsed = null!;
    [Export] private Label _unitCapMax = null!;

    private readonly Dictionary<DefinitionId, Label> _amounts = new();
    private readonly Dictionary<DefinitionId, StockpileEntry> _entries = new();
    private readonly HashSet<DefinitionId> _shown = [];

    /// <summary>The Goods the Market lists, with what the Side has of them.</summary>
    private readonly HashSet<DefinitionId> _onMarket = [];
    private SideState? _side;
    private MatchController? _match;
    private GoodAmounts? _shownGoods;

    /// <summary>How many Goods the bar shows at most now, and the room it had when it last had to leave some out.</summary>
    private int _fitting;
    private float _tightRoom;
    private float _room = float.MaxValue;
    private MatchGoods? _goods;

    public UiPanel Panel => _panel;
    public string AmountText(DefinitionId good) => _amounts.TryGetValue(good, out Label? label) ? label.Text : string.Empty;
    public TextureRect? IconOf(DefinitionId good) => _entries.TryGetValue(good, out StockpileEntry? entry) ? entry.Icon : null;

    /// <summary>True when <paramref name="good"/> stands there: the Side's Faction uses it or the Side has held it, and there is room for it.</summary>
    public bool IsShown(DefinitionId good) => _entries.TryGetValue(good, out StockpileEntry? entry) && entry.GetParent() == _grid;

    /// <summary>The Goods it shows as they stand.</summary>
    public IReadOnlyList<DefinitionId> ShownGoods => [.. _grid.GetChildren().OfType<StockpileEntry>().Select(entry => entry.Good)];

    /// <summary>Whether the Side has Goods that the bar has no room for.</summary>
    public bool LeavesGoodsOut => _shown.Count > _grid.GetChildCount();

    /// <summary>How wide the bar may be. It leaves Goods out to fit, and shows them again only once there is plenty of room, as its numbers get wider and narrower.</summary>
    public float Room
    {
        get => _room;
        set
        {
            _room = value;
            if (_mostGoods > 0 && _fitting < _mostGoods && _room > _tightRoom + PlentyOfRoom)
            {
                Arrange();
            }

            Fit();
        }
    }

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
        UiKit.AddTooltip(_moodEntry, MoodTooltip);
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
        UiKit.ForgetWidth([_credits, _upkeep, _food, _claims, _mood, _unitCapUsed, _unitCapMax, .. _amounts.Values]);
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

    /// <summary>Puts the entries of the Goods that show into the row, or the list.</summary>
    private void Arrange()
    {
        _fitting = _mostGoods;
        PutIn(_mostGoods == 0 ? int.MaxValue : _mostGoods);
        Fit();
    }

    private void PutIn(int most)
    {
        MatchGoods goods = _goods ?? MatchGoods.Shipped;
        IReadOnlyList<DefinitionId> row = GoodsInOneRow.Of([.. goods.All.Where(_shown.Contains).OrderBy(good => _mostGoods > 0 ? default : goods.Find(good)?.Step ?? GoodStep.Faction)], Costs(), most);
        foreach (StockpileEntry entry in _entries.Values)
        {
            entry.Reparent(_unshown, keepGlobalTransform: false);
        }

        foreach (DefinitionId good in row)
        {
            _entries[good].Reparent(_grid, keepGlobalTransform: false);
        }

        _grid.Columns = Mathf.Max(1, row.Count);
    }

    /// <summary>What each building costs that the Side can build in this mode.</summary>
    private IEnumerable<IEnumerable<DefinitionId>> Costs() => _side == null || _match?.Definitions is not MatchDefinitions definitions ? []
        : _match.Config.BuildableBy(_side.Side).Select(building => definitions.GetBuilding(building).Cost.Select(part => part.Good));

    /// <summary>Leaves out what the bar has no room for, or gives the list another row. Neither goes back when amounts shrink, so nothing jumps back and forth.</summary>
    private void Fit()
    {
        while (_mostGoods == 0 && _grid.Columns > 1 && _panel.GetCombinedMinimumSize().X > _mostWidth)
        {
            _grid.Columns--;
        }

        while (_mostGoods > 0 && _grid.GetChildCount() > 0 && _panel.GetCombinedMinimumSize().X > _room)
        {
            _fitting = _grid.GetChildCount() - 1;
            _tightRoom = _room;
            PutIn(_fitting);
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
        string capVariation = (IsAtUnitCap ? UiTextStyle.StockpileAmountAmber : UiTextStyle.StockpileAmount).Variation;
        if (_unitCapUsed.ThemeTypeVariation != capVariation)
        {
            _unitCapUsed.ThemeTypeVariation = capVariation;
        }

        UiKit.SetSteadyText(_unitCapUsed, UnitPlaces.Format(HalfPlacesUsed()), "00");
        UiKit.SetSteadyText(_unitCapMax, "/" + UnitCap);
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
            UiKit.SetSteadyText(amount, held.ToString(), _mostGoods > 0 ? UsualAmount : string.Empty);
        }

        if (isNew)
        {
            Arrange();
        }

        Fit();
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
