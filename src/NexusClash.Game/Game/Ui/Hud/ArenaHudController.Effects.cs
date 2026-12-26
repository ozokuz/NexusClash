using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Player;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation;
using NexusClash.Ui.Hud.Effects;

namespace NexusClash.Ui.Hud;

/// <summary>The list of what affects the player's buildings in the HUD: right below the deals panel, or in its place. A click on an effect looks at its building and selects that.</summary>
public sealed partial class ArenaHudController
{
    private const float EffectsGap = 4f;

    [Export] private EffectsListView _effects = null!;

    public EffectsListView Effects => _effects;

    private void MakeRoomForEffects()
    {
        _deals.BackMarket.IsListedElsewhere = _effects.Lists;
        _effects.LookAsked += LookAtEffect;
        _deals.Panel.ItemRectChanged += PlaceEffects;
        _deals.Panel.VisibilityChanged += PlaceEffects;
        PlaceEffects();
    }

    private void PlaceEffects()
    {
        Rect2 deals = _deals.Panel.GetGlobalRect();
        MoveTo(_effects.Panel, new Vector2(deals.Position.X, _deals.Panel.Visible ? deals.End.Y + EffectsGap : deals.Position.Y));
    }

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

    /// <summary>What the deals panel and the list below it take of the screen together; null while neither shows.</summary>
    private Rect2? DealsArea()
    {
        Rect2? area = _deals.Panel.Visible ? _deals.Panel.GetGlobalRect() : null;
        return !_effects.Panel.Visible ? area : area?.Merge(_effects.Panel.GetGlobalRect()) ?? _effects.Panel.GetGlobalRect();
    }
}
