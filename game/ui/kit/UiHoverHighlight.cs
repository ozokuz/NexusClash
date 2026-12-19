using Godot;

namespace NexusClash.Ui.Kit;

/// <summary>
/// Switches a Control between two theme variations while the pointer is over it,
/// e.g. the faint wash behind the entries of the Stockpile bar.
/// </summary>
public sealed class UiHoverHighlight
{
    private readonly Control owner;

    public string Normal { get; }
    public string Hover { get; }

    public UiHoverHighlight(Control target, string normalVariation, string hoverVariation)
    {
        owner = target;
        Normal = normalVariation;
        Hover = hoverVariation;
        owner.ThemeTypeVariation = Normal;
        owner.MouseEntered += () => owner.ThemeTypeVariation = Hover;
        owner.MouseExited += () => owner.ThemeTypeVariation = Normal;
        owner.TreeExiting += () => owner.ThemeTypeVariation = Normal;
    }
}
