using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Events.Contests;

/// <summary>
/// Escort or rob: <paramref name="Count"/> neutral <paramref name="Wagon"/> roll across the Map one after the other, <paramref name="GapSeconds"/> apart, each with <paramref name="Guards"/> hired <paramref name="Guard"/>.
/// Every Side with somebody within <paramref name="Near"/> metres of one when it leaves the Map has escorted it: that is worth <paramref name="EscortRenown"/> to each, and the <paramref name="Tip"/> lies there for all of
/// them. Whoever stops one costs its Side <paramref name="RobberRenown"/>, and its <paramref name="Chests"/> lie on the road. A wagon still on its way at the Close gets through alone.
/// </summary>
/// <param name="GuardReach">How far from its wagon a guard goes for whoever attacked it, in metres.</param>
public sealed record EscortWagons(DefinitionId Wagon, DefinitionId Guard, int Count, int GapSeconds, int Guards, float Near, int EscortRenown, GoodAmounts Tip, int RobberRenown, GoodAmounts Chests, float GuardReach) : ContestRules
{
    internal override IEnumerable<DefinitionId> Walkers => [Wagon, Guard];

    internal override IEnumerable<GoodAmount> Goods => [.. Tip, .. Chests];

    internal override Contest Create() => new EscortWagonsContest(this);

    internal override ContestRules WithPrize(int perMille) => this with { EscortRenown = Prize.Of(EscortRenown, perMille), Tip = Prize.Of(Tip, perMille), Chests = Prize.Of(Chests, perMille) };

    internal override void RequireSane(string owner, MatchModeRecord mode) =>
        Require(mode.Events?.Open != null && Count >= 1 && GapSeconds >= 1 && Guards >= 0 && Near > 0f && EscortRenown >= 0 && RobberRenown >= 0 && GuardReach > 0f, owner);
}

/// <summary>What became of a wagon: the state of its part.</summary>
public enum WagonState
{
    /// <summary>It hasn't set out yet.</summary>
    Waits = 0,
    Rolls = 1,

    /// <summary>It left the Map with somebody beside it.</summary>
    Escorted = 2,

    /// <summary>It left the Map alone.</summary>
    Alone = 3,
    Robbed = 4,
}

/// <summary>Its parts are the wagons: who walks beside each, and whether it got through or was robbed.</summary>
internal sealed class EscortWagonsContest(EscortWagons rules) : FieldContest
{
    /// <summary>How far a wagon rolls before its guards are told where it is now, in metres.</summary>
    private const float GuardStep = 3f;

    /// <summary>How near its last point it is off the Map.</summary>
    private const float ExitReach = 2f;

    /// <summary>The wagons, and after them their guards, each group in the order of the wagons.</summary>
    private readonly List<EntityId> _units = [];

    private readonly List<Vector3> _guardedAt = [];

    public override bool IsDecided => Parts.Count > 0 && Parts.TrueForAll(part => part.State >= (int)WagonState.Escorted);

    public override void Open(IEventHost host)
    {
        Way.AddRange(host.WayAcross(host.Places[0]));
        for (int i = 0; i < rules.Count; i++)
        {
            Parts.Add(new FieldPart(Way[0]));
            _guardedAt.Add(Way[0]);
        }
    }

    public override void Tick(IEventHost host)
    {
        for (int i = 0; i < Parts.Count; i++)
        {
            if (Parts[i].State == (int)WagonState.Waits)
            {
                if (IsNext(host, i))
                {
                    SetOut(host, i);
                }

                break;
            }
        }

        for (int i = 0; i < Parts.Count; i++)
        {
            if (Parts[i].State == (int)WagonState.Rolls)
            {
                Follow(host, i);
            }
        }
    }

    private bool IsNext(IEventHost host, int number)
    {
        if (number > 0 && !IsPhaseOver(host))
        {
            return false;
        }

        Begin(host, number + 1, rules.GapSeconds);
        return true;
    }

    private void SetOut(IEventHost host, int number)
    {
        _units.Insert(number, host.SendOut(rules.Wagon, Way[0]));
        host.Direct(_units[number], NeutralGoal.WalkRoute([.. Way.Skip(1)], loops: false));
        Parts[number] = Parts[number] with { State = (int)WagonState.Rolls };
        for (int i = 0; i < rules.Guards; i++)
        {
            EntityId guard = host.SendOut(rules.Guard, Way[0]);
            _units.Add(guard);
            host.Direct(guard, NeutralGoal.Retaliate(rules.GuardReach, Way[0]));
        }
    }

    private void Follow(IEventHost host, int number)
    {
        EntityId wagon = _units[number];
        IEnumerable<EntityId> guards = _units.Skip(Parts.Count(part => part.State != (int)WagonState.Waits) + (number * rules.Guards)).Take(rules.Guards);
        if (host.PlaceOf(wagon) is not Vector3 place)
        {
            // Somebody stopped it. What does nobody's work has no robber.
            host.Lay(rules.Chests, Parts[number].Place);
            SideId? robber = host.AttackerOf(wagon) is EntityId by ? host.SideOf(by) : null;
            Parts[number] = Parts[number] with { State = (int)WagonState.Robbed, Side = robber };
            if (robber is SideId thief)
            {
                Score(thief, 1);
                Honour(host, thief, -rules.RobberRenown);
            }

            return;
        }

        Parts[number] = Parts[number] with { Place = place };
        if (Movement.UnitMover.FlatDistance(place, Way[^1]) <= ExitReach)
        {
            LeaveMap(host, number, place);
            foreach (EntityId each in guards.Append(wagon).ToArray())
            {
                host.SendAway(each);
            }

            return;
        }

        bool hasRolled = Movement.UnitMover.FlatDistance(place, _guardedAt[number]) > GuardStep;
        _guardedAt[number] = hasRolled ? place : _guardedAt[number];
        foreach (EntityId guard in guards)
        {
            if (hasRolled)
            {
                host.Direct(guard, NeutralGoal.Retaliate(rules.GuardReach, place));
            }

            if (host.AttackerOf(wagon) is EntityId foe)
            {
                host.SetOn(guard, foe);
            }
        }
    }

    private void LeaveMap(IEventHost host, int number, Vector3 place)
    {
        SideId[] escorts = [.. host.PeopleNear(place, rules.Near).Select(person => person.Side).Distinct().Order()];
        Parts[number] = Parts[number] with { State = (int)(escorts.Length > 0 ? WagonState.Escorted : WagonState.Alone), Side = escorts.Length == 1 ? escorts[0] : null };
        if (escorts.Length == 0)
        {
            return;
        }

        host.Lay(rules.Tip, place);
        foreach (SideId escort in escorts)
        {
            Score(escort, 1);
            Honour(host, escort, rules.EscortRenown);
        }
    }

    protected override void WalkMore(IStateWalker walker)
    {
        WalkIds(walker, _units);
        Match.WalkList<Vector3>(walker, _guardedAt, place =>
        {
            walker.Walk(ref place);
            return place;
        });
    }
}
