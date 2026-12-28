using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Notices;

/// <summary>
/// What goes on, in at most <see cref="NoticeBoard.MostLines"/> lines under the clock, authored in notice_list.tscn. The node itself is as large as they get, whatever shows in it, so what
/// keeps clear of it never jumps. <see cref="MatchNotices"/> reads what there is, and <see cref="NoticeBoard"/> decides what shows.
/// </summary>
public sealed partial class NoticeList : Control
{
    /// <summary>How often it looks at the match, in ticks. Its clocks count seconds.</summary>
    private const int LookTicks = TickRate.TicksPerSecond / 4;

    [Export] private Container _lines = null!;
    [Export] private Label _more = null!;
    [Export] private PackedScene _rowScene = null!;

    private readonly NoticeBoard _board = new();
    private readonly List<NoticeRow> _rows = [];
    private MatchController? _match;
    private MatchNotices? _notices;
    private long _shownAt;

    /// <summary>Raised when the player clicks a notice.</summary>
    public event Action<Notice>? Picked;

    /// <summary>Raised when there may be other notices than before, or one was dismissed.</summary>
    public event Action? Changed;

    public NoticeBoard Board => _board;

    /// <summary>The lines that say something, from the top.</summary>
    public IReadOnlyList<NoticeRow> Rows => [.. _rows.Where(row => row is { Visible: true, Notice: not null })];

    /// <summary>"and 2 more", or nothing.</summary>
    public string MoreText => _more.Visible ? _more.Text : string.Empty;

    public override void _Ready() => UiKit.AddTooltip(_more, () => new TooltipContent { Title = "More that goes on", Body = string.Join('\n', _board.More.Select(notice => notice.Text)) });

    /// <summary>Shows what goes on in <paramref name="match"/> from now on.</summary>
    /// <param name="isListed">See <see cref="MatchNotices"/>.</param>
    public void Bind(MatchController? match, Func<EntityId, bool> isListed)
    {
        _match = match;
        _notices = match == null ? null : new MatchNotices(isListed);
        _board.Clear();
        Refresh();
    }

    public override void _Process(double delta)
    {
        bool isHeld = Rows.Count > 0 && _lines.GetGlobalRect().HasPoint(GetGlobalMousePosition());
        bool wasHeld = _board.IsHeld;
        _board.IsHeld = isHeld;
        if (_match != null && IsInstanceValid(_match) && _match.LastView is MatchView view && (Math.Abs(view.Tick - _shownAt) >= LookTicks || (wasHeld && !isHeld)))
        {
            Refresh();
        }
    }

    /// <summary>Works the notices out from the newest view now.</summary>
    public void Refresh()
    {
        MatchController? match = _match != null && IsInstanceValid(_match) ? _match : null;
        _shownAt = match?.LastView?.Tick ?? 0;
        if (_board.Update(match == null ? [] : _notices!.Of(match)) && match is { EffectsSuppressed: false })
        {
            NexusClashAudio.PlayCue(this, AudioCue.Bell);
        }

        Changed?.Invoke();
        Redraw();
    }

    /// <summary>Whether only what is urgent shows.</summary>
    public void ShowUrgentOnly(bool isUrgentOnly)
    {
        if (_board.IsUrgentOnly != isUrgentOnly)
        {
            _board.IsUrgentOnly = isUrgentOnly;
            Redraw();
        }
    }

    private void Redraw()
    {
        for (int i = 0; i < Mathf.Max(_board.Lines.Count, _rows.Count); i++)
        {
            if (i == _rows.Count)
            {
                NoticeRow added = _rowScene.Instantiate<NoticeRow>();
                _lines.AddChild(added);
                added.Picked += notice => Picked?.Invoke(notice);
                added.Dismissed += Dismiss;
                _rows.Add(added);
            }

            UiKit.SetActive(_rows[i], i < _board.Lines.Count);
            _rows[i].Show(i < _board.Lines.Count ? _board.Lines[i] : null);
        }

        UiKit.SetActive(_more, _board.More.Count > 0);
        UiKit.SetText(_more, $"and {_board.More.Count} more");
    }

    private void Dismiss(Notice notice)
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        _board.Dismiss(notice);
        Changed?.Invoke();
        Redraw();
    }
}
