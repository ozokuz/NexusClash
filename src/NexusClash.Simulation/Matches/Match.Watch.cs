using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>Watchtowers (<see cref="WatchRecord"/>): how far they see, when they warn, and their lamps.</summary>
public sealed partial class Match
{
    /// <summary>How often a watch looks for enemies, in ticks.</summary>
    private const int LookTicks = 5;

    /// <summary>What the Storm of now leaves of how far a watch without a lit lamp sees, in percent.</summary>
    private int WatchPercentNow => _weather?.Phase == WeatherPhase.Storm ? WatchPercentOf(StormNow) : 100;

    /// <summary>What the Storm of now leaves of how far everybody sees, in percent.</summary>
    internal int SightPercentNow => _weather?.Phase == WeatherPhase.Storm ? SightPercentOf(StormNow) : 100;

    /// <summary>What <paramref name="storm"/> leaves of how far everybody sees: what its thickest Hazard does.</summary>
    public static int SightPercentOf(StormRecord storm)
    {
        System.ArgumentNullException.ThrowIfNull(storm);
        int percent = 100;
        foreach (HazardRecord hazard in storm.Hazards)
        {
            percent = SimMath.Min(percent, hazard.SightPercent);
        }

        return percent;
    }

    /// <summary>What <paramref name="storm"/> leaves of how far a watch without a lit lamp sees: what its thickest Hazard does.</summary>
    public static int WatchPercentOf(StormRecord storm)
    {
        int percent = 100;
        foreach (HazardRecord hazard in storm.Hazards)
        {
            percent = SimMath.Min(percent, hazard.WatchPercent);
        }

        return percent;
    }

    /// <summary>How far somebody on watch in <paramref name="building"/> sees; null when nobody is, or it is no place for that.</summary>
    internal float? WatchRangeOf(BuildingState building) => Definitions.GetBuilding(building.Definition).Watch is WatchRecord watch && IsManned(building)
        ? SimMath.Max(Definitions.GetBuilding(building.Definition).SightRange * SightPercentNow / 100f, watch.SightRange * (IsLampLit(building) ? 100 : WatchPercentNow) / 100f)
        : null;

    /// <summary>True while the lamp of <paramref name="building"/> shines. Then everybody sees the building, wherever they are.</summary>
    internal bool IsLampLit(BuildingState building) => building.Post.IsLampOn && IsManned(building);

    /// <summary>True for a building whose lamp does anything in this world.</summary>
    internal bool HasUseForLamp(BuildingRecord record) => record.Watch is { HasLamp: true } && Environment.Storm is StormRecord storm && WatchPercentOf(storm) < 100;

    private void TickWatches()
    {
        foreach (BuildingState building in _buildings)
        {
            if (Definitions.GetBuilding(building.Definition).Watch is not WatchRecord watch || building.Side == SideId.Neutral)
            {
                continue;
            }

            PostState post = building.Post;
            post.QuietTicks = SimMath.Max(0, post.QuietTicks - 1);
            if ((_tick + building.Id.Value) % LookTicks == 0)
            {
                Look(building, watch, post);
            }
        }
    }

    /// <summary>Warns of the first fighter or Hero that wasn't in sight before. Those who come while it is quiet belong to the same attack.</summary>
    private void Look(BuildingState building, WatchRecord watch, PostState post)
    {
        List<EntityId> before = [.. post.InSight];
        post.InSight.Clear();
        if (!IsManned(building))
        {
            return;
        }

        UnitState? first = null;
        int count = 0;
        foreach (UnitState unit in _units)
        {
            if (!unit.IsAlive || unit.Side == SideId.Neutral || (unit.Gathering != null && unit.Hero == null) || !IsHostile(unit, building.Side) || !Fog.IsInSightOf(building, unit))
            {
                continue;
            }

            post.InSight.Add(unit.Id);
            if (!before.Contains(unit.Id))
            {
                first ??= unit;
                count++;
            }
        }

        if (first != null && post.QuietTicks == 0)
        {
            post.QuietTicks = (int)(watch.WarnSeconds * TickRate.TicksPerSecond);
            _tickEvents.Add(new EnemySighted(_tick, building.Side, first.Position, building.Id, count, first.Yaw));
        }
    }

    private OrderOutcome SubmitLightLamp(SideId side, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ValidateOwnBuilding(side, order.Target, out BuildingState? building);
        if (rejection == OrderRejection.None && !HasUseForLamp(Definitions.GetBuilding(building!.Definition)))
        {
            rejection = OrderRejection.NeedsNoLamp;
        }

        if (rejection == OrderRejection.None)
        {
            building!.Post.IsLampOn = order.Value != 0;
        }

        return OrderOutcome.Of(tag, order.Kind, rejection);
    }

    /// <summary>What each watch and gate keeps, in entity-id order, and where broken beams lie. Nothing in a mode without such buildings and roads.</summary>
    private void WalkPosts(IStateWalker walker)
    {
        foreach (BuildingState building in _buildings)
        {
            BuildingRecord record = Definitions.GetBuilding(building.Definition);
            if (record.Watch != null)
            {
                building.Post.WalkWatch(walker);
            }

            if (record.Gate is GateRecord gate)
            {
                building.Post.PassWidth = gate.PassWidth;
                building.Post.WalkGate(walker);
            }
        }

        WalkBrokenBeams(walker);
    }
}
