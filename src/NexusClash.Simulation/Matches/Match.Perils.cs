using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// What an open Glade can do beyond giving Goods: answers by force and those that hold until the clock runs out, lanes nobody gets through, and buildings that stand still. Its creatures are in Match.Creatures.cs, what one carries out of it in
/// Match.Burdens.cs.
/// </summary>
public sealed partial class Match
{
    /// <summary>How far from what stands in the middle a fighter still counts, in metres.</summary>
    private const float ForceReach = 3f;

    /// <summary>The buildings that stand still, in the order it came to that.</summary>
    private readonly List<HeldUp> _stalled = [];

    /// <summary>True while something from a Glade or a Map event keeps <paramref name="building"/> from working.</summary>
    internal bool IsHeldUp(BuildingState building) => (_stalled.Count > 0 && _stalled.Exists(held => held.Building == building.Id && held.Until > _tick)) || _long?.IsSpoiled(building.Id, _tick) == true;

    private void HoldUp(EntityId building, long until)
    {
        int index = _stalled.FindIndex(held => held.Building == building);
        if (index < 0)
        {
            _stalled.Add(new HeldUp(building, until));
        }
        else if (_stalled[index].Until < until)
        {
            _stalled[index] = _stalled[index] with { Until = until };
        }
    }

    void IEventHost.HoldUpBuildings(ContestResult result, Whose whose, int count, int seconds)
    {
        if (result.Glade is not GladeState glade)
        {
            return;
        }

        foreach (SideId side in SidesOf(result, whose))
        {
            foreach (BuildingState building in _buildings.Where(building => building.Side == side && building.IsOperational && !IsCamp(building.Definition) && !IsHq(building))
                .OrderBy(building => DistanceToEdge(building, glade.Position)).ThenBy(building => building.Id.Value).Take(count).ToArray())
            {
                HoldUp(building.Id, _tick + TicksOf(seconds));
            }
        }
    }

    void IEventHost.ShutLanes(ContestResult result, int seconds, int weatherCycles, bool needsCreature)
    {
        if (result.Glade is GladeState glade && (!needsCreature || CreaturesOf(glade).Any()))
        {
            glade.ShutLanes(_tick + TicksOf(seconds) + (weatherCycles * (Mode.Weather == null ? 0 : CycleTicks)), needsCreature);
            PushCover(_glades.IndexOf(glade));
        }
    }

    /// <summary>True for a cell of a lane that something stands in.</summary>
    private static bool IsShut(GladeState glade, int cell) => glade.ShutCuts > 0 && glade.Cuts.IndexOf(cell) is >= 0 and int at && at < glade.ShutCuts;

    /// <summary>Applies <paramref name="effects"/> of <paramref name="glade"/>, for <paramref name="winner"/> or nobody.</summary>
    private void ApplyInGlade(GladeState glade, IEnumerable<EventEffect> effects, SideId? winner)
    {
        ContestResult result = new(winner is SideId side ? [new ContestStanding(side, 1, 1)] : []) { Glade = glade, PerMille = glade.KeepsPerMille };
        foreach (EventEffect effect in effects)
        {
            effect.Apply(this, result);
        }
    }

    /// <summary>One tick of what goes on at <paramref name="glade"/> whether it is answered or not.</summary>
    private void TickPeril(GladeState glade)
    {
        if (!glade.IsOpen)
        {
            return;
        }

        DropGoneCreatures(glade);
        if (glade.ShutCuts > 0 && (_tick >= glade.ShutUntil || (glade.ShutNeedsCreature && !CreaturesOf(glade).Any())))
        {
            glade.OpenLanes();
            PushCover(_glades.IndexOf(glade));
        }

        TickBeats(glade);
        if (!glade.IsOver)
        {
            TickForces(glade);
        }
    }

    /// <summary>True when <paramref name="choice"/> can be given once more: a crew that began with one of several goes on with that alone.</summary>
    private bool IsLeftToChoose(GladeState glade, DefinitionId choice)
    {
        if (glade.Answers.Count == 0)
        {
            return true;
        }

        GladeRecord content = ContentOf(glade);
        return glade.Answers.Count(answer => answer.Choice == choice) < (content.Find(choice)?.Times ?? 1)
            && (GladeRules!.Survey != null || glade.Answers.TrueForAll(answer => answer.Choice == choice || content.Find(answer.Choice)?.LeavesOthers == true));
    }

    /// <summary>The clock ran out, and a crew is at its post that had to stay until then: that is the answer. False when there is none.</summary>
    private bool AnswerHeldToClock(GladeState glade)
    {
        foreach (GladeCamp camp in glade.Camps)
        {
            if (ContentOf(glade).Find(camp.Choice) is { HoldsToClock: true } choice && camp.Work >= WorkOf(choice) && CrewAt(camp) >= SimMath.Max(1, choice.Crew) && IsLeftToChoose(glade, choice.Id))
            {
                AnswerGlade(glade, choice, _buildingsById[camp.Building].Side, partner: null);
                return true;
            }
        }

        return false;
    }

    private OrderOutcome SubmitForceGlade(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        GladeState? glade = FindGlade(order.Target);
        int number = -1;
        if (rejection == OrderRejection.None)
        {
            GladeChoiceRecord? choice = glade != null && KnowsOpen(issuer, glade) && KnowsContent(issuer, glade) ? ContentOf(glade).Find(order.Definition) : null;
            number = choice == null ? -1 : ContentOf(glade!).NumberOf(choice.Id);
            rejection = choice is not { Fighters: > 0 } ? OrderRejection.InvalidOrder
                : !units.Exists(MayUseForce) ? OrderRejection.NeedsFighters
                : CheckChoice(glade!, choice, issuer);
        }

        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        UnitTally tally = new(tag, order.Kind);
        foreach (UnitState unit in units)
        {
            tally.Add(SendForce(unit, glade!, number));
        }

        return tally.Outcome();
    }

    private bool MayUseForce(UnitState unit) => unit.Weapon != null && (unit.Hero != null || Definitions.GetUnit(unit.Definition).IsCombatUnit);

    private OrderRejection SendForce(UnitState unit, GladeState glade, int choice)
    {
        if (!MayUseForce(unit))
        {
            return OrderRejection.NeedsFighters;
        }

        NavFootprint ground = GroundForForce(glade, ContentOf(glade).Choices[choice]);
        if (!TryFindInteractionPoint(unit, ground.Center, ground.Size, InteractionReachOf(unit), out _, out _))
        {
            return OrderRejection.DestinationUnreachable;
        }

        ClearOrders(unit);
        unit.Queue.Clear();
        _gladeErrands.Add(new GladeErrand(unit.Id, unit.Side, glade.Id, GladeErrandKind.Force, choice, 0, 0));
        _gladeErrands.Sort((a, b) => a.Unit.CompareTo(b.Unit));
        return OrderRejection.None;
    }

    /// <summary>Where fighters stand for <paramref name="choice"/>: at what is in the middle, or outside when they can do it from there.</summary>
    private NavFootprint GroundForForce(GladeState glade, GladeChoiceRecord choice) => choice.FightersReach > 0f ? GroundOf(glade) : CentreOf(glade) ?? new NavFootprint(glade.Position, new Vector2(1f));

    private void TickForceErrand(UnitState unit, GladeErrand errand, GladeState glade)
    {
        GladeChoiceRecord choice = ContentOf(glade).Choices[errand.Lane];
        if (glade.IsOver || !CanStillChoose(glade, choice.Id))
        {
            FinishGladeErrand(unit);
            return;
        }

        NavFootprint ground = GroundForForce(glade, choice);
        if (!IsAtGround(unit, ground, unit.Mover.IsMoving ? 0f : SimMath.Max(ForceReach, choice.FightersReach)) && StepTowards(unit, ground) == null)
        {
            FinishGladeErrand(unit);
        }
    }

    /// <summary>The fighters of a Side who stand there fill its bar while they are enough. It goes down again when they aren't.</summary>
    private void TickForces(GladeState glade)
    {
        if (glade.Forces.Count == 0 && !_gladeErrands.Exists(errand => errand.Kind == GladeErrandKind.Force && errand.Glade == glade.Id))
        {
            return;
        }

        GladeRecord content = ContentOf(glade);
        foreach (GladeErrand errand in _gladeErrands)
        {
            if (errand.Kind == GladeErrandKind.Force && errand.Glade == glade.Id && !glade.Forces.Exists(force => force.Side == errand.Side && force.Choice == content.Choices[errand.Lane].Id))
            {
                glade.Forces.Add(new GladeForce(errand.Side, content.Choices[errand.Lane].Id, 0));
            }
        }

        for (int i = glade.Forces.Count - 1; i >= 0; i--)
        {
            GladeForce force = glade.Forces[i];
            GladeChoiceRecord choice = content.Find(force.Choice)!;
            int work = force.Work + (CountForce(glade, force) >= choice.Fighters ? 1 : -1);
            if (work < 0)
            {
                glade.Forces.RemoveAt(i);
                continue;
            }

            glade.Forces[i] = force with { Work = work };
            if (work >= TicksOf(choice.Seconds) && CanStillChoose(glade, choice.Id))
            {
                AnswerGlade(glade, choice, force.Side, partner: null);
                glade.Forces.Clear();
                return;
            }
        }
    }

    /// <summary>How many fighters stand where <paramref name="force"/> needs them.</summary>
    internal int CountForce(GladeState glade, GladeForce force)
    {
        GladeRecord content = ContentOf(glade);
        GladeChoiceRecord choice = content.Find(force.Choice)!;
        NavFootprint ground = GroundForForce(glade, choice);
        int count = 0;
        foreach (GladeErrand errand in _gladeErrands)
        {
            if (errand.Kind == GladeErrandKind.Force && errand.Glade == glade.Id && errand.Side == force.Side && content.Choices[errand.Lane].Id == force.Choice
                && _unitsById.TryGetValue(errand.Unit, out UnitState? unit) && unit.CanBeHit && IsAtGround(unit, ground, SimMath.Max(ForceReach, choice.FightersReach)))
            {
                count++;
            }
        }

        return count;
    }

    private void WalkPerils(IStateWalker walker)
    {
        WalkList<GladeCreature>(walker, _creatures, creature => GladeCreature.Walk(walker, creature));
        WalkList<GladeBurden>(walker, _burdens, burden => GladeBurden.Walk(walker, burden));
        WalkList<HeldUp>(walker, _stalled, held => HeldUp.Walk(walker, held));
        WalkGladeEnds(walker);
    }
}
