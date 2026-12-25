using Godot;
using NexusClash.Ui.Hud.TopStrip;

namespace NexusClash.Ui.Hud;

/// <summary>The notice that Goods were stolen from the player.</summary>
public sealed partial class ArenaHudController
{
    [Export] private TheftNotice _theftNotice = null!;

    public TheftNotice TheftNotice => _theftNotice;
}
