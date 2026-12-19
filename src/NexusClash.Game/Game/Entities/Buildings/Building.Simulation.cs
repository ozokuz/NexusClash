using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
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
            ApplyDamage(0, CurrentHp);
        }
        else
        {
            LeaveMatch();
        }
    }

    /// <summary>The match this view draws a building of; null while unbound.</summary>
    public SimulationMatch? Simulation => _simulation;

    /// <summary>The building this view draws; null while unbound or once it left the match.</summary>
    internal BuildingState? BoundState =>
        _simulation != null && _simulation.TryGetBuilding(Id, out BuildingState state) ? state : null;

    private float ConstructionSiteSightRange()
    {
        MatchConfig? config = MatchController.FindFor(this)?.Config;
        return config != null ? config.ConstructionSiteSightRange : MatchConfigSnapshot.GetDefault().ConstructionSiteSightRange;
    }

    /// <summary>
    /// Runs this building alone in the match for the whole ticks nearest <paramref name="seconds"/>
    /// (at least one), stopping early when its construction finishes: Deconstruct, construction and
    /// recovery, then redraws. Tests isolate one building with it; a match ticks every building in its tick.
    /// </summary>
    public void RunSimulationSeconds(float seconds, MatchController match)
    {
        if (_simulation == null || _isRemoteView || !IsAlive || seconds <= 0f)
        {
            return;
        }

        int ticks = Mathf.Max(1, Mathf.RoundToInt(seconds / TickRate.TickSeconds));
        for (int i = 0; i < ticks && IsAlive; i++)
        {
            bool wasUnderConstruction = _isUnderConstruction;
            _simulation.TickBuilding(Id, match.HasMatchEnded);
            if (BoundState is not BuildingState state)
            {
                break;
            }

            SyncView(state);
            if (wasUnderConstruction && !_isUnderConstruction)
            {
                break;
            }
        }

        match.ApplyBuildingRemovalsOutsideTick();
    }
}
