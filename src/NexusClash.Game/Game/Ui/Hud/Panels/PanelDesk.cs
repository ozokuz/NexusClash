using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace NexusClash.Ui.Hud.Panels;

/// <summary>
/// The rules of the panels, without any node: where each stands, and what closes when another opens. <see cref="HudPanels"/> draws it and remembers it.
/// </summary>
public sealed class PanelDesk
{
    /// <summary>What stays free between a panel and what it steps aside for.</summary>
    public const float Gap = 8f;

    /// <summary>What a screen leaves free of the window at each edge.</summary>
    private const float ScreenMargin = 10f;

    private const int LooksAfterOpening = 5;

    private readonly List<DeskPanel> _panels = [];

    /// <summary>Those that are open, the last opened at the end.</summary>
    private readonly List<DeskPanel> _opened = [];

    private Vector2 _window;
    private Rect2[] _bars = [];

    /// <summary>Raised when anything is to be drawn anew.</summary>
    public event Action? Changed;

    /// <summary>Raised when the player changed what is remembered of a panel.</summary>
    public event Action<DeskPanel>? StateChanged;

    public IReadOnlyList<DeskPanel> Panels => _panels;

    /// <param name="measure">How large it is now, minimised or not.</param>
    public DeskPanel Add(HudPanelDefinition definition, Func<Vector2> measure)
    {
        ArgumentNullException.ThrowIfNull(definition);
        DeskPanel panel = new(definition, measure) { State = definition.StartOf(isWatching: false), Spot = definition.Home };
        _panels.Add(panel);
        return panel;
    }

    /// <summary>Makes every panel what <paramref name="stateOf"/> says, as at the start of a match.</summary>
    public void Restore(Func<HudPanelDefinition, PanelState> stateOf)
    {
        ArgumentNullException.ThrowIfNull(stateOf);
        _opened.Clear();
        foreach (DeskPanel panel in _panels)
        {
            panel.State = stateOf(panel.Definition);
            panel.Spot = panel.State.Place ?? panel.Definition.Home;
            panel.LooksLeft = LooksAfterOpening;
            if (panel.State.IsOpen)
            {
                _opened.Add(panel);
            }
        }

        Settle();
    }

    /// <summary>The room there is, and what stands in it that is no panel. A panel that has just opened finds its place anew once it has its real size, and later one that grew over something. Panels at home keep clear of the <paramref name="bars"/>; where one was dragged is the player's affair.</summary>
    public void Fit(Vector2 window, IEnumerable<Rect2> bars)
    {
        Rect2[] standing = [.. bars];
        bool isMoving = window != _window || !standing.SequenceEqual(_bars);
        foreach (DeskPanel panel in Standing.Where(panel => panel.State.Place == null))
        {
            isMoving |= panel.Size != panel.PlacedSize && (panel.LooksLeft > 0 || CoversSomething(panel));
            panel.LooksLeft = Mathf.Max(0, panel.LooksLeft - 1);
        }

        if (isMoving)
        {
            (_window, _bars) = (window, standing);
            Settle();
        }
    }

    public void SetAvailable(DeskPanel panel, bool isAvailable)
    {
        if (panel.IsAvailable != isAvailable)
        {
            panel.IsAvailable = isAvailable;
            panel.LooksLeft = LooksAfterOpening;
            Settle();
        }
    }

    /// <summary>What <paramref name="panel"/> takes of the window, or would.</summary>
    public Rect2 RectOf(DeskPanel panel) => panel.Definition.IsScreen ? new Rect2(Vector2.Zero, _window).Grow(-ScreenMargin) : panel.Spot.In(_window, panel.Size);

    /// <summary>What the panels on the screen take of it. A screen over all of them takes nothing from anybody.</summary>
    public IEnumerable<Rect2> Taken => Standing.Select(RectOf);

    private IEnumerable<DeskPanel> Standing => _opened.Where(panel => panel is { IsShown: true, Definition.IsScreen: false });

    /// <summary>
    /// Shows all of <paramref name="panel"/>. It steps aside for pinned ones where there is room, and unpinned ones that it would still cover close. False when this match hasn't got it.
    /// </summary>
    public bool Open(DeskPanel panel)
    {
        if (!panel.IsAvailable)
        {
            return false;
        }

        panel.WantsAttention = false;
        if (!panel.IsOpen)
        {
            bool isUnfolding = panel.IsShown;
            Set(panel, panel.State with { IsOpen = true, IsMinimised = false });
            _opened.Remove(panel);
            _opened.Add(panel);
            panel.LooksLeft = LooksAfterOpening;
            if (!isUnfolding)
            {
                panel.Spot = panel.State.Place ?? panel.Definition.Home;
                StepAside(panel, OthersShown(panel).Where(other => other.State.IsPinned));
            }

            if (!panel.Definition.IsScreen)
            {
                CloseUnder(panel);
            }
        }

        Changed?.Invoke();
        return true;
    }

    public void Close(DeskPanel panel)
    {
        if (panel.State.IsOpen)
        {
            CloseQuietly(panel);
            Changed?.Invoke();
        }
    }

    /// <summary>What Escape does: closes the screen that is open. False when there is none; a panel is none of its business.</summary>
    public bool CloseScreen()
    {
        if (_opened.Find(panel => panel is { IsShown: true, Definition.IsScreen: true }) is not DeskPanel screen)
        {
            return false;
        }

        Close(screen);
        return true;
    }

    public void SetMinimised(DeskPanel panel, bool isMinimised)
    {
        if (!isMinimised)
        {
            Open(panel);
        }
        else if (panel.IsOpen)
        {
            Set(panel, panel.State with { IsMinimised = true });
            Changed?.Invoke();
        }
    }

    public void SetPinned(DeskPanel panel, bool isPinned)
    {
        Set(panel, panel.State with { IsPinned = isPinned });
        Changed?.Invoke();
    }

    /// <summary>Moves <paramref name="panel"/> with the mouse, as far as the window goes.</summary>
    public void Drag(DeskPanel panel, Vector2 corner)
    {
        Rect2 place = PanelPlace.TopLeft(corner.X, corner.Y).In(_window, panel.Size);
        panel.Spot = PanelPlace.Of(place, _window);
        Changed?.Invoke();
    }

    /// <summary>The mouse let go of <paramref name="panel"/>: that is its place from now on.</summary>
    public void Drop(DeskPanel panel) => Set(panel, panel.State with { Place = panel.Spot });

    public void CallAttention(DeskPanel panel, bool wants)
    {
        bool isUnseen = wants && !panel.IsOpen;
        if (panel.WantsAttention != isUnseen)
        {
            panel.WantsAttention = isUnseen;
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Where something of <paramref name="size"/> that belongs to <paramref name="panel"/> stands: at its side, level with its top where it can, and over the panel only where nothing else fits. It keeps off the
    /// middle of the screen unless it <paramref name="mayCoverMiddle"/>, and then off everything else as far as there is room.
    /// </summary>
    public Rect2 Beside(DeskPanel panel, Vector2 size, bool mayCoverMiddle = false)
    {
        Rect2 owner = RectOf(panel);
        Rect2[] taken = [.. OthersShown(panel).Select(RectOf), .. _bars];
        float[] lefts = [owner.End.X + Gap, owner.Position.X - Gap - size.X, owner.Position.X];
        float[] tops = [owner.Position.Y, owner.End.Y - size.Y, .. NextTo([owner, .. taken], size, Vector2.Axis.Y)];
        var wanted = new Vector2(lefts[0], tops[0]);
        if (BestPlace(size, lefts, tops, wanted, never: [owner], rather: taken, mayCoverMiddle) is Rect2 free)
        {
            return free;
        }

        // On a screen too small for both it hides as little of the panel as it can.
        Vector2[] corners = [wanted, new(owner.Position.X, owner.End.Y + Gap)];
        return corners.Select(corner => PanelPlace.TopLeft(corner.X, corner.Y).In(_window, size)).MinBy(place => place.Intersection(owner).Area);
    }

    private void Set(DeskPanel panel, PanelState state)
    {
        if (panel.State != state)
        {
            panel.State = state;
            StateChanged?.Invoke(panel);
        }
    }

    private void CloseQuietly(DeskPanel panel)
    {
        _opened.Remove(panel);
        Set(panel, panel.State with { IsOpen = false, IsMinimised = false });
    }

    private void CloseUnder(DeskPanel panel)
    {
        Rect2 place = RectOf(panel);
        foreach (DeskPanel covered in OthersShown(panel).Where(other => !other.State.IsPinned && RectOf(other).Intersects(place)).ToArray())
        {
            CloseQuietly(covered);
        }
    }

    private bool CoversSomething(DeskPanel panel)
    {
        Rect2 place = RectOf(panel);
        return _bars.Any(bar => bar.Intersects(place)) || OthersShown(panel).Any(other => RectOf(other).Intersects(place));
    }

    private IEnumerable<DeskPanel> OthersShown(DeskPanel panel) => Standing.Where(other => other != panel);

    /// <summary>Puts the panels that nobody dragged home again, in the order they were opened, each clear of the bars and of the panels that stand already. One that can't go home stays where it stepped aside to, as long as it covers nothing there.</summary>
    private void Settle()
    {
        List<DeskPanel> standing = [.. Standing.Where(panel => panel.State.Place != null)];
        foreach (DeskPanel panel in Standing.Where(panel => panel.State.Place == null))
        {
            PanelPlace before = panel.Spot;
            panel.Spot = panel.Definition.Home;
            if (panel.LooksLeft == 0 && !IsFree(panel, panel.Spot, standing) && IsFree(panel, before, standing))
            {
                panel.Spot = before;
            }
            else
            {
                StepAside(panel, standing);
            }

            panel.PlacedSize = panel.Size;
            standing.Add(panel);
        }

        Changed?.Invoke();
    }

    private bool IsFree(DeskPanel panel, PanelPlace spot, IEnumerable<DeskPanel> others)
    {
        Rect2 place = spot.In(_window, panel.Size);
        return !_bars.Concat(others.Select(RectOf)).Any(each => place.Intersects(each));
    }

    /// <summary>Moves <paramref name="panel"/> clear of <paramref name="others"/>, and of the bars unless it was dragged. Where there is no room for that it keeps clear of the others only, or stays.</summary>
    private void StepAside(DeskPanel panel, IEnumerable<DeskPanel> others)
    {
        Rect2 wanted = RectOf(panel);
        Rect2[] panels = [.. others.Select(RectOf)];
        Rect2[] all = panel.State.Place == null ? [.. panels, .. _bars] : panels;
        if (all.Any(each => wanted.Intersects(each)) && (FindRoom(wanted, all) ?? FindRoom(wanted, panels)) is Rect2 room)
        {
            panel.Spot = PanelPlace.Of(room, _window);
        }
    }

    /// <summary>The place nearest to <paramref name="wanted"/> where it covers none of <paramref name="taken"/>, rather not over the middle of the screen; null when there is no room.</summary>
    private Rect2? FindRoom(Rect2 wanted, Rect2[] taken) => BestPlace(
        wanted.Size, [wanted.Position.X, .. NextTo(taken, wanted.Size, Vector2.Axis.X)], [wanted.Position.Y, .. NextTo(taken, wanted.Size, Vector2.Axis.Y)], wanted.Position, never: taken, rather: [], mayCoverMiddle: false);

    /// <summary>The best place in the window for something of <paramref name="size"/> with its corner on one of the <paramref name="lefts"/> and <paramref name="tops"/>; null when there is none.</summary>
    /// <param name="wanted">The corner it is best near to.</param>
    /// <param name="never">What it must not cover.</param>
    /// <param name="rather">What it covers as little of as it can.</param>
    private Rect2? BestPlace(Vector2 size, float[] lefts, float[] tops, Vector2 wanted, Rect2[] never, Rect2[] rather, bool mayCoverMiddle)
    {
        var window = new Rect2(Vector2.Zero, _window);
        return (from left in lefts
                from top in tops
                let place = new Rect2(left, top, size)
                where window.Encloses(place) && !never.Any(each => place.Intersects(each))
                orderby !mayCoverMiddle && place.HasPoint(_window * 0.5f), rather.Sum(each => each.Intersection(place).Area), place.Position.DistanceSquaredTo(wanted)
                select (Rect2?)place).FirstOrDefault();
    }

    /// <summary>Where something of <paramref name="size"/> can begin right before and right after each of <paramref name="taken"/>.</summary>
    private static IEnumerable<float> NextTo(Rect2[] taken, Vector2 size, Vector2.Axis axis) =>
        taken.SelectMany(each => new[] { each.Position[(int)axis] - Gap - size[(int)axis], each.End[(int)axis] + Gap });
}
