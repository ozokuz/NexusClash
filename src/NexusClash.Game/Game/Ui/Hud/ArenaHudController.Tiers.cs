using Godot;
using NexusClash.Ui.Hud.TopStrip;

namespace NexusClash.Ui.Hud;

/// <summary>The notice that an HQ grows to its next Tier.</summary>
public sealed partial class ArenaHudController
{
    [Export] private TierNotice _tierNotice = null!;

    public TierNotice TierNotice => _tierNotice;
}
