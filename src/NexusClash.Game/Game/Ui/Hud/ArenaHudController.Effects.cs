using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Player;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation;
using NexusClash.Ui.Hud.Effects;

namespace NexusClash.Ui.Hud;

/// <summary>The list of what affects the player's buildings in the HUD: below the top strip, or the nearest place clear of the open panels and the bars. A click on an effect looks at its building and selects that.</summary>
public sealed partial class ArenaHudController
{
    [Export] private EffectsListView _effects = null!;

    private Vector2 _effectsCorner;

    public EffectsListView Effects => _effects;

    private void MakeRoomForEffects()
    {
        _deals.BackMarket.IsListedElsewhere = _effects.Lists;
        _effects.LookAsked += LookAtEffect;
        _effectsCorner = new Vector2(_effects.Panel.OffsetLeft, _effects.Panel.OffsetTop);
        _effects.Panel.MinimumSizeChanged += PlaceEffects;
        _panels.LayoutChanged += PlaceEffects;
        PlaceEffects();
    }

    private void PlaceEffects() => MoveTo(_effects.Panel, _panels.RoomFor(new Rect2(_effectsCorner, _effects.Panel.GetCombinedMinimumSize())).Position);

    private void LookAtEffect(Vector3 place, EntityId building)
    {
        if (GetViewport()?.GetCamera3D() is RtsCameraController camera)
        {
            camera.CenterOn(place);
        }

        if (_boundInput != null && _boundMatch?.TryGetBuilding(building, out Building? node) == true)
        {
            _boundInput.Selection.SelectSingleBuilding(node);
        }
    }

    /// <summary>Where what hangs in the middle has to begin to leave the list free; 0 while there is none.</summary>
    private float BelowEffects() => _effects.Panel.Visible ? _effects.Panel.GetGlobalRect().End.Y + PanelGap : 0f;
}
