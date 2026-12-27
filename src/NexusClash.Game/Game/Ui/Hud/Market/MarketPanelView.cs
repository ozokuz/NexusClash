using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;

namespace NexusClash.Ui.Hud.Market;

/// <summary>
/// The Market on the left of the HUD, authored in market_panel.tscn: a <see cref="MarketRow"/> for each Good and the panel of the picked
/// one. It shows only in a match that has a Market. A Spectator sees every Side's Goods and lines, and trades nothing.
/// The whole of it works by keyboard: M takes the keys, and gives them back.
/// </summary>
public sealed partial class MarketPanelView : Node
{
    /// <summary>The room for the list and the Good's panel beside it.</summary>
    [Export] private Control _area = null!;
    [Export] private UiPanel _panel = null!;
    [Export] private Container _list = null!;
    [Export] private ScrollContainer _scroll = null!;
    [Export] private PackedScene _rowScene = null!;
    [Export] private Container _sideHeads = null!;
    [Export] private Label _ownHead = null!;
    [Export] private MarketGoodPanel _goodPanel = null!;

    /// <summary>How high a row is: as high as the room allows, between these two.</summary>
    [Export] private float _minRowHeight = 12f;
    [Export] private float _maxRowHeight = 26f;

    private readonly List<MarketRow> _rows = [];
    private readonly List<Label> _heads = [];
    private MatchController? _match;
    private MatchView? _shown;
    private IReadOnlyList<MarketGood> _goods = [];
    private DefinitionId? _picked;
    private bool _hasKeys;

    /// <summary>The player sold a Good by hand, or set a line that sells it.</summary>
    public event Action? SaleMade;

    /// <summary>Told of a Good clicked; when it answers true, the click was for a Scheme that waits for its Good.</summary>
    public Func<DefinitionId, bool>? AimedAt { get; set; }

    public Control Panel => _panel;

    /// <summary>The rows, in the Market's order of Goods.</summary>
    public IReadOnlyList<MarketRow> Rows => _rows;

    public MarketGoodPanel GoodPanel => _goodPanel;

    /// <summary>The Good whose panel is open; null for none.</summary>
    public DefinitionId? Picked => _picked;

    /// <summary>True while the Market has the keyboard.</summary>
    public bool HasKeys => _hasKeys;

    public override void _Ready()
    {
        _heads.Add(_ownHead);
        _goodPanel.OrderAsked += Give;
        _goodPanel.CloseAsked += Close;
        _area.GetParentControl().Resized += FitRows;
    }

    /// <summary>Shows the Market in <paramref name="match"/>'s views from now on.</summary>
    /// <summary>Knows whether the key that takes the keys counts now.</summary>
    public HumanPlayerInput? PlayerInput { get; set; }

    public void Bind(MatchController? match)
    {
        _match = match;
        _picked = null;
        SetKeys(false);
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (_match != null && GodotObject.IsInstanceValid(_match) && !ReferenceEquals(_match.LastView, _shown))
        {
            Refresh();
        }

        // A field that the mouse went into needs the letters too, which the camera would otherwise read.
        HoldKeyboard(_hasKeys || _goodPanel.IsTyping);
    }

    /// <summary>Redraws everything from the newest view now.</summary>
    public void Refresh()
    {
        MatchController? match = _match != null && GodotObject.IsInstanceValid(_match) ? _match : null;
        _shown = match?.LastView;
        _goods = match != null ? MarketGood.AllOf(match) : [];
        UiKit.SetActive(_panel, _goods.Count > 0);
        ShowHeads();
        KeepRows(_goods.Count);
        for (int i = 0; i < _goods.Count; i++)
        {
            _rows[i].ShowGood(_goods[i], _goods[i].Id == _picked);
        }

        FitRows();
        _goodPanel.ShowGood(_goods.FirstOrDefault(good => good.Id == _picked), _hasKeys);
    }

    /// <summary>Opens the panel of <paramref name="good"/>.</summary>
    public void Pick(DefinitionId good)
    {
        _picked = good;
        Refresh();
        int index = IndexOfPicked();
        if (index >= 0)
        {
            _scroll.EnsureControlVisible(_rows[index]);
        }
    }

    /// <summary>Closes the Good's panel and gives the keyboard back.</summary>
    public void Close()
    {
        _goodPanel.StopTyping();
        SetKeys(false);
        _picked = null;
        Refresh();
    }

    public override void _Input(InputEvent @event)
    {
        if (!_panel.Visible || MatchFlowController.IsOverlayActiveIn(this))
        {
            return;
        }

        // Somebody else's text field, such as the debug menu's.
        if (GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit && !_goodPanel.IsTyping)
        {
            return;
        }

        // A click anywhere else ends the typing, as the Map doesn't take the focus itself.
        if (@event is InputEventMouseButton { Pressed: true } click && _goodPanel.IsTyping
            && GetViewport().GuiGetFocusOwner() is Control field && !field.GetGlobalRect().HasPoint(click.Position))
        {
            _goodPanel.StopTyping();
        }
        else if (@event is InputEventKey or InputEventMouseButton && @event.IsPressed()
            && HandleKey(Binding.Of(@event), ControlBindings.Current.IsHeld(GameActions.AddModifier, @event), @event.IsEcho()))
        {
            GetViewport().SetInputAsHandled();
        }
    }

    /// <summary>
    /// What <paramref name="press"/> does on the Market; false when it is nothing of the Market's. <see cref="GameActions.ToggleMarket"/> takes the keys and gives them back.
    /// Then Up and Down pick a Good, Left sells and Right buys one of it, or ten with <paramref name="addHeld"/>, and Enter goes to its lines.
    /// </summary>
    public bool HandleKey(Binding press, bool addHeld, bool isEcho = false)
    {
        if (_goodPanel.IsTyping)
        {
            // Everything else is for the field. Enter starts the line and is done with it.
            if (press == Key.Escape)
            {
                _goodPanel.StopTyping();
            }

            return press == Key.Escape;
        }

        if (!isEcho && ControlBindings.Current.Has(GameActions.ToggleMarket, press) && PlayerInput?.IsLive(GameActions.ToggleMarket) != false)
        {
            if (_hasKeys)
            {
                Close();
            }
            else if (_goods.Count > 0)
            {
                SetKeys(true);
                Pick(_picked ?? _goods[0].Id);
            }

            return true;
        }

        if (!_hasKeys)
        {
            return false;
        }

        int amount = addHeld ? MarketGoodPanel.Many : MarketGoodPanel.Few;
        switch (press.Key)
        {
            case Key.Up:
                PickNext(-1);
                return true;
            case Key.Down:
                PickNext(1);
                return true;
            case Key.Left:
                _goodPanel.Trade(-amount);
                return true;
            case Key.Right:
                _goodPanel.Trade(amount);
                return true;
            case Key.Enter or Key.KpEnter:
                _goodPanel.StartTyping();
                return true;
            case Key.Escape:
                Close();
                return true;
            default:
                return false;
        }
    }

    private int IndexOfPicked() => _goods.ToList().FindIndex(good => good.Id == _picked);

    private void PickNext(int step)
    {
        if (_goods.Count > 0)
        {
            Pick(_goods[Mathf.PosMod(IndexOfPicked() + step, _goods.Count)].Id);
        }
    }

    private void SetKeys(bool hasKeys)
    {
        _hasKeys = hasKeys;
        HoldKeyboard(hasKeys);
    }

    private void HoldKeyboard(bool holds)
    {
        if (holds != IsInGroup(UiGroups.KeyboardHolder))
        {
            if (holds)
            {
                AddToGroup(UiGroups.KeyboardHolder);
            }
            else
            {
                RemoveFromGroup(UiGroups.KeyboardHolder);
            }
        }
    }

    /// <summary>Over the Goods held: "You" for a player, a Side's colour for each Side a Spectator sees.</summary>
    private void ShowHeads()
    {
        IReadOnlyList<SideView> sides = _goods.Count > 0 ? _goods[0].Sides : [];
        bool isOwn = _goods.Count > 0 && _goods[0].IsOwn;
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
                _heads[i].SelfModulate = isOwn ? Colors.White : SidePaletteResource.Default.Of(sides[i].Side).Colour;
            }
        }
    }

    private void KeepRows(int count)
    {
        if (_rows.Count == count)
        {
            return;
        }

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
            int index = _rows.Count;
            row.Pressed += () => Click(index);
            _list.AddChild(row);
            _rows.Add(row);
        }
    }

    /// <summary>Makes the rows as high as the room allows, and the list as long as its rows. Below the least height it scrolls.</summary>
    private void FitRows()
    {
        if (_rows.Count == 0)
        {
            return;
        }

        float gap = _list.GetThemeConstant("separation");
        // What the anchors give, as the area itself never gets smaller than the rows it holds now.
        float given = (_area.GetParentControl().Size.Y * (_area.AnchorBottom - _area.AnchorTop)) + _area.OffsetBottom - _area.OffsetTop;
        float room = given - (_panel.GetCombinedMinimumSize().Y - _scroll.GetCombinedMinimumSize().Y);
        float height = Mathf.Clamp(Mathf.Floor((room + gap) / _rows.Count) - gap, _minRowHeight, _maxRowHeight);
        var size = new Vector2(_rows[0].ContentSize.X, height);
        foreach (MarketRow row in _rows)
        {
            SetLeastSize(row, size);
        }

        SetLeastSize(_scroll, new Vector2(0f, Mathf.Min(room, (_rows.Count * (height + gap)) - gap)));
    }

    private static void SetLeastSize(Control control, Vector2 size)
    {
        if (control.CustomMinimumSize != size)
        {
            control.CustomMinimumSize = size;
        }
    }

    private void Click(int index)
    {
        if (AimedAt?.Invoke(_goods[index].Id) == true)
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        if (_goods[index].Id == _picked)
        {
            Close();
        }
        else
        {
            Pick(_goods[index].Id);
        }
    }

    private void Give(Func<SideId, MatchOrder> order)
    {
        if (_match is { IsSpectating: false } match)
        {
            MatchOrder given = order(match.LocalSide);
            HudOrders.Give(this, match, given, outcome => HearOutcome(given, outcome));
        }
    }

    /// <summary>Only a sale by hand is heard: a line may sell every few seconds. Every trade by hand has its slip.</summary>
    private void HearOutcome(MatchOrder order, OrderOutcome outcome)
    {
        if (outcome is { Succeeded: true, Kind: MatchOrderKind.SellGood or MatchOrderKind.BuyGood })
        {
            _goodPanel.ShowSlip(order, outcome.Sum);
        }

        if (outcome is { Succeeded: true, Kind: MatchOrderKind.SellGood })
        {
            NexusClashAudio.PlayCue(this, AudioCue.Sale);
        }

        if (outcome is { Succeeded: true, Kind: MatchOrderKind.SellGood or MatchOrderKind.SetSellLine })
        {
            SaleMade?.Invoke();
        }
    }
}
