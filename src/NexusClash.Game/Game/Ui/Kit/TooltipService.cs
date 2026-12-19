using System.Collections.Generic;
using Godot;

namespace NexusClash.Ui.Kit;

/// <summary>
/// Shows one tooltip at a time for whichever <see cref="UiTooltipTrigger"/> the
/// pointer rests on: after <see cref="ShowDelaySeconds"/> of hovering, next to
/// the cursor, flipped left/below at the screen edges and kept on screen.
/// Hidden while any blocker is set. Uses unscaled time so it also works while paused.
/// The tooltip itself is authored in tooltip.tscn (<see cref="TooltipView"/>). Registered as the
/// <see cref="AutoloadName"/> autoload; reach it with <see cref="From"/>.
/// </summary>
public sealed partial class TooltipService : Node
{
    public const float ShowDelaySeconds = 0.35f;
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
    private const float ScreenMargin = 8f;

    private readonly HashSet<string> blockers = new();

    private TooltipView view = null!;

    private UiTooltipTrigger? hovered;
    private float hoverSeconds;
    private TooltipContent? shownContent;
    private ulong lastTicksUsec;

    /// <summary>The app-lifetime tooltip service registered as an autoload in project.godot.</summary>
    public static TooltipService? From(Node? context) => UiGroups.First<TooltipService>(context, UiGroups.TooltipService);

    /// <summary>The service in the running SceneTree, for callers without a node of their own.</summary>
    public static TooltipService? FromMainLoop() =>
        Engine.GetMainLoop() is SceneTree tree ? From(tree.Root) : null;

    public bool IsVisible => view != null && GodotObject.IsInstanceValid(view) && view.Panel.Visible;
    public bool IsBlocked => blockers.Count > 0;
    public UiTooltipTrigger? HoveredTrigger => hovered;
    public TooltipContent? ShownContent => IsVisible ? shownContent : null;
    public UiPanel? ViewPanel => view?.Panel;
    public Label? TitleLabel => view?.Title;
    public Label? BodyLabel => view?.Body;
    public Label? WarningLabel => view?.Warning;

    public override void _EnterTree()
    {
        ProcessMode = ProcessModeEnum.Always;
        if (!UiGroups.JoinAsOnly(this, UiGroups.TooltipService))
        {
            return;
        }

        lastTicksUsec = Time.GetTicksUsec();
        EnsureView();
        Hide();
    }

    /// <summary>Forgets the hovered trigger and every blocker and hides the tooltip.</summary>
    public void ResetState()
    {
        hovered = null;
        hoverSeconds = 0f;
        blockers.Clear();
        SetProcess(true);
        Hide();
    }

    public override void _Process(double delta)
    {
        ulong now = Time.GetTicksUsec();
        float unscaledDt = lastTicksUsec > 0 ? (float)((now - lastTicksUsec) / 1_000_000.0) : (float)delta;
        lastTicksUsec = now;
        Viewport vp = GetViewport();
        Vector2 pointer = vp != null ? vp.GetMousePosition() : Vector2.Zero;
        Tick(Mathf.Clamp(unscaledDt, 0f, 0.25f), pointer);
    }

    public void BeginHover(UiTooltipTrigger trigger)
    {
        if (trigger == null || trigger == hovered)
        {
            return;
        }

        if (hovered != null && GodotObject.IsInstanceValid(hovered) && hovered.IsTargetActive
            && trigger.Target != null && hovered.Target != null && trigger.Target.IsAncestorOf(hovered.Target))
        {
            return;
        }

        hovered = trigger;
        hoverSeconds = 0f;
        Hide();
    }

    public void EndHover(UiTooltipTrigger trigger)
    {
        if (trigger == null || trigger != hovered)
        {
            return;
        }

        hovered = null;
        hoverSeconds = 0f;
        Hide();
    }

    public void SetBlocked(string reason, bool blocked)
    {
        if (blocked)
        {
            blockers.Add(reason);
            hoverSeconds = 0f;
            Hide();
        }
        else
        {
            blockers.Remove(reason);
        }
    }

    public bool IsBlockedBy(string reason) => blockers.Contains(reason);

    public void Tick(float unscaledDeltaTime, Vector2 screenPointer)
    {
        if (hovered == null || !GodotObject.IsInstanceValid(hovered) || !hovered.IsTargetActive)
        {
            hovered = null;
            Hide();
            return;
        }

        if (IsBlocked)
        {
            hoverSeconds = 0f;
            Hide();
            return;
        }

        hoverSeconds += unscaledDeltaTime;
        if (hoverSeconds < ShowDelaySeconds)
        {
            Hide();
            return;
        }

        TooltipContent? content = hovered.GetContent();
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
        return new Vector2(x, y);
    }

    private void PositionAt(Vector2 screenPointer)
    {
        Viewport vp = GetViewport();
        Vector2 area = vp != null ? vp.GetVisibleRect().Size : UiKit.ReferenceResolution;
        UiPanel panel = view.Panel;
        panel.RefitToContent();
        panel.Position = ComputeTopLeft(screenPointer, panel.Size, area);
    }

    private void Hide()
    {
        if (IsVisible)
        {
            view.Panel.Visible = false;
        }
    }

    private void Show(TooltipContent content)
    {
        EnsureView();
        UiPanel panel = view.Panel;
        bool wasVisible = panel.Visible;
        if (!wasVisible)
        {
            panel.Visible = true;
        }

        if (!wasVisible || shownContent == null || !content.Equals(shownContent))
        {
            view.Apply(content);
            shownContent = content;
            panel.RefitToContent();
        }
    }

    private void EnsureView()
    {
        if (view != null && GodotObject.IsInstanceValid(view))
        {
            return;
        }

        view = UiKit.InstantiateScene<TooltipView>(ScenePath);
        AddChild(view);
        view.ConfigureCost();
    }
}
