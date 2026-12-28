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
    private Control? _target;
    private Func<TooltipContent>? _provider;

    public Control? Target => _target;

    /// <summary>Whether it comes almost at once, as for a button that has only a picture.</summary>
    public bool IsQuick { get; set; }

    /// <summary>What the tooltip stands right below, level with its target; null for one at the pointer.</summary>
    public Control? Under { get; set; }

    public bool IsTargetActive => _target != null && GodotObject.IsInstanceValid(_target) && _target.IsVisibleInTree();

    public void AttachTo(Control control)
    {
        if (_target == control)
        {
            return;
        }

        _target = control;
        if (_target != null)
        {
            _target.MouseEntered += HandlePointerEnter;
            _target.MouseExited += HandlePointerExit;
            _target.VisibilityChanged += HandleVisibilityChanged;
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
        _provider = () => content;
    }

    public void SetProvider(Func<TooltipContent> contentProvider)
    {
        _provider = contentProvider;
    }

    public TooltipContent? GetContent() => _provider?.Invoke();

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
        if (_target != null && !_target.IsVisibleInTree() && TooltipService.From(this) is TooltipService service)
        {
            service.EndHover(this);
        }
    }
}
