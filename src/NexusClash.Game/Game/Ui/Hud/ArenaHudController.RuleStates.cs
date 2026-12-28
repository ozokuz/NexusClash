using Godot;
using NexusClash.Ui.Hud.RuleStates;
using NexusClash.Ui.Hud.TopStrip;

namespace NexusClash.Ui.Hud;

/// <summary>
/// Rule states in the HUD: what each Faction's own rule has going, and its choices. They stand below the Idle finder and the power,
/// or below the Spectator's panel. Where the other Sides' panel would reach the Minimap or the Build bar there, with
/// three or four Sides at a large UI scale, it stands beside the player's own panel, or for a Spectator right of the Minimap.
/// They stand below the panels that are open there.
/// </summary>
public sealed partial class ArenaHudController
{
    private const float RuleStatesGap = 8f;

    [Export] private RuleStatesView _ruleStates = null!;
    [Export] private Control _ruleStatesRoot = null!;
    [Export] private BoxContainer _ruleStatesSpots = null!;

    /// <summary>The Side's power, below the Idle finder in a Match mode that has any.</summary>
    [Export] private PowerPanel _power = null!;

    private Vector2 _ruleStatesCorner;

    /// <summary>How much lower than without the open panels they stand.</summary>
    private float _ruleStatesDrop;

    public RuleStatesView RuleStates => _ruleStates;
    public PowerPanel Power => _power;

    private void KeepRuleStatesClear()
    {
        _ruleStatesCorner = new Vector2(_ruleStatesRoot.OffsetLeft, _ruleStatesRoot.OffsetTop);
        foreach (Control panel in new[] { _spectatorPanel.Panel, _ruleStates.OwnPanel, _ruleStates.OthersPanel, _buildBar.Panel, _power })
        {
            panel.Resized += PlaceRuleStates;
            panel.VisibilityChanged += PlaceRuleStates;
        }

        // The Minimap keeps its place from the bottom of the screen.
        MinimapPanel.ItemRectChanged += PlaceRuleStates;
        _panels.LayoutChanged += PlaceRuleStates;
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

        if (_power.Visible)
        {
            spot.Y = Mathf.Max(spot.Y, _power.Position.Y + _power.Size.Y + RuleStatesGap);
        }

        float free = spot.Y;
        spot = _panels.Below(new Rect2(spot, _ruleStatesRoot.GetCombinedMinimumSize())).Position;
        _ruleStatesDrop = spot.Y - free;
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
