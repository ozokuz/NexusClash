using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Buyouts;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Hud.Schemes;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Rivals;

/// <summary>
/// The panel of the Sides, authored in rivals_panel.tscn: a <see cref="RivalRow"/> each, in Seat order, the player's own included.
/// There is one only in a match where Sides have a Worth. One Side's Worth is open at a time.
/// </summary>
public sealed partial class RivalsPanelView : Node
{
    [Export] private HudPanel _panel = null!;
    [Export] private Container _list = null!;
    [Export] private PackedScene _rowScene = null!;
    [Export] private Control _bellSpace = null!;
    [Export] private Label _bell = null!;

    private readonly List<RivalRow> _rows = [];
    private MatchController? _match;
    private MatchView? _shown;
    private SideId? _open;
    private bool _ownSharesAreDown;

    /// <summary>Told of a Side clicked; when it answers true, the click was for a Scheme that waits for its Side.</summary>
    public Func<SideId, bool>? AimedAt { get; set; }

    /// <summary>Raised when something makes the player's own Shares cheaper than their Worth.</summary>
    public event Action? OwnSharesFell;

    public HudPanel Panel => _panel;

    /// <summary>"Closing Bell in 4:59" when it is near, else nothing.</summary>
    public string BellText => _bellSpace.Visible ? _bell.Text : string.Empty;

    /// <summary>The rows, in Seat order.</summary>
    public IReadOnlyList<RivalRow> Rows => _rows;

    /// <summary>Shows the Sides of <paramref name="match"/> from now on.</summary>
    public void Bind(MatchController? match)
    {
        _match = match;
        _open = null;
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (_match != null && GodotObject.IsInstanceValid(_match) && !ReferenceEquals(_match.LastView, _shown))
        {
            Refresh();
        }
    }

    /// <summary>Redraws everything from the newest view now.</summary>
    public void Refresh()
    {
        MatchController? match = _match != null && GodotObject.IsInstanceValid(_match) ? _match : null;
        _shown = match?.LastView;
        SideView[] sides = [.. _shown?.Sides.Where(side => side.Worth != null) ?? []];
        _panel.IsAvailable = sides.Length > 0;
        KeepRows(sides.Length);
        for (int i = 0; i < sides.Length; i++)
        {
            SideId? player = match!.ControlledSeat;
            bool isOwn = sides[i].Side == player;
            _rows[i].ShowSide(sides[i], match.Config.CharacterNameOf(sides[i].Side), isOwn, open: sides[i].Side == _open);
            _rows[i].Shares.ShowSide(_shown!, sides[i], player is SideId own ? _shown!.SideOf(own) : null, EconomyOf(match), SchemesText.SharesClosedFor(_shown!, sides[i].Side));
            _rows[i].ShowBuyouts(sides[i], _shown!, player, isOwn ? match.LocalSide : null);
            ShowSends(_rows[i], sides[i], match);
            _rows[i].ShowBooks(sides[i], match, isOwn);
        }

        ShowBell(match);
        bool isDown = match?.ControlledSeat is SideId seat && _shown?.SideOf(seat)?.Shares?.PricePerMille < RivalRow.UsualPerMille;
        if (isDown && !_ownSharesAreDown)
        {
            _panel.WantsAttention = true;
            OwnSharesFell?.Invoke();
        }

        _ownSharesAreDown = isDown;
    }

    /// <summary>Opens the lines of <paramref name="side"/>'s Worth, or closes them when they are open.</summary>
    public void Toggle(SideId side)
    {
        _open = _open == side ? null : side;
        Refresh();
    }

    private void KeepRows(int count)
    {
        while (_rows.Count > count)
        {
            RivalRow last = _rows[^1];
            _rows.RemoveAt(_rows.Count - 1);
            _list.RemoveChild(last);
            last.QueueFree();
        }

        while (_rows.Count < count)
        {
            RivalRow row = _rowScene.Instantiate<RivalRow>();
            int index = _rows.Count;
            _list.AddChild(row);
            row.Head.Pressed += () => Click(index);
            row.Shares.BuyAsked += holder => BuyShare(index, holder);
            row.TakeShareAsked += holder => BuyShare(index, holder);
            row.PlayAsAsked += PlayAs;
            row.SendAsked += SendCredits;
            row.OpenBooksAsked += OpenBooks;
            row.Shares.SaleAsked += holder => SellShare(index, holder);
            _rows.Add(row);
        }
    }

    private void Click(int index)
    {
        if (SideAt(index) is SideView aimed && AimedAt?.Invoke(aimed.Side) == true)
        {
            return;
        }

        if (SideAt(index) is { Worth.Parts: not null } side)
        {
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            Toggle(side.Side);
        }
    }

    private void OpenBooks()
    {
        if (_match?.ControlledSeat is SideId player)
        {
            Give(MatchOrder.OpenBooks(player));
        }
    }

    private void PlayAs(SideId side)
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        _match?.PlayAs(side);
    }

    /// <summary>Counts down to the Closing Bell once it is near.</summary>
    private void ShowBell(MatchController? match)
    {
        long left = _shown?.Buyouts is BuyoutsView buyouts ? buyouts.ClosingBellTick - _shown.Tick : long.MaxValue;
        bool isNear = match != null && left <= BuyoutNotice.NoticeTicksOf(match);
        UiKit.SetActive(_bellSpace, isNear);
        if (isNear)
        {
            UiKit.SetText(_bell, $"Closing Bell in {BuyoutText.Clock(left)}");
        }
    }

    /// <summary>The Side row number <paramref name="index"/> shows.</summary>
    private SideView? SideAt(int index) => _shown?.Sides.Where(side => side.Worth != null).ElementAtOrDefault(index);
}
