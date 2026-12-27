using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The other ways to deal with a Glade that crews can learn (<see cref="AddGladeWay"/>). A Glade opened by a Side that can go about it quietly is asleep: what lives there lies in it, its clock stands, and nothing else that opening it
/// brings begins. It wakes as soon as anybody works there in another way, uses force or hits what sleeps. A Side that broke in gets a part of one Choice, and has whatever lives there after somebody.
/// </summary>
public sealed partial class Match
{
    /// <summary>The way that a technology of <paramref name="side"/> adds to the plain one; null when it knows none.</summary>
    internal AddGladeWay? GladeWayOf(SideId side)
    {
        foreach (CardEffect learned in LearnedBy(side))
        {
            if (learned is AddGladeWay way)
            {
                return way;
            }
        }

        return null;
    }

    /// <summary>The technology of <paramref name="side"/> that does <paramref name="effect"/>.</summary>
    internal DefinitionId TechnologyBehind(SideId side, CardEffect effect) => ResearchOf(side)!.Tree.Technologies.First(technology => technology.Effects.Contains(effect)).Id;

    /// <summary>The way the crew of <paramref name="camp"/> works in; null for the plain one.</summary>
    private AddGladeWay? WayOf(GladeCamp camp) => camp.IsByWay && _buildingsById.TryGetValue(camp.Building, out BuildingState? building) ? GladeWayOf(building.Side) : null;

    private static bool IsQuiet(AddGladeWay? way) => way is { Wakes: false };

    /// <summary>The whole bar of <paramref name="camp"/> for <paramref name="choice"/>. Whoever would wait for the clock of a Glade that sleeps does so for as long as that would run.</summary>
    private int WorkOf(GladeState glade, GladeCamp camp, GladeChoiceRecord choice)
    {
        int seconds = choice.HoldsToClock && glade.IsAsleep ? SimMath.Max(choice.Seconds, ContentOf(glade).Clock?.Seconds ?? 0) : SecondsOf(glade, choice);
        return (int)SimMath.Max(WorkPerTick, (long)SimMath.Max(1, seconds * TickRate.TicksPerSecond) * WorkPerTick * (WayOf(camp)?.TimePercent ?? 100) / 100);
    }

    /// <summary>True when the crew of <paramref name="camp"/> has given its answer with a full bar: one that has to stay until the clock runs out only where that never will.</summary>
    private static bool IsAnsweredWhenFull(GladeState glade, GladeChoiceRecord choice) => !choice.HoldsToClock || glade.IsAsleep;

    /// <summary>What <paramref name="choice"/> costs the crew of <paramref name="camp"/>, before a partner pays its half.</summary>
    private ValueList<GoodAmount> PriceAt(GladeCamp camp, GladeChoiceRecord choice) => WayOf(camp) is { IsFree: true } ? [] : PriceOf(choice, camp.Scarce);

    /// <summary>As <see cref="CheckChoice"/>, for the way that <paramref name="side"/> has learned.</summary>
    internal OrderRejection CheckChoiceByWay(GladeState glade, GladeChoiceRecord choice, SideId side) =>
        GladeWayOf(side) is not AddGladeWay way ? OrderRejection.InvalidOrder
        : way.Wakes && (choice.HoldsToClock || choice.Effects.Any(effect => !effect.IsLostByForce && effect.Broken(way.RewardPercent) == null)) ? OrderRejection.CannotBreakIn
        : CheckChoice(glade, choice, side);

    /// <summary>How many of the crew of <paramref name="camp"/> are out for a meal or a rest and come back.</summary>
    private int AwayFrom(GladeCamp camp) => _units.Count(unit => unit.IsAlive && unit.NeedTrip is NeedTrip trip && trip.Crew == camp.Building);

    /// <summary>
    /// True when <paramref name="side"/>, or anybody when that is null, can give <paramref name="choice"/> beside what was answered: what a crew left the others, or one more of a crew that took its time, as long as
    /// what stands in the middle is there where it is about that. Whoever broke in has had all it gets.
    /// </summary>
    private bool IsLeftToChoose(GladeState glade, DefinitionId choice, SideId? side)
    {
        if (glade.Answers.Count == 0)
        {
            return true;
        }

        GladeRecord content = ContentOf(glade);
        if (side is SideId asker && glade.Answers.Exists(answer => answer.IsByWay && answer.Side == asker && GladeWayOf(asker) is { Wakes: true }))
        {
            return false;
        }

        if (glade.Answers.Count(answer => answer.Choice == choice) >= (content.Find(choice)?.Times ?? 1))
        {
            return false;
        }

        List<GladeAnswer> closing = GladeRules!.Survey != null ? [] : glade.Answers.FindAll(answer => answer.Choice != choice && content.Find(answer.Choice)?.LeavesOthers != true);
        return closing.Count == 0 || (closing.TrueForAll(answer => answer.IsByWay && answer.Side == closing[0].Side) && (side == null || side == closing[0].Side)
            && !IsOutOfPlay(closing[0].Side) && GladeWayOf(closing[0].Side) is AddGladeWay way && closing.Count < way.Choices
            && (glade.HasCentre || content.Find(choice)?.Effects.Any(effect => effect.NeedsMiddle) != true));
    }

    /// <summary>What opening <paramref name="glade"/> brings: nothing yet but the sight of who lives there when <paramref name="by"/> can go about it quietly.</summary>
    private void BeginInGlade(GladeState glade, SideId by)
    {
        glade.IsAsleep = GladeRules!.Camp != null && !glade.HasClockRun && glade.ClockEndsAt == null && IsQuiet(GladeWayOf(by));
        if (!glade.IsAsleep)
        {
            BeginAwake(glade);
            return;
        }

        SendCreature[] sleepers = [.. ContentOf(glade).AtOpen.OfType<SendCreature>()];
        if (sleepers.Length > 0)
        {
            Pathfinder.ApplyChanges();
            ApplyInGlade(glade, sleepers.Select(sent => sent with { From = GladePoint.Inside, Task = new CreatureTask(CreatureTaskKind.Stay) }), winner: null);
        }
    }

    private void BeginAwake(GladeState glade)
    {
        StartGladeClock(glade);
        if (ContentOf(glade).AtOpen.Count > 0)
        {
            // Whoever comes in needs the way that has just come free.
            Pathfinder.ApplyChanges();
            ApplyInGlade(glade, ContentOf(glade).AtOpen, winner: null);
        }
    }

    /// <summary>Somebody was too loud in <paramref name="glade"/>: all that opening it brings begins now. What lives there is there already, and does what it would have come for.</summary>
    private void WakeUp(GladeState glade)
    {
        if (!glade.IsAsleep)
        {
            return;
        }

        glade.IsAsleep = false;
        WakeTwinOf(glade);
        StartGladeClock(glade);
        ContestResult nobody = new([]) { Glade = glade, PerMille = glade.KeepsPerMille };
        foreach (EventEffect effect in ContentOf(glade).AtOpen)
        {
            if (effect is not SendCreature sent)
            {
                effect.Apply(this, nobody);
                continue;
            }

            foreach (UnitState creature in CreaturesOf(glade).Where(unit => unit.Definition == sent.Unit).ToArray())
            {
                Direct(glade, creature, sent.Task, nobody);
            }
        }

        _tickEvents.Add(new ForbiddenNews(_tick, glade.OpenedBy, glade.Position, ForbiddenNewsKind.GladeWoke, SideId.Neutral, null, 0));
    }

    /// <summary>The Side that broke into <paramref name="glade"/> has what it came for: whatever lives there goes after somebody, its clock goes on, and those who hear of it have nothing more to say to that Side.</summary>
    private void Rouse(GladeState glade, AddGladeWay way, SideId by)
    {
        glade.IsRoused = true;
        foreach (UnitState creature in way.Woken == null ? [] : CreaturesOf(glade).ToArray())
        {
            Direct(glade, creature, way.Woken!, new ContestResult([new ContestStanding(by, 1, 1)]) { Glade = glade });
        }

        foreach (DefinitionId people in way.TurnsAway)
        {
            ((IEventHost)this).TurnAway(by, people);
        }
    }

    /// <summary>What the clock of <paramref name="glade"/> brings. Creatures that are after somebody don't come back for it.</summary>
    private IEnumerable<EventEffect> AtEndOf(GladeState glade) => ContentOf(glade).Clock!.AtEnd.Where(effect => !glade.IsRoused || effect is not (DirectCreatures or ShutLanes { NeedsCreature: true }));
}
