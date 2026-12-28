using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Player;
using NexusClash.Simulation.Matches;
using NexusClash.Ui.Hud.Effects;

namespace NexusClash.Ui.Hud;

/// <summary>What affects the player's buildings, in a panel of the HUD. A click on an effect looks at its building and selects that.</summary>
public sealed partial class ArenaHudController
{
    [Export] private EffectsListView _effects = null!;

    public EffectsListView Effects => _effects;

    private void ListenForEffects()
    {
        _deals.BackMarket.IsListedElsewhere = _effects.Lists;
        _effects.LookAsked += LookAtBuilding;
    }

    private void LookAtBuilding(Vector3 place, EntityId building)
    {
        LookAt(place);
        if (_boundInput != null && _boundMatch?.TryGetBuilding(building, out Building? node) == true)
        {
            _boundInput.Selection.SelectSingleBuilding(node);
        }
    }
}
