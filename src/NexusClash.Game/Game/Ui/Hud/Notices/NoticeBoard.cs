using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Ui.Hud.Panels;

namespace NexusClash.Ui.Hud.Notices;

/// <summary>
/// The one rule for which notices show and in what order, without any node: what is urgent, then what is or was loud, then running deadlines by the time they have left, then the rest, <see cref="MostLines"/> at most.
/// What is loud is never among those without a line while one that isn't has one. A notice stays until its matter is over or the player dismisses it. A dismissed one that the player can act on comes back
/// once, shortly before its end. Deadlines close together keep their order (<see cref="SureSeconds"/>).
/// </summary>
public sealed class NoticeBoard
{
    public const int MostLines = 4;

    /// <summary>A line goes before one above it only when it ends sooner by this much: some countdowns tick once a second and others don't, and two that end together would change places all the time.</summary>
    private const float SureSeconds = 1.5f;

    private const float Never = -1f;

    /// <summary>The keys of all that goes on, in the order they last had.</summary>
    private readonly List<string> _order = [];

    private readonly HashSet<string> _known = [];
    private readonly HashSet<string> _loud = [];
    private readonly HashSet<string> _read = [];

    /// <summary>Those that were loud at some time. They stay before the others, as a bid at the last moment makes an auction quiet again and the next one loud, and lines would change places each time.</summary>
    private readonly HashSet<string> _wereLoud = [];

    /// <summary>Those dismissed, with how many seconds before its end each comes back, if it is loud then; <see cref="Never"/> for good.</summary>
    private readonly Dictionary<string, float> _dismissed = [];

    /// <summary>Those that came back.</summary>
    private readonly HashSet<string> _cameBack = [];

    private Notice[] _notices = [];
    private string[] _shown = [];
    private bool _isUrgentOnly;

    /// <summary>What stands in each line from the top; null for a line that is kept empty while the lines are held.</summary>
    public IReadOnlyList<Notice?> Lines { get; private set; } = [];

    /// <summary>Those there is no line for.</summary>
    public IReadOnlyList<Notice> More { get; private set; } = [];

    /// <summary>Keeps every line where it is, as while the mouse is on them: one that is over leaves its line empty. Something loud still takes its place.</summary>
    public bool IsHeld { get; set; }

    /// <summary>Shows only what is loud, as under "hide all".</summary>
    public bool IsUrgentOnly
    {
        get => _isUrgentOnly;
        set
        {
            _isUrgentOnly = value;
            Arrange();
        }
    }

    /// <summary>Takes up what goes on <paramref name="now"/>.</summary>
    /// <returns>True when one the player knew already got loud or came back, or one is urgent now. Any other that is loud from the start is told of by its own news.</returns>
    public bool Update(IEnumerable<Notice> now)
    {
        _notices = [.. now];
        HashSet<string> keys = [.. _notices.Select(notice => notice.Key)];
        _known.IntersectWith(keys);
        _read.IntersectWith(keys);
        _wereLoud.IntersectWith(keys);
        _cameBack.IntersectWith(keys);
        foreach (string over in _dismissed.Keys.Where(key => !keys.Contains(key)).ToArray())
        {
            _dismissed.Remove(over);
        }

        string[] back = [.. _notices.Where(notice => _dismissed.ContainsKey(notice.Key) && !IsDismissed(notice)).Select(notice => notice.Key)];
        foreach (string key in back)
        {
            _dismissed.Remove(key);
            _cameBack.Add(key);
        }

        string[] loud = [.. _notices.Where(notice => notice.IsLoud).Select(notice => notice.Key)];
        bool gotLoud = back.Length > 0 || _notices.Any(notice => notice.IsLoud && !IsDismissed(notice) && !_loud.Contains(notice.Key) && (notice.IsUrgent || _known.Contains(notice.Key)));
        _loud.Clear();
        _loud.UnionWith(loud);
        _wereLoud.UnionWith(loud);
        _known.UnionWith(keys);
        Arrange();
        return gotLoud;
    }

    public void Dismiss(Notice notice)
    {
        ArgumentNullException.ThrowIfNull(notice);
        // One that is loud already comes back when half of its time is over, and no sooner than others get loud.
        _dismissed[notice.Key] = _cameBack.Contains(notice.Key) ? Never
            : !notice.IsLoud ? float.MaxValue
            : ComesBack(notice) ? Math.Min(Notice.UsualLoudSeconds, notice.SecondsLeft.GetValueOrDefault() * 0.5f)
            : Never;
        Arrange();
    }

    /// <summary>Whether <paramref name="notice"/> would show once more if the player dismissed it now.</summary>
    public bool ComesBack(Notice notice)
    {
        ArgumentNullException.ThrowIfNull(notice);
        return notice is { IsDeadline: true, CanAct: true } && !_cameBack.Contains(notice.Key);
    }

    /// <summary>Forgets everything, for another match.</summary>
    public void Clear()
    {
        (_notices, _shown) = ([], []);
        _known.Clear();
        _loud.Clear();
        _wereLoud.Clear();
        _read.Clear();
        _dismissed.Clear();
        _cameBack.Clear();
        _order.Clear();
        Arrange();
    }

    /// <summary>The player has <paramref name="panel"/> open and sees what is in it.</summary>
    public void Read(HudPanelDefinition panel) => _read.UnionWith(_notices.Where(notice => notice.Panel == panel).Select(notice => notice.Key));

    /// <summary>The player went to see what <paramref name="notice"/> is about.</summary>
    public void Read(Notice notice)
    {
        ArgumentNullException.ThrowIfNull(notice);
        _read.Add(notice.Key);
    }

    /// <summary>Whether something in <paramref name="panel"/> has a notice that the player neither dismissed nor looked at there.</summary>
    public bool IsUnread(HudPanelDefinition panel) => _notices.Any(notice => notice.Panel == panel && !_read.Contains(notice.Key) && !_dismissed.ContainsKey(notice.Key));

    private bool IsDismissed(Notice notice) => _dismissed.TryGetValue(notice.Key, out float backAt) && !(notice.IsLoud && notice.SecondsLeft.GetValueOrDefault() <= backAt);

    /// <summary>All that goes on in order: as before, but for what is new and what now surely ends before the one above it.</summary>
    private List<Notice> InOrder()
    {
        List<Notice> sorted = [];
        foreach (Notice notice in _notices.OrderBy(notice => _order.IndexOf(notice.Key) is >= 0 and int before ? before : int.MaxValue))
        {
            float sure = _order.Contains(notice.Key) ? SureSeconds : 0f;
            int place = sorted.Count;
            while (place > 0 && IsBefore(notice, sorted[place - 1], sure))
            {
                place--;
            }

            sorted.Insert(place, notice);
        }

        _order.Clear();
        _order.AddRange(sorted.Select(notice => notice.Key));
        return sorted;
    }

    private bool IsBefore(Notice notice, Notice other, float sureSeconds) =>
        notice.IsUrgent != other.IsUrgent ? notice.IsUrgent
        : _wereLoud.Contains(notice.Key) != _wereLoud.Contains(other.Key) ? _wereLoud.Contains(notice.Key)
        : notice.IsDeadline != other.IsDeadline ? notice.IsDeadline
        : notice.SecondsLeft is float left && (other.SecondsLeft is not float othersLeft || left < othersLeft - sureSeconds);

    private void Arrange()
    {
        Notice[] all = [.. InOrder().Where(notice => _isUrgentOnly ? notice.IsLoud && !IsDismissed(notice) : !IsDismissed(notice))];
        bool isHeld = IsHeld && !all.Any(notice => notice.IsLoud && !_shown.Contains(notice.Key));
        Notice?[] kept = isHeld ? [.. _shown.Select(key => Array.Find(all, notice => notice.Key == key))] : [];
        Notice[] rest = [.. all.Where(notice => !kept.Contains(notice))];
        int room = MostLines - kept.Length;
        HashSet<string> added = [.. rest.OrderByDescending(notice => notice.IsLoud).Take(room).Select(notice => notice.Key)];
        Lines = [.. kept, .. rest.Where(notice => added.Contains(notice.Key))];
        More = [.. rest.Where(notice => !added.Contains(notice.Key))];
        _shown = isHeld ? [.. _shown, .. rest.Where(notice => added.Contains(notice.Key)).Select(notice => notice.Key)] : [.. Lines.Select(notice => notice!.Key)];
    }
}
