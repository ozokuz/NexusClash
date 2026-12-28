using Godot;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Hud.RuleStates;

namespace NexusClash.Ui.Hud;

/// <summary>Rule states in the HUD, in a panel: what each Faction's own rule has going, and its choices. Its button is marked when there is something new to choose.</summary>
public sealed partial class ArenaHudController
{
    [Export] private RuleStatesView _ruleStates = null!;

    public RuleStatesView RuleStates => _ruleStates;

    private Control MinimapPanel => _minimapView.GetParent().GetParent<Control>();

    private void ListenForChoices() => _ruleStates.ChoiceOffered += () => _panels[HudPanelTable.RuleStates].WantsAttention = true;
}
