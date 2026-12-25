using Godot;
using NexusClash.Ui.Hud.RuleStates;

namespace NexusClash.Ui.Hud;

/// <summary>Rule states in the HUD: what each Faction's own rule has going, and its choices. They stand below the Idle finder, or below the Spectator's panel.</summary>
public sealed partial class ArenaHudController
{
    private const float RuleStatesGap = 8f;

    [Export] private RuleStatesView _ruleStates = null!;
    [Export] private Control _ruleStatesRoot = null!;

    private float _ruleStatesTop;

    public RuleStatesView RuleStates => _ruleStates;

    private void KeepRuleStatesClear()
    {
        _ruleStatesTop = _ruleStatesRoot.OffsetTop;
        _spectatorPanel.Panel.Resized += PlaceRuleStates;
        _spectatorPanel.Panel.VisibilityChanged += PlaceRuleStates;
    }

    private void PlaceRuleStates()
    {
        Control panel = _spectatorPanel.Panel;
        float top = panel.Visible ? Mathf.Max(_ruleStatesTop, panel.Position.Y + panel.Size.Y + RuleStatesGap) : _ruleStatesTop;
        _ruleStatesRoot.Position = new Vector2(_ruleStatesRoot.Position.X, top);
    }
}
