using Godot;
using NexusClash.Ui.Hud.Rivals;

namespace NexusClash.Ui.Hud;

/// <summary>The panel of the Sides in the HUD.</summary>
public sealed partial class ArenaHudController
{
    [Export] private RivalsPanelView _rivals = null!;

    public RivalsPanelView Rivals => _rivals;
}
