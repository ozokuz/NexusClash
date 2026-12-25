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
/// top centre with an icon and number per good, then the Unit cap as used/cap (amber at the cap).
/// The script adds an entry (stockpile_entry.tscn) for each Good of the match, shows those the
/// Side's Faction uses (without those on the Market, which lists them itself) and binds the Side's Goods and Unit cap. The Goods have no change
/// event: the bar polls them from the local viewer's <see cref="MatchView"/> every frame and redraws
/// only when they change.
/// </summary>
public sealed partial class StockpileBarView : Node
{
    public const float EntryIconSize = 18f;

    [Export] private PackedScene _entryScene = null!;
    [Export] private UiPanel _panel = null!;
    [Export] private PanelContainer _unitCapEntry = null!;
    [Export] private Label _unitCapUsed = null!;
    [Export] private Label _unitCapMax = null!;

    private readonly Dictionary<DefinitionId, Label> _amounts = new();
    private readonly Dictionary<DefinitionId, StockpileEntry> _entries = new();
    private SideState? _side;
    private MatchController? _match;
    private GoodAmounts? _shownGoods;
    private MatchGoods? _goods;

    public UiPanel Panel => _panel;
    public string AmountText(DefinitionId good) => _amounts.TryGetValue(good, out Label? label) ? label.Text : string.Empty;
    public TextureRect? IconOf(DefinitionId good) => _entries.TryGetValue(good, out StockpileEntry? entry) ? entry.Icon : null;

    /// <summary>True when the bar has an entry for <paramref name="good"/>: the Side's Faction uses it.</summary>
    public bool IsShown(DefinitionId good) => _entries.TryGetValue(good, out StockpileEntry? entry) && entry.Visible;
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
    }

    /// <summary>Gives the bar an entry for each of <paramref name="goods"/>, in their order, before the Unit cap.</summary>
    private void MakeEntries(MatchGoods goods)
    {
        foreach (StockpileEntry old in _entries.Values)
        {
            _panel.Content.RemoveChild(old);
            old.QueueFree();
        }

        _entries.Clear();
        _amounts.Clear();
        _goods = goods;
        foreach (DefinitionId good in goods.All)
        {
            StockpileEntry entry = _entryScene.Instantiate<StockpileEntry>();
            entry.Name = $"Good_{good.Value.ToPascalCase()}";
            entry.ShowGood(good, goods.GetIcon(good));
            _panel.Content.AddChild(entry);
            _panel.Content.MoveChild(entry, _amounts.Count);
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

    /// <summary>Shows an entry for each Good the Side's Faction uses, and for every Good without a match.</summary>
    private void ShowGoodsUsed()
    {
        if (_side == null || _match?.Definitions is not MatchDefinitions definitions)
        {
            return;
        }

        bool hasMarket = definitions.ModeOrDefault(_match.Config.Mode).Economy != null;
        ValueList<DefinitionId> used = definitions.GoodsUsedBy(_match.Config.FactionOf(_side.Side));
        foreach ((DefinitionId good, StockpileEntry entry) in _entries)
        {
            entry.Visible = used.Contains(good) && !(hasMarket && definitions.GetGood(good).IsOnMarket);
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
        foreach ((DefinitionId good, Label amount) in _amounts)
        {
            UiKit.SetText(amount, goods[good].ToString());
        }
    }

    public TooltipContent GoodTooltip(DefinitionId good)
    {
        MatchGoods goods = _goods ?? MatchGoods.Shipped;
        return new TooltipContent { Title = goods.GetDisplayName(good), Body = goods.GetUse(good) };
    }

    public TooltipContent UnitCapTooltip()
    {
        int alive = _side != null ? _side.LiveUnitCount : 0;
        int inside = _side != null ? _side.InsideUnitCount : 0;
        int building = _side != null ? _side.ReservedUnitSlots : 0;
        FactionRecord? faction = _side != null && _match?.Config is MatchConfig config ? config.FactionOf(_side.Side) : null;
        string source = faction != null && _match?.Definitions?.HasHousing(faction) == true
            ? $"Your finished buildings have Housing for {UnitCap}; {faction.UnitCap} is the most you can have."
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
