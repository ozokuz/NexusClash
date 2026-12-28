using System.Collections.Generic;
using Godot;

namespace NexusClash.Ui.Kit;

/// <summary>
/// Shows one tooltip at a time for whichever <see cref="UiTooltipTrigger"/> the
/// pointer rests on: after <see cref="ShowDelaySeconds"/> of hovering, next to
/// the cursor, flipped left/below at the screen edges and kept on screen. A trigger may have it sooner
/// (<see cref="UiTooltipTrigger.IsQuick"/>) and in a fixed place (<see cref="UiTooltipTrigger.Under"/>).
/// Hidden while any blocker is set. Uses unscaled time so it also works while paused.
/// The tooltip itself is authored in tooltip.tscn (<see cref="TooltipView"/>). Registered as the
/// <see cref="AutoloadName"/> autoload; reach it with <see cref="From"/>.
/// </summary>
public sealed partial class TooltipService : Node
{
    public const float ShowDelaySeconds = 0.35f;
    public const float QuickDelaySeconds = 0.08f;
    public const float MaxWidth = 300f;
    public const int SortingOrder = 500;
    public const string ScenePath = "res://Game/Ui/Kit/tooltip.tscn";
    public const string AutoloadName = "TooltipService";
    public const string AutoloadPath = "res://Game/Ui/Kit/TooltipService.cs";

    public const string BlockPlacing = "placing";
    public const string BlockDragSelect = "drag-select";

    private const float GapRight = 16f;
    private const float GapAbove = 14f;
    private const float GapBelow = 20f;
    private const float GapUnder = 6f;
    private const float ScreenMargin = 8f;

    private readonly HashSet<string> _blockers = new();

    private TooltipView _view = null!;

    private UiTooltipTrigger? _hovered;
    private float _hoverSeconds;
    private TooltipContent? _shownContent;
    private ulong _lastTicksUsec;

    /// <summary>The app-lifetime tooltip service registered as an autoload in project.godot.</summary>
    public static TooltipService? From(Node? context) => UiGroups.First<TooltipService>(context, UiGroups.TooltipService);

    /// <summary>The service in the running SceneTree, for callers without a node of their own.</summary>
    public static TooltipService? FromMainLoop() =>
        Engine.GetMainLoop() is SceneTree tree ? From(tree.Root) : null;

    public bool IsVisible => _view != null && GodotObject.IsInstanceValid(_view) && _view.Panel.Visible;
    public bool IsBlocked => _blockers.Count > 0;
    public UiTooltipTrigger? HoveredTrigger => _hovered;
    public TooltipContent? ShownContent => IsVisible ? _shownContent : null;
    public UiPanel? ViewPanel => _view?.Panel;
    public Label? TitleLabel => _view?.Title;
    public Label? BodyLabel => _view?.Body;
    public Label? WarningLabel => _view?.Warning;

    public override void _EnterTree()
    {
        ProcessMode = ProcessModeEnum.Always;
        if (!UiGroups.JoinAsOnly(this, UiGroups.TooltipService))
        {
            return;
        }

        _lastTicksUsec = Time.GetTicksUsec();
        EnsureView();
        Hide();
    }

    /// <summary>Forgets the hovered trigger and every blocker and hides the tooltip.</summary>
    public void ResetState()
    {
        _hovered = null;
        _hoverSeconds = 0f;
        _blockers.Clear();
        SetProcess(true);
        Hide();
    }

    public override void _Process(double delta)
    {
        ulong now = Time.GetTicksUsec();
        float unscaledDt = _lastTicksUsec > 0 ? (float)((now - _lastTicksUsec) / 1_000_000.0) : (float)delta;
        _lastTicksUsec = now;
        Viewport vp = GetViewport();
        Vector2 pointer = vp != null ? vp.GetMousePosition() : Vector2.Zero;
        Tick(Mathf.Clamp(unscaledDt, 0f, 0.25f), pointer);
    }

    public void BeginHover(UiTooltipTrigger trigger)
    {
        if (trigger == null || trigger == _hovered)
        {
            return;
        }

        if (_hovered != null && GodotObject.IsInstanceValid(_hovered) && _hovered.IsTargetActive
            && trigger.Target != null && _hovered.Target != null && trigger.Target.IsAncestorOf(_hovered.Target))
        {
            return;
        }

        _hovered = trigger;
        _hoverSeconds = 0f;
        Hide();
    }

    public void EndHover(UiTooltipTrigger trigger)
    {
        if (trigger == null || trigger != _hovered)
        {
            return;
        }

        _hovered = null;
        _hoverSeconds = 0f;
        Hide();
    }

    public void SetBlocked(string reason, bool blocked)
    {
        if (blocked)
        {
            _blockers.Add(reason);
            _hoverSeconds = 0f;
            Hide();
        }
        else
        {
            _blockers.Remove(reason);
        }
    }

    public bool IsBlockedBy(string reason) => _blockers.Contains(reason);

    public void Tick(float unscaledDeltaTime, Vector2 screenPointer)
    {
        if (_hovered == null || !GodotObject.IsInstanceValid(_hovered) || !_hovered.IsTargetActive)
        {
            _hovered = null;
            Hide();
            return;
        }

        if (IsBlocked)
        {
            _hoverSeconds = 0f;
            Hide();
            return;
        }

        _hoverSeconds += unscaledDeltaTime;
        if (_hoverSeconds < (_hovered.IsQuick ? QuickDelaySeconds : ShowDelaySeconds))
        {
            Hide();
            return;
        }

        TooltipContent? content = _hovered.GetContent();
        if (content == null || content.IsEmpty)
        {
            Hide();
            return;
        }

        Show(content);
        PositionAt(screenPointer);
    }

    /// <summary>
    /// Computes the tooltip's top-left corner in Godot screen/canvas coordinates
    /// (origin at top-left, Y increases downward): right of and above the pointer;
    /// flipped left at the right edge and below at the top edge; clamped 8 units inside the screen.
    /// It is a whole number of units, as between them the box's size rounds up and down while the pointer moves.
    /// </summary>
    public static Vector2 ComputeTopLeft(Vector2 pointer, Vector2 size, Vector2 area)
    {
        float x = pointer.X + GapRight;
        if (x + size.X > area.X - ScreenMargin)
        {
            x = pointer.X - GapRight - size.X;
        }

        float y = pointer.Y - GapAbove - size.Y;
        if (y < ScreenMargin)
        {
            y = pointer.Y + GapBelow;
        }

        x = Mathf.Min(x, area.X - ScreenMargin - size.X);
        x = Mathf.Max(x, ScreenMargin);
        y = Mathf.Min(y, area.Y - ScreenMargin - size.Y);
        y = Mathf.Max(y, ScreenMargin);
        return new Vector2(x, y).Floor();
    }

    private void PositionAt(Vector2 screenPointer)
    {
        Viewport vp = GetViewport();
        Vector2 area = vp != null ? vp.GetVisibleRect().Size : UiKit.ReferenceResolution;
        UiPanel panel = _view.Panel;
        panel.RefitToContent();
        panel.Position = _hovered is { Under: Control above, Target: Control target }
            ? new Vector2(Mathf.Clamp(target.GetGlobalRect().Position.X, ScreenMargin, Mathf.Max(ScreenMargin, area.X - ScreenMargin - panel.Size.X)), above.GetGlobalRect().End.Y + GapUnder).Floor()
            : ComputeTopLeft(screenPointer, panel.Size, area);
    }

    private void Hide()
    {
        if (IsVisible)
        {
            _view.Panel.Visible = false;
        }
    }

    private void Show(TooltipContent content)
    {
        EnsureView();
        UiPanel panel = _view.Panel;
        bool wasVisible = panel.Visible;
        if (!wasVisible)
        {
            panel.Visible = true;
        }

        if (!wasVisible || _shownContent == null || !content.Equals(_shownContent))
        {
            _view.Apply(content);
            _shownContent = content;
            panel.RefitToContent();
        }
    }

    private void EnsureView()
    {
        if (_view != null && GodotObject.IsInstanceValid(_view))
        {
            return;
        }

        _view = UiKit.InstantiateScene<TooltipView>(ScenePath);
        AddChild(_view);
        _view.ConfigureCost();
    }
}
