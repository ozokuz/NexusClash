using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Views;

/// <summary>Which tick events a viewer learns of, and how much of each.</summary>
public static partial class Observer
{
    /// <summary>
    /// The events of a tick <paramref name="after"/>'s viewer may know, judged by what it saw during
    /// the tick: an entity counts as seen when it was in <paramref name="before"/> (the view taken
    /// before the tick) or is in <paramref name="after"/> (the view taken after). A shot from an
    /// unseen shooter at a seen target becomes an <see cref="UnseenShot"/>, which keeps only its
    /// target end and the target's Side; a destroyed entity plays only when it was seen, so
    /// leaving sight never looks like a destruction. Combat stops, HQ alerts and produced Units are only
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
            return Filter(events, Viewer.Spectator, before, match.ViewEpoch, static _ => true, static _ => true, static _ => true, static _ => null);
        }

        using FogOfWar.StillScope still = match.Fog.WhileNothingMoves();
        return Filter(
            events,
            viewer,
            before,
            match.ViewEpoch,
            id => match.TryGetUnit(id, out UnitState unit) ? match.KnowsWhere(side, unit) : match.Fog.IsVisibleTo(side, id),
            at => match.Fog.IsVisible(side, at),
            owner => match.AreAllies(owner, side),
            id => SideIn(match, id) ?? (before != null && before.Epoch == match.ViewEpoch ? SideIn(before, id) : null));
    }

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

        return match.TryGetBuilding(id, out BuildingState building) ? building.Side : match.Fleet?.Find(id)?.Side;
    }

    private static List<TickEvent> Filter(
        IEnumerable<TickEvent> events,
        Viewer viewer,
        MatchView? before,
        int epoch,
        System.Func<EntityId, bool> seesNow,
        System.Func<Vector3, bool> seesPlace,
        System.Func<SideId, bool> isTeam,
        System.Func<EntityId, SideId?> sideOf)
    {
        System.ArgumentNullException.ThrowIfNull(events);
        List<TickEvent> visible = new();
        if (viewer.IsSpectator)
        {
            visible.AddRange(events);
            return visible;
        }

        bool Saw(EntityId id) => !id.IsNone && (seesNow(id) || (before != null && before.Epoch == epoch && before.Sees(id)));
        foreach (TickEvent tickEvent in events)
        {
            switch (tickEvent)
            {
                case ShotFired shot:
                    if (Saw(shot.Shooter))
                    {
                        visible.Add(Saw(shot.Target) ? shot : IntoTheFog(shot));
                    }
                    else if (Saw(shot.Target) && sideOf(shot.Target) is SideId targetSide)
                    {
                        visible.Add(new UnseenShot(shot.Tick, targetSide, shot.TargetPoint, shot.Target, shot.Result, shot.BlastRadius));
                    }

                    break;
                case EntityDamaged damaged:
                    if (Saw(damaged.Target))
                    {
                        visible.Add(damaged.Source.IsNone || Saw(damaged.Source) ? damaged : damaged with { Source = EntityId.None });
                    }

                    break;
                case EntityDestroyed destroyed:
                    // Its own Team's Units die inside buildings too, where no view lists them.
                    if (Saw(destroyed.Entity) || isTeam(destroyed.Side))
                    {
                        visible.Add(destroyed);
                    }

                    break;
                case CombatStopped or HqDamaged or UnitProduced or TierTakenOver or BellRung or StormPassed:
                    if (isTeam(tickEvent.Side))
                    {
                        visible.Add(tickEvent);
                    }

                    break;
                case GoodsStolen or BatchSpoiled:
                    // A Stockpile is private, so not even an ally hears of it.
                    if (tickEvent.Side == viewer.Side)
                    {
                        visible.Add(tickEvent);
                    }

                    break;
                case BuildingExploded exploded:
                    if (isTeam(exploded.Side) || Saw(exploded.Building))
                    {
                        visible.Add(exploded);
                    }

                    break;
                case AccumulatorBurst or BuildingBurned:
                    if (isTeam(tickEvent.Side) || Saw(tickEvent is BuildingBurned burned ? burned.Building : ((AccumulatorBurst)tickEvent).Building))
                    {
                        visible.Add(tickEvent);
                    }

                    break;
                case LightningStruck strike:
                    if ((strike.Side != SideId.Neutral && isTeam(strike.Side)) || Saw(strike.Target) || seesPlace(strike.Position))
                    {
                        visible.Add(strike);
                    }

                    break;
                case AbilityBlast blast:
                    if ((blast.IsKnownToTeam && isTeam(blast.Side)) || seesPlace(blast.Position))
                    {
                        visible.Add(isTeam(blast.Side) || Saw(blast.Caster) ? blast : blast with { Caster = EntityId.None, From = blast.Position });
                    }

                    break;
                case ConstructionFinished finished:
                    if (isTeam(finished.Side) || Saw(finished.Building))
                    {
                        visible.Add(finished);
                    }

                    break;
                case AbilityCast cast:
                    if (isTeam(cast.Side) || (!cast.IsSecret && Saw(cast.Caster)))
                    {
                        // Where it was cast shows only with what it was cast on.
                        visible.Add(isTeam(cast.Side) || cast.Target.IsNone || Saw(cast.Target)
                            ? cast
                            : cast with { Target = EntityId.None, Point = cast.Position });
                    }

                    break;
                default:
                    // Defeats, the bells of an upgrade and the match's end are public.
                    visible.Add(tickEvent);
                    break;
            }
        }

        return visible;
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
}
