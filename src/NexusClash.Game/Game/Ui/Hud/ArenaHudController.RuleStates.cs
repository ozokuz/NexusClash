using Godot;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Hud.RuleStates;

namespace NexusClash.Ui.Hud;

/// <summary>Rule states in the HUD, in a panel: what each Faction's own rule has going, with its choices beside it. Its button is marked when there is something new to choose.</summary>
public sealed partial class ArenaHudController
{
    [Export] private RuleStatesView _ruleStates = null!;
    [Export] private RuleChoicesPanel _ruleChoices = null!;

    public RuleStatesView RuleStates => _ruleStates;
    public RuleChoicesPanel RuleChoices => _ruleChoices;

    private Control MinimapPanel => _minimapView.GetParent().GetParent<Control>();

    private void ListenForChoices()
    {
        _ruleStates.ShowChoicesIn(_ruleChoices);
        _ruleStates.ChoiceOffered += () => _panels[HudPanelTable.RuleStates].WantsAttention = true;
        _panels.LayoutChanged += PlaceChoices;
    }

    /// <summary>The choices go with their panel.</summary>
    private void PlaceChoices()
    {
        if (!_ruleChoices.Panel.Visible)
        {
            return;
        }

        if (_panels.IsOpen(HudPanelTable.RuleStates))
        {
            _panels.PlaceBeside(_ruleChoices.Panel, HudPanelTable.RuleStates, isQuestion: true);
        }
        else
        {
            _ruleStates.CloseChoices();
        }
    }
}
