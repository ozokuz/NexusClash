using System;
using Godot;

namespace NexusClash.Ui.Kit;

/// <summary>
/// Attached as a child Node to any Control to give it a hover tooltip.
/// Prefer <see cref="UiKit.AddTooltip(Control, TooltipContent)"/>.
/// Ported 1:1 from Unity's UiTooltipTrigger.
/// </summary>
public sealed partial class UiTooltipTrigger : Node
{
    private Control? target;
    private Func<TooltipContent>? provider;

    public Control? Target => target;
    public bool IsTargetActive => target != null && GodotObject.IsInstanceValid(target) && target.IsVisibleInTree();

    public void AttachTo(Control control)
    {
        if (target == control)
        {
            return;
        }

        target = control;
        if (target != null)
        {
            target.MouseEntered += HandlePointerEnter;
            target.MouseExited += HandlePointerExit;
            target.VisibilityChanged += HandleVisibilityChanged;
        }
    }

    public override void _ExitTree()
    {
        if (TooltipService.From(this) is TooltipService service)
        {
            service.EndHover(this);
        }
    }

    public void SetContent(TooltipContent content)
    {
        provider = () => content;
    }

    public void SetProvider(Func<TooltipContent> contentProvider)
    {
        provider = contentProvider;
    }

    public TooltipContent? GetContent() => provider?.Invoke();

    public void OnPointerEnter() => HandlePointerEnter();
    public void OnPointerExit() => HandlePointerExit();

    private void HandlePointerEnter()
    {
        TooltipService.From(this)?.BeginHover(this);
    }

    private void HandlePointerExit()
    {
        if (TooltipService.From(this) is TooltipService service)
        {
            service.EndHover(this);
        }
    }

    private void HandleVisibilityChanged()
    {
        if (target != null && !target.IsVisibleInTree() && TooltipService.From(this) is TooltipService service)
        {
            service.EndHover(this);
        }
    }
}
