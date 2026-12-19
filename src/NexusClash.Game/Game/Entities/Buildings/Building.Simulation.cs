using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using SimulationMatch = NexusClash.Simulation.Matches.Match;

namespace NexusClash.Entities.Buildings;

public sealed partial class Building
{
    /// <summary>
    /// Makes this node the view of building <paramref name="id"/> of <paramref name="match"/>: its
    /// entity id becomes the match's and the match, not the node, puts its footprint in the navmesh.
    /// </summary>
    internal void Bind(SimulationMatch match, EntityId id)
    {
        _simulation = match;
        SetId(id);
        if (_navObstacle != null && GodotObject.IsInstanceValid(_navObstacle))
        {
            _navObstacle.BlocksNavigation = false;
        }

        if (match.TryGetBuilding(id, out BuildingState state))
        {
            SyncView(state, raiseEvents: false);
        }
    }

    /// <summary>
    /// Draws <paramref name="state"/>: HP, construction and Deconstruct. With
    /// <paramref name="raiseEvents"/> a finished construction plays out (sight, cue, event) and a
    /// building the match removed leaves the scene.
    /// </summary>
    internal void SyncView(BuildingState state, bool raiseEvents = true)
    {
        bool wasUnderConstruction = _isUnderConstruction;
        bool wasDeconstructing = _isDeconstructing;
        _isUnderConstruction = state.IsUnderConstruction;
        _constructionDuration = state.ConstructionDuration;
        _constructionElapsed = state.ConstructionElapsed;
        _isDeconstructing = state.IsDeconstructing;
        _deconstructDuration = state.DeconstructDuration;
        _deconstructElapsed = state.DeconstructElapsed;
        _underAttackRemaining = state.UnderAttackRemaining;
        if (state.IsRemoved)
        {
            if (raiseEvents && IsAlive)
            {
                LeaveMatch();
            }

            return;
        }

        if (state.IsDestroyed)
        {
            if (IsAlive)
            {
                ApplyDamage(0, CurrentHp);
            }

            return;
        }

        SyncHp(state.Hp, state.MaxHp);
        _turretBehavior?.SyncView();
        if (wasUnderConstruction && !_isUnderConstruction)
        {
            if (raiseEvents)
            {
                OnConstructionCompleted();
            }
            else
            {
                SetSightRange(_operationalSightRange);
                ApplyVisualState();
            }
        }
        else if (wasUnderConstruction != _isUnderConstruction || wasDeconstructing != _isDeconstructing)
        {
            SetSightRange(_isUnderConstruction ? ConstructionSiteSightRange() : _operationalSightRange);
            ApplyVisualState();
        }

        if (_isUnderConstruction)
        {
            UpdateConstructionVisualProgress();
        }
    }

    /// <summary>Redraws this node after the match was restored to a keyframe: sight, visuals and progress included.</summary>
    internal void RedrawAfterRestore(BuildingState state)
    {
        _destructionNotified = false;
        // Flip the drawn flag so the sync below always redraws sight and visuals for the restored state.
        _isUnderConstruction = !state.IsUnderConstruction;
        SyncView(state, raiseEvents: false);
        ApplyVisualState();
        if (_isUnderConstruction)
        {
            UpdateConstructionVisualProgress();
        }
    }

    /// <summary>The match no longer holds this building: it dies here when destroyed, else leaves the match.</summary>
    internal void SyncGone(bool destroyed)
    {
        if (!IsAlive)
        {
            return;
        }

        if (destroyed)
        {
            ShowDestroyed();
        }
        else
        {
            LeaveMatch();
        }
    }

    /// <summary>The match this view draws a building of; null while unbound.</summary>
    public SimulationMatch? Simulation => _simulation;

    /// <summary>
    /// The building in the match, for staging, tests and the match controller's own drawing only:
    /// everything that shows or decides something about the building reads <see cref="Shown"/>.
    /// </summary>
    internal BuildingState? BoundState =>
        _simulation != null && _simulation.TryGetBuilding(Id, out BuildingState state) ? state : null;

    /// <summary>
    /// This building as the local viewer's <see cref="MatchController.LastView"/> shows it: on a
    /// Host, a Guest and in a Replay alike. Null with no view yet, outside a match, or when the view
    /// does not hold it; its <see cref="BuildingView.Detail"/> is null for another Team's building.
    /// </summary>
    public BuildingView? Shown =>
        !Id.IsNone && MatchController.FindFor(this)?.LastView is MatchView view && view.TryGetBuilding(Id, out BuildingView shown) ? shown : null;

    /// <summary>What only the building's Team knows of it (builders, production, Turret), as <see cref="Shown"/> holds it.</summary>
    public BuildingDetail? ShownDetail => Shown?.Detail;

    private float ConstructionSiteSightRange()
    {
        MatchConfig? config = MatchController.FindFor(this)?.Config;
        return config != null ? config.ConstructionSiteSightRange : MatchConfigSnapshot.GetDefault().ConstructionSiteSightRange;
    }
}
