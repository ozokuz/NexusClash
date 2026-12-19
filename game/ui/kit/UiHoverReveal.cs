using Godot;

namespace NexusClash.Ui.Kit;

/// <summary>
/// Shows Target while the pointer is over Owner (when Enabled is true),
/// e.g. the remove overlay on a queue slot.
/// </summary>
public sealed class UiHoverReveal
{
    private readonly Control owner;
    public Control Target { get; set; }
    public bool Enabled { get; set; }

    public UiHoverReveal(Control ownerControl, Control targetControl)
    {
        owner = ownerControl;
        Target = targetControl;
        owner.MouseEntered += () => SetShown(Enabled);
        owner.MouseExited += () => SetShown(false);
    }

    public void SetEnabled(bool enabled)
    {
        Enabled = enabled;
        if (!enabled)
        {
            SetShown(false);
        }
    }

    private void SetShown(bool shown)
    {
        if (Target != null && GodotObject.IsInstanceValid(Target) && Target.Visible != shown)
        {
            Target.Visible = shown;
        }
    }
}
