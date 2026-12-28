using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Ui.Hud.Panels;

namespace NexusClash.Ui.Hud.Notices;

/// <summary>
/// The one rule for which notices show and in what order, without any node: what is urgent, then running deadlines by the time they have left, then the rest, <see cref="MostLines"/> at most.
/// A notice stays until its matter is over or the player dismisses it. A dismissed one comes back once, when it gets loud. Deadlines close together keep their order (<see cref="SureSeconds"/>).
/// </summary>
public sealed class NoticeBoard
{
    public const int MostLines = 4;

    /// <summary>A line goes before one above it only when it ends sooner by this much: some countdowns tick once a second and others don't, and two that end together would change places all the time.</summary>
    private const float SureSeconds = 1.5f;

    /// <summary>The keys of all that goes on, in the order they last had.</summary>
    private readonly List<string> _order = [];

    private readonly HashSet<string> _known = [];
    private readonly HashSet<string> _loud = [];
    private readonly HashSet<string> _read = [];

    /// <summary>Those dismissed, with whether they were loud then.</summary>
    private readonly Dictionary<string, bool> _dismissed = [];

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
    /// <returns>True when one the player knew already got loud, or one is urgent now. Any other that is loud from the start is told of by its own news.</returns>
    public bool Update(IEnumerable<Notice> now)
    {
        _notices = [.. now];
        HashSet<string> keys = [.. _notices.Select(notice => notice.Key)];
        _known.IntersectWith(keys);
        _read.IntersectWith(keys);
        foreach (string over in _dismissed.Keys.Where(key => !keys.Contains(key)).ToArray())
        {
            _dismissed.Remove(over);
        }

        string[] loud = [.. _notices.Where(notice => notice.IsLoud).Select(notice => notice.Key)];
        bool gotLoud = _notices.Any(notice => notice.IsLoud && !_loud.Contains(notice.Key) && (notice.IsUrgent || _known.Contains(notice.Key)));
        _loud.Clear();
        _loud.UnionWith(loud);
        _known.UnionWith(keys);
        Arrange();
        return gotLoud;
    }

    public void Dismiss(Notice notice)
    {
        ArgumentNullException.ThrowIfNull(notice);
        _dismissed[notice.Key] = notice.IsLoud;
        Arrange();
    }

    /// <summary>Forgets everything, for another match.</summary>
    public void Clear()
    {
        (_notices, _shown) = ([], []);
        _known.Clear();
        _loud.Clear();
        _read.Clear();
        _dismissed.Clear();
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

    private bool IsDismissed(Notice notice) => _dismissed.TryGetValue(notice.Key, out bool wasLoud) && (wasLoud || !notice.IsLoud);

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

    private static bool IsBefore(Notice notice, Notice other, float sureSeconds) =>
        notice.IsUrgent != other.IsUrgent ? notice.IsUrgent
        : notice.IsDeadline != other.IsDeadline ? notice.IsDeadline
        : notice.SecondsLeft is float left && (other.SecondsLeft is not float othersLeft || left < othersLeft - sureSeconds);

    private void Arrange()
    {
        Notice[] all = [.. InOrder().Where(notice => _isUrgentOnly ? notice.IsLoud && !IsDismissed(notice) : !IsDismissed(notice))];
        bool isHeld = IsHeld && !all.Any(notice => notice.IsLoud && !_shown.Contains(notice.Key));
        Notice?[] kept = isHeld ? [.. _shown.Select(key => Array.Find(all, notice => notice.Key == key))] : [];
        Notice[] rest = [.. all.Where(notice => !kept.Contains(notice))];
        int room = MostLines - kept.Length;
        Lines = [.. kept, .. rest.Take(room)];
        More = [.. rest.Skip(room)];
        _shown = isHeld ? [.. _shown, .. rest.Take(room).Select(notice => notice.Key)] : [.. Lines.Select(notice => notice!.Key)];
    }
}
