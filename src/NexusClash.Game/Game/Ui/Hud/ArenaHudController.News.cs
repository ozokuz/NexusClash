using Godot;
using NexusClash.Ui.Hud.TopStrip;

namespace NexusClash.Ui.Hud;

/// <summary>The notice with news of Tiers, Storms, people and deals.</summary>
public sealed partial class ArenaHudController
{
    [Export] private NewsNotice _newsNotice = null!;

    public NewsNotice NewsNotice => _newsNotice;
}
