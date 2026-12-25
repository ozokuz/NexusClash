using Godot;
using NexusClash.Ui.Hud.RuleStates;

namespace NexusClash.Ui.Hud;

/// <summary>
/// Rule states in the HUD: what each Faction's own rule has going, and its choices. They stand below the Idle finder,
/// or below the Spectator's panel. Where the other Sides' panel would reach the Minimap or the Build bar there, with
/// three or four Sides at a large UI scale, it stands beside the player's own panel, or for a Spectator right of the Minimap.
/// In a match with a Market they stand beside its panel.
/// </summary>
public sealed partial class ArenaHudController
{
    private const float RuleStatesGap = 8f;

    [Export] private RuleStatesView _ruleStates = null!;
    [Export] private Control _ruleStatesRoot = null!;
    [Export] private BoxContainer _ruleStatesSpots = null!;

    private Vector2 _ruleStatesCorner;

    public RuleStatesView RuleStates => _ruleStates;

    private void KeepRuleStatesClear()
    {
        _ruleStatesCorner = new Vector2(_ruleStatesRoot.OffsetLeft, _ruleStatesRoot.OffsetTop);
        foreach (Control panel in new[] { _spectatorPanel.Panel, _ruleStates.OwnPanel, _ruleStates.OthersPanel, _buildBar.Panel, _market.Panel })
        {
            panel.Resized += PlaceRuleStates;
            panel.VisibilityChanged += PlaceRuleStates;
        }

        // The Minimap keeps its place from the bottom of the screen.
        MinimapPanel.ItemRectChanged += PlaceRuleStates;
        PlaceRuleStates();
    }

    private void PlaceRuleStates()
    {
        Control spectator = _spectatorPanel.Panel;
        Vector2 spot = _ruleStatesCorner;
        if (spectator.Visible)
        {
            spot.Y = Mathf.Max(spot.Y, spectator.Position.Y + spectator.Size.Y + RuleStatesGap);
        }

        Control own = _ruleStates.OwnPanel;
        float end = spot.Y + _ruleStates.OthersHeightInOneColumn + (own.Visible ? own.GetCombinedMinimumSize().Y + RuleStatesGap : 0f);
        bool fitsBelow = end + RuleStatesGap <= RoomForRuleStates();
        _ruleStatesSpots.Vertical = fitsBelow;

        // A Spectator has no panel of their own to stand beside, but no Build bar either: right of the Minimap is free.
        bool standsByMinimap = spectator.Visible && !fitsBelow;
        _ruleStates.OthersColumns = standsByMinimap ? 2 : 1;
        if (standsByMinimap)
        {
            spot.X = MinimapPanel.GetGlobalRect().End.X + RuleStatesGap;
        }

        // The Market has the place below the Idle finder in a match that has one.
        if (_market.Panel.Visible)
        {
            spot.X = Mathf.Max(spot.X, _market.Panel.GetGlobalRect().End.X + RuleStatesGap);
        }

        _ruleStatesRoot.Position = spot;
    }

    private Control MinimapPanel => _minimapView.GetParent().GetParent<Control>();

    /// <summary>Where the Minimap or the Build bar begins, whichever is higher.</summary>
    private float RoomForRuleStates()
    {
        float minimap = MinimapPanel.GetGlobalRect().Position.Y;
        return _buildBar.Panel.IsVisibleInTree() ? Mathf.Min(minimap, _buildBar.Panel.GetGlobalRect().Position.Y) : minimap;
    }
}
