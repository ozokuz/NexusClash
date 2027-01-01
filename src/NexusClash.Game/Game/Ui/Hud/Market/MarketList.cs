using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Market;

/// <summary>
/// The rows of one form of the Market, the full one (market_panel.tscn) or the small one (small_market_panel.tscn), which differ only in their scenes. <see cref="MarketPanelView"/> says which
/// Goods are in it and hears what is clicked.
/// </summary>
public sealed partial class MarketList : Node
{
    [Export] private HudPanel _panel = null!;
    [Export] private Container _list = null!;
    [Export] private ScrollContainer _scroll = null!;
    [Export] private PackedScene _rowScene = null!;

    /// <summary>The heads of the columns with what Sides have, and the first of them; the small form has none.</summary>
    [Export] private Container? _sideHeads;
    [Export] private Label? _ownHead;

    /// <summary>What says that there is nothing in it; the full form always has something.</summary>
    [Export] private Control? _emptyText;

    /// <summary>How high a row is: as high as the room allows, between these two.</summary>
    [Export] private float _minRowHeight = 12f;
    [Export] private float _maxRowHeight = 26f;

    /// <summary>What the panel leaves free above and below it in the window, however many rows it has.</summary>
    [Export] private float _freeHeight = 240f;

    /// <summary>What it leaves free as long as its rows are still this high: room for the panel of the selected Good, between it and the build bar.</summary>
    [Export] private float _freeHeightWithGood = 417f;
    [Export] private float _easyRowHeight = 17f;

    private readonly List<MarketRow> _rows = [];
    private readonly List<Label> _heads = [];

    /// <summary>Raised with the Good of a row that was clicked.</summary>
    public event Action<DefinitionId>? Clicked;

    public event Action<MarketGood, int>? TradeAsked;
    public event Action<DefinitionId>? StarAsked;

    public HudPanel Panel => _panel;

    /// <summary>The rows, in the Market's order of Goods.</summary>
    public IReadOnlyList<MarketRow> Rows => _rows;

    /// <summary>The Goods in it, in that order.</summary>
    public IReadOnlyList<MarketGood> Goods { get; private set; } = [];

    /// <summary>The rows are under the mouse, so none may come or go.</summary>
    private bool IsPointedAt => _scroll.IsVisibleInTree() && _scroll.GetGlobalRect().HasPoint(_scroll.GetGlobalMousePosition());

    public override void _Ready()
    {
        if (_ownHead != null)
        {
            _heads.Add(_ownHead);
        }

        _panel.GetViewport().SizeChanged += FitRows;
    }

    public override void _ExitTree() => _panel.GetViewport().SizeChanged -= FitRows;

    /// <summary>Shows those of <paramref name="all"/> that <paramref name="belongs"/> says. While the mouse is over the rows they stay the same Goods, unless this <paramref name="mustChange"/>.</summary>
    public void ShowGoods(IReadOnlyList<MarketGood> all, Func<DefinitionId, bool> belongs, DefinitionId? picked, Func<DefinitionId, bool> isStarred, bool mustChange)
    {
        HashSet<DefinitionId> before = [.. Goods.Select(good => good.Id)];
        MarketGood[] goods = [.. all.Where(good => belongs(good.Id))];
        if (!mustChange && before.Count > 0 && IsPointedAt)
        {
            goods = [.. all.Where(good => before.Contains(good.Id))];
        }

        Goods = goods;
        ShowHeads();
        KeepRows(goods.Length);
        for (int i = 0; i < goods.Length; i++)
        {
            _rows[i].ShowGood(goods[i], goods[i].Id == picked, isStarred(goods[i].Id));
        }

        if (_emptyText != null)
        {
            UiKit.SetActive(_emptyText, goods.Length == 0);
        }

        FitRows();
    }

    /// <summary>Scrolls to the row of <paramref name="good"/>, if it has one.</summary>
    public void Reveal(DefinitionId good)
    {
        if (_rows.Find(row => row.Good == good) is MarketRow row)
        {
            _scroll.EnsureControlVisible(row);
        }
    }

    /// <summary>The Good <paramref name="step"/> rows after <paramref name="from"/>, going round; the first or the last when that has no row. Null without any row.</summary>
    public DefinitionId? Next(DefinitionId? from, int step)
    {
        if (Goods.Count == 0)
        {
            return null;
        }

        int index = Goods.ToList().FindIndex(good => good.Id == from);
        return Goods[index >= 0 ? Mathf.PosMod(index + step, Goods.Count) : step > 0 ? 0 : Goods.Count - 1].Id;
    }

    /// <summary>Over the Goods held: "You" for a player, a Side's colour for each Side a Spectator sees.</summary>
    private void ShowHeads()
    {
        if (_ownHead == null || _sideHeads == null)
        {
            return;
        }

        IReadOnlyList<SideView> sides = Goods.Count > 0 ? Goods[0].Sides : [];
        bool isOwn = Goods.Count > 0 && Goods[0].IsOwn;
        while (_heads.Count < sides.Count)
        {
            var more = (Label)_ownHead.Duplicate();
            _sideHeads.AddChild(more);
            _heads.Add(more);
        }

        for (int i = 0; i < _heads.Count; i++)
        {
            UiKit.SetActive(_heads[i], i < sides.Count);
            if (i < sides.Count)
            {
                UiKit.SetText(_heads[i], isOwn ? "You" : SideNames.Of(sides[i].Side)[..3]);
                _heads[i].SelfModulate = isOwn ? Colors.White : UiTheme.SideInk(SidePaletteResource.Default.Of(sides[i].Side).Colour);
            }
        }
    }

    private void KeepRows(int count)
    {
        while (_rows.Count > count)
        {
            MarketRow last = _rows[^1];
            _rows.RemoveAt(_rows.Count - 1);
            _list.RemoveChild(last);
            last.QueueFree();
        }

        while (_rows.Count < count)
        {
            MarketRow row = _rowScene.Instantiate<MarketRow>();
            row.Pressed += () => Clicked?.Invoke(row.Good!.Value);
            row.TradeAsked += (good, amount) => TradeAsked?.Invoke(good, amount);
            row.StarAsked += good => StarAsked?.Invoke(good);
            _list.AddChild(row);
            _rows.Add(row);
        }
    }

    /// <summary>Makes the rows as high as the room allows, and the list as long as its rows. Below the least height it scrolls.</summary>
    private void FitRows()
    {
        if (_rows.Count == 0)
        {
            SetLeastSize(_scroll, Vector2.Zero);
            return;
        }

        float gap = _list.GetThemeConstant("separation");
        float window = _panel.GetViewportRect().Size.Y - (_panel.GetCombinedMinimumSize().Y - _scroll.GetCombinedMinimumSize().Y);
        float room = window - _freeHeightWithGood;
        float height = RowHeightIn(room);
        if (height < _easyRowHeight)
        {
            // All its rows at once matter more.
            room = window - _freeHeight;
            height = Mathf.Min(RowHeightIn(room), _easyRowHeight);
        }

        height = Mathf.Clamp(height, _minRowHeight, _maxRowHeight);
        var size = new Vector2(_rows.Max(row => row.ContentSize.X), height);
        foreach (MarketRow row in _rows)
        {
            SetLeastSize(row, size);
        }

        SetLeastSize(_scroll, new Vector2(0f, Mathf.Min(room, (_rows.Count * (height + gap)) - gap)));

        float RowHeightIn(float space) => Mathf.Floor((space + gap) / _rows.Count) - gap;
    }

    private static void SetLeastSize(Control control, Vector2 size)
    {
        if (control.CustomMinimumSize != size)
        {
            control.CustomMinimumSize = size;
        }
    }
}
