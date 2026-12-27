using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Views;

/// <summary>Whose eyes the tick events are filtered with: those of a view, or those of a <see cref="Viewer"/> of the match itself.</summary>
public static partial class Observer
{
    /// <summary>
    /// The events of a tick <paramref name="after"/>'s viewer may know, judged by what it saw during
    /// the tick: an entity counts as seen when it was in <paramref name="before"/> (the view taken
    /// before the tick) or is in <paramref name="after"/> (the view taken after). A shot from an
    /// unseen shooter at a seen target becomes an <see cref="UnseenShot"/>, which keeps only its
    /// target end and the target's Side; a destroyed entity plays only when it was seen, so
    /// leaving sight never looks like a destruction. Combat stops, HQ alerts, batteries, produced Units and cards that begin to work are only
    /// for the owner's Team, and stolen Goods and spoiled batches for the Side that lost them alone; a finished building also for whoever sees it. A view can't tell which ground is seen,
    /// so an ability's blast shows only to its own Team here.
    /// </summary>
    public static IReadOnlyList<TickEvent> FilterEvents(IEnumerable<TickEvent> events, MatchView? before, MatchView after)
    {
        System.ArgumentNullException.ThrowIfNull(after);
        SideId? viewer = after.Viewer.Side;
        TeamId? team = viewer is SideId side ? TeamSeenWith(after, side) : null;
        return Filter(
            events,
            after.Viewer,
            before,
            after.Epoch,
            after.Sees,
            _ => after.Fog == null,
            news => after.Fog == null || HasBuildingAt(after, news.Position) || (before != null && before.Epoch == after.Epoch && HasBuildingAt(before, news.Position))
                || (news is TierUpgradeBegan or TierReached && after.SideOf(news.Side)?.Tier is { Colony: null }),
            at => after.Glades?.All.Any(glade => glade.Position == at && glade.Content != null) == true,
            owner => after.SideOf(owner)?.Team == team,
            id => SideIn(after, id) ?? (before != null && before.Epoch == after.Epoch ? SideIn(before, id) : null));
    }

    /// <summary>
    /// As <see cref="FilterEvents(IEnumerable{TickEvent}, MatchView?, MatchView)"/>, judging what
    /// <paramref name="viewer"/> sees now straight from <paramref name="match"/>'s fog: for events
    /// played inside a tick, before its view is taken.
    /// </summary>
    public static IReadOnlyList<TickEvent> FilterEvents(IEnumerable<TickEvent> events, MatchView? before, Match match, Viewer viewer)
    {
        System.ArgumentNullException.ThrowIfNull(match);
        System.ArgumentNullException.ThrowIfNull(viewer);
        if (SightOf(match, viewer) is not SideId side)
        {
            return Filter(events, Viewer.Spectator, before, match.ViewEpoch, static _ => true, static _ => true, static _ => true, static _ => true, static _ => true, static _ => null);
        }

        using FogOfWar.StillScope still = match.Fog.WhileNothingMoves();
        return Filter(
            events,
            viewer,
            before,
            match.ViewEpoch,
            id => match.TryGetUnit(id, out UnitState unit) ? match.KnowsWhere(side, unit) : match.Fog.IsVisibleTo(side, id),
            at => match.Fog.IsVisible(side, at),
            news => KnowsPlaceOf(match, side, news),
            at => match.Glades.Any(glade => glade.Position == at && match.KnowsContent(side, glade)),
            owner => match.AreAllies(owner, side),
            id => SideIn(match, id) ?? (before != null && before.Epoch == match.ViewEpoch ? SideIn(before, id) : null));
    }

    /// <summary>
    /// True when <paramref name="viewer"/>'s Team sees where <paramref name="news"/> comes from or knows a building there. Everybody hears what a Side does about all the others, but that
    /// gives away no HQ or Market Post nobody has found. Where a main HQ closes for its next Tier is told to all; where a colony does is not.
    /// </summary>
    private static bool KnowsPlaceOf(Match match, SideId viewer, TickEvent news)
    {
        EntityId hq = news switch { TierUpgradeBegan began => began.Hq, TierReached reached => reached.Hq, _ => EntityId.None };
        if ((!hq.IsNone && match.ColonyOf(news.Side)?.Growth.Hq != hq) || match.Fog.IsVisible(viewer, news.Position))
        {
            return true;
        }

        TeamFog team = match.Fog.TeamOf(viewer);
        foreach (EntityId known in team.DiscoveredBuildings)
        {
            if (team.TryGetRememberedBuilding(known, out RememberedBuilding building) && building.Position == news.Position)
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasBuildingAt(MatchView view, Vector3 place)
    {
        foreach (BuildingView building in view.Buildings)
        {
            if (building.Position == place)
            {
                return true;
            }
        }

        return false;
    }

    private static TickEvent WithoutPlace(TickEvent news) => news switch
    {
        TierUpgradeBegan began => began with { Position = default, Hq = EntityId.None },
        TierReached reached => reached with { Position = default, Hq = EntityId.None },
        _ => news with { Position = default },
    };

    /// <summary>The Team <paramref name="seat"/> sees with in <paramref name="view"/>: the one it still controls a Side of, else its own.</summary>
    private static TeamId? TeamSeenWith(MatchView view, SideId seat) =>
        view.SideOf(view.Controlled.Count > 0 ? view.Controlled[0] : seat)?.Team;

    private static SideId? SideIn(MatchView view, EntityId id)
    {
        if (view.TryGetUnit(id, out UnitView unit))
        {
            return unit.Side;
        }

        return view.TryGetBuilding(id, out BuildingView building) ? building.Side : view.TryGetCart(id, out CartView cart) ? cart.Side : null;
    }

    private static SideId? SideIn(Match match, EntityId id)
    {
        if (match.TryGetUnit(id, out UnitState unit))
        {
            return unit.Side;
        }

        return match.TryGetBuilding(id, out BuildingState building) ? building.Side : match.Fleet?.Find(id)?.Side ?? match.FlyingBalloon(id)?.Side;
    }

    /// <summary>
    /// A seen shooter's shot at something the viewer doesn't see: no target, and only a flash this
    /// long from the muzzle the way it fired, so neither the id nor the distance leaks.
    /// </summary>
    private static ShotFired IntoTheFog(ShotFired shot)
    {
        Vector3 flat = new(shot.TargetPoint.X - shot.Position.X, 0f, shot.TargetPoint.Z - shot.Position.Z);
        float length = SimMath.Length(flat);
        Vector3 end = length > 1e-4f ? shot.Position + (flat / length * ShotIntoFogLength) : shot.Position;
        return shot with { Target = EntityId.None, TargetPoint = end, Result = ShotResult.Hit, BlastRadius = 0f };
    }

    private static DefinitionId? DefinitionOf(Match match, EntityId id)
    {
        if (match.TryGetUnit(id, out UnitState unit))
        {
            return unit.Definition;
        }

        return match.TryGetBuilding(id, out BuildingState building) ? building.Definition : null;
    }
}
