using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Reasons;

/// <summary>
/// Follows one chain: it asks why a building stands still, then what is behind the answer, until a rule has nothing more to ask, a question
/// comes round again or a step would name something the Side's Team can't see. It only reads the match, so asking never changes play.
/// </summary>
internal sealed class ReasonSearch(Match match, LocalStores stores, SideId side, ImmutableArray<ReasonRule> rules)
{
    private const int MaxHelps = 2;

    private readonly List<Question> _asked = [];

    public Match Match => match;

    /// <summary>The Side whose building it is, and whose eyes it looks with.</summary>
    public SideId Side => side;

    public LocalStores Stores => stores;

    /// <summary>True for the question the chain began with.</summary>
    public bool IsFirst => _asked.Count == 1;

    public bool HasAsked(Question question) => _asked.Contains(question);

    /// <summary>Why <paramref name="building"/> stands still; null when it doesn't.</summary>
    public Standstill? Follow(EntityId building)
    {
        List<ReasonStep> steps = [];
        Answer last = default;
        bool isUrgent = false;
        Question? next = new Question(QuestionKind.StandsStill, building);
        while (next is Question question)
        {
            if (HasAsked(question))
            {
                last = new Answer(new ReasonStep(ReasonKind.WaitsInACircle, FirstInCircle(question)));
                steps.Add(last.Step);
                break;
            }

            _asked.Add(question);
            if (AnswerTo(question) is not Answer answer || !CanName(answer.Step))
            {
                break;
            }

            last = answer;
            isUrgent |= answer.IsUrgent;
            steps.Add(answer.Step);
            next = answer.Next;
        }

        if (steps.Count == 0)
        {
            return null;
        }

        // A site may be placed well ahead of time: one that nobody builds has its sign, but it is no alarm.
        StandstillWeight weight = isUrgent ? StandstillWeight.Stuck
            : steps[0].Kind == ReasonKind.NobodyBuilds ? (StandstillWeight)SimMath.Min((int)last.Weight, (int)StandstillWeight.Mild) : last.Weight;
        return new Standstill([.. steps], weight, [.. HelpsOf(last)]);
    }

    /// <summary>The first answer any rule has; null when none does.</summary>
    public Answer? AnswerTo(Question question)
    {
        foreach (ReasonRule rule in rules)
        {
            if (rule.Question == question.Kind && rule.Find(this, question) is Answer answer)
            {
                return answer;
            }
        }

        return null;
    }

    public BuildingState? BuildingAt(EntityId id) => match.TryGetBuilding(id, out BuildingState building) && building.IsAlive ? building : null;

    /// <summary>The idle Unit of the Side nearest to <paramref name="place"/> that <paramref name="can"/>; none when there is none.</summary>
    public EntityId NearestIdle(Vector3 place, Func<UnitState, bool> can)
    {
        EntityId nearest = EntityId.None;
        float closest = float.PositiveInfinity;
        foreach (UnitState unit in match.Units)
        {
            if (unit.Side == side && unit.Hero == null && UnitMover.FlatDistance(unit.Position, place) is float distance && distance < closest
                && can(unit) && match.IsUnitIdle(unit.Id))
            {
                (nearest, closest) = (unit.Id, distance);
            }
        }

        return nearest;
    }

    public static bool IsWorker(UnitState unit) => unit is { Gathering: not null, Muster: null, CanWork: true };

    private static List<Orders.MatchOrder> HelpsOf(Answer answer)
    {
        List<Orders.MatchOrder> helps = [];
        foreach (Orders.MatchOrder? help in answer.Helps ?? [])
        {
            if (help != null && helps.Count < MaxHelps)
            {
                helps.Add(help with { Units = ValueList.Create<EntityId>([.. help.Units]) }); // Compared by value, as everything in a view is.
            }
        }

        return helps;
    }

    /// <summary>The building with the lowest id of those in the circle that <paramref name="again"/> closes, so that all of them name the same cause.</summary>
    private EntityId FirstInCircle(Question again)
    {
        EntityId first = again.At;
        for (int i = _asked.IndexOf(again); i < _asked.Count; i++)
        {
            first = _asked[i].Kind == QuestionKind.StandsStill && _asked[i].At.CompareTo(first) < 0 ? _asked[i].At : first;
        }

        return first;
    }

    /// <summary>True while the Team still sees everything <paramref name="known"/> names.</summary>
    public bool CanName(Standstill? known)
    {
        foreach (ReasonStep step in known?.Steps ?? [])
        {
            if (!CanName(step))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Whatever a rule finds, a chain never names what the Team doesn't see now; of Deposits it may name those it found.</summary>
    private bool CanName(ReasonStep step) => CanSee(step.At) && CanSee(step.Other)
        && (step.Place is not Vector3 place || !match.Fog.Enabled || match.Fog.CellAt(side, place) != Fog.VisibilityState.Unexplored);

    private bool CanSee(EntityId id) => id.IsNone || !match.Fog.Enabled
        || (BuildingAt(id) is BuildingState building ? match.AreAllies(building.Side, side) || match.Fog.IsVisibleTo(side, id) : match.Fog.TeamOf(side).HasDiscoveredDeposit(id));
}
