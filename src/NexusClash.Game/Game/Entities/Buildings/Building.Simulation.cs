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
    /// It draws the building from the local viewer's next <see cref="MatchView"/>.
    /// </summary>
    internal void Bind(SimulationMatch match, EntityId id)
    {
        _simulation = match;
        SetId(id);
    }

    /// <summary>The view no longer shows this building: it dies here when destroyed, else leaves the match.</summary>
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

    private float ConstructionSiteSightRange() => ConfigOrThrow.ConstructionSiteSightRange;
}
