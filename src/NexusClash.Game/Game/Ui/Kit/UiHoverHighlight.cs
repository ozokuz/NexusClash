using Godot;

namespace NexusClash.Ui.Kit;

/// <summary>
/// Switches a Control between two theme variations while the pointer is over it,
/// e.g. the faint wash behind the entries of the Stockpile bar.
/// </summary>
public sealed class UiHoverHighlight
{
    private readonly Control _owner;

    public string Normal { get; }
    public string Hover { get; }

    public UiHoverHighlight(Control target, string normalVariation, string hoverVariation)
    {
        _owner = target;
        Normal = normalVariation;
        Hover = hoverVariation;
        _owner.ThemeTypeVariation = Normal;
        _owner.MouseEntered += () => _owner.ThemeTypeVariation = Hover;
        _owner.MouseExited += () => _owner.ThemeTypeVariation = Normal;
        _owner.TreeExiting += () => _owner.ThemeTypeVariation = Normal;
    }
}
