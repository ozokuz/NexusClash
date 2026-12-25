using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Rivals;

/// <summary>
/// The Sides on the right of the HUD, authored in rivals_panel.tscn: a <see cref="RivalRow"/> each, in Seat order, the player's own included.
/// It shows only in a match where Sides have a Worth. One Side's Worth is open at a time.
/// </summary>
public sealed partial class RivalsPanelView : Node
{
    [Export] private UiPanel _panel = null!;
    [Export] private Container _list = null!;
    [Export] private PackedScene _rowScene = null!;

    private readonly List<RivalRow> _rows = [];
    private MatchController? _match;
    private MatchView? _shown;
    private SideId? _open;

    public Control Panel => _panel;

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
        UiKit.SetActive(_panel, sides.Length > 0);
        KeepRows(sides.Length);
        for (int i = 0; i < sides.Length; i++)
        {
            _rows[i].ShowSide(sides[i], isOwn: sides[i].Side == match!.ControlledSide, open: sides[i].Side == _open);
            _rows[i].Shares.ShowSide(sides[i], match.ControlledSide is SideId player ? _shown!.SideOf(player) : null, SharesOf(match));
        }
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
            row.Shares.SaleAsked += holder => SellShare(index, holder);
            _rows.Add(row);
        }
    }

    private void Click(int index)
    {
        if (SideAt(index) is { Worth.Parts: not null } side)
        {
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            Toggle(side.Side);
        }
    }

    /// <summary>The Side row number <paramref name="index"/> shows.</summary>
    private SideView? SideAt(int index) => _shown?.Sides.Where(side => side.Worth != null).ElementAtOrDefault(index);
}
