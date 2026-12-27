using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Research;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Hearsay (<see cref="HearsayRecord"/>): what others use in Current sight of a Side makes it pay less for the technology behind it. An ally's things are always in sight, as Teams share
/// theirs. Nobody learns so of a Faction's own technologies.
/// </summary>
public sealed partial class Match
{
    /// <summary>
    /// What anybody who sees <paramref name="building"/> sees that its Side has learned. Here belongs whatever a technology changes that shows on a building. What a Side does with an
    /// effect that opens nothing is asked with <see cref="ResearchTree.With{T}"/>, only while it does it there.
    /// </summary>
    private TechnologySet ShownBy(BuildingState building, ResearchTree tree)
    {
        TechnologySet shown = tree.OpenersOf(building.Definition).Or(CustomsShownBy(building, tree));
        shown = building.KnowHow.PartnerOrNull != null ? shown.Or(tree.With<ShareCrews>()) : shown;
        shown = building.KnowHow.IsCopy ? shown.Or(tree.With<StandardPatterns>()) : shown;
        shown = building.KnowHow.IsMasters ? shown.Or(tree.With<MasterWorks>()) : shown;
        return SecondsOfRush(building) != null ? shown.Or(tree.With<RushOrders>()) : shown;
    }

    /// <summary>The same for a Unit, and for the Cart it pulls.</summary>
    private TechnologySet ShownBy(UnitState unit, ResearchTree tree)
    {
        TechnologySet shown = tree.OpenersOf(unit.Definition);
        shown = _robotErrands.Count > 0 && RobotErrandOf(unit.Id) is { Kind: RobotErrandKind.Fetch, Home.IsNone: false } ? shown.Or(tree.With<RescueWounded>()) : shown;
        shown = CarriesAlong(unit) ? shown.Or(tree.With<CarryAlong>()) : shown;
        shown = _gladeErrands.Count > 0 && GladeErrandOf(unit.Id) is { Kind: GladeErrandKind.Listen, Work: > 0 } ? shown.Or(tree.With<ReadClosedGlades>().And(ResearchOf(unit.Side)!.Known)) : shown;
        if (_fleet?.CartOf(unit.Id) is not CartState cart)
        {
            return shown;
        }

        // Anybody may drive on a Track, so it says something only of a Side that can draw one.
        shown = IsOnTrack(cart) ? shown.Or(tree.OpenersOf(BuildRights.Track).And(ResearchOf(unit.Side)!.Known)) : shown;
        return _fleet.LineOf(cart.Line) is { IsConvoy: true } ? shown.Or(tree.OpenersOf(BuildRights.Convoy)) : shown;
    }

    /// <summary>What <paramref name="viewer"/> can still learn by looking.</summary>
    private TechnologySet OpenToHearsay(SideId viewer, SideResearch research, HearsayRecord rules)
    {
        TechnologySet open = ShownTo(viewer).Except(research.Known).Except(OutOfReachOf(viewer));
        for (int number = 0; number < research.Tree.Technologies.Count; number++)
        {
            open = research.Tree[number].Place != FactionPlace.None || research.HeardFrom(number) >= rules.Sides ? open.Without(number) : open;
        }

        return open;
    }

    /// <summary>
    /// Once a second <paramref name="viewer"/> looks at what others have. One glance tells it by name what they know; to learn anything it has to watch, and what it no longer sees starts anew.
    /// </summary>
    private void TickHearsay(SideId viewer, SideResearch research)
    {
        HearsayRecord? rules = Mode.Research!.Hearsay;
        TechnologySet open = rules == null ? default : OpenToHearsay(viewer, research, rules);
        List<HearsayClock> watched = [];
        using (FogOfWar.StillScope still = Fog.WhileNothingMoves())
        {
            foreach (BuildingState building in _buildings)
            {
                if (building.Side != viewer && building.IsStanding && ResearchOf(building.Side) is SideResearch theirs)
                {
                    Watch(building.Id, building.Side, ShownBy(building, theirs.Tree));
                }
            }

            foreach (UnitState unit in _units)
            {
                if (unit.Side != viewer && unit.IsAlive && ResearchOf(unit.Side) is SideResearch theirs)
                {
                    Watch(unit.Id, unit.Side, ShownBy(unit, theirs.Tree));
                }
            }
        }

        research.Clocks.Clear();
        foreach (HearsayClock clock in watched)
        {
            if (clock.Seconds < rules!.Seconds)
            {
                research.Clocks.Add(clock);
            }
            else if (research.HeardFrom(clock.Technology) < rules.Sides)
            {
                research.Hear(clock.Technology, clock.From, rules.PerMille);
                _tickEvents.Add(new HearsayGained(_tick, viewer, PlaceOfStudiesOf(viewer, research), research.Tree[clock.Technology].Id, clock.From));
            }
        }

        // Everybody's technologies have the same numbers in every tree of the match.
        void Watch(EntityId entity, SideId from, TechnologySet shown)
        {
            TechnologySet unseen = shown.Except(research.SeenOf(from));
            if (!unseen.IsEmpty && Fog.IsVisibleTo(viewer, entity))
            {
                research.See(from, unseen);
            }

            shown = shown.And(open);
            for (int number = 0; !shown.IsEmpty; number++)
            {
                if (!shown.Contains(number))
                {
                    continue;
                }

                shown = shown.Without(number);
                if (!research.HasHeardFrom(number, from) && !watched.Exists(clock => clock.Technology == number && clock.From == from) && Fog.IsVisibleTo(viewer, entity))
                {
                    watched.Add(new HearsayClock(number, from, SecondsWatched(research, number, from) + 1));
                }
            }
        }
    }

    private static int SecondsWatched(SideResearch research, int technology, SideId from)
    {
        foreach (HearsayClock clock in research.Clocks)
        {
            if (clock.Technology == technology && clock.From == from)
            {
                return clock.Seconds;
            }
        }

        return 0;
    }
}
