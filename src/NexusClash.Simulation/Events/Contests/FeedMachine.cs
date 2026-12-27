using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Peoples;

namespace NexusClash.Simulation.Events.Contests;

/// <summary>
/// A machine that explains one thing: a technology that some Side knows and another doesn't, or something that one can build or make already and another can't for want of a Tier. Whoever puts in <paramref name="Food"/> gets
/// <paramref name="KnowledgePercent"/> of the Knowledge of it, or may do it as well, after <paramref name="AnswerSeconds"/>, one Side after
/// the other in the order in which they began. Whoever knows it already is taken nothing from. <paramref name="Jam"/> in the funnel by any one Side makes it chew for <paramref name="JamSeconds"/> on nothing else, and costs that
/// Side <paramref name="JamRenown"/>. What is still in it at the end stays there.
/// </summary>
public sealed record FeedMachine(GoodAmount Food, int PerTrip, int AnswerSeconds, GoodAmount Jam, int JamSeconds, int JamRenown, int KnowledgePercent) : ContestRules
{
    /// <summary>The state of its dial while it chews on what jams it.</summary>

    internal override bool CanOpen(IEventHost host) => host.IdeasToLearn.Count > 0;

    internal override bool CanBeMet(IReadOnlySet<DefinitionId> goods) => goods.Contains(Food.Good);

    internal override Contest Create() => new FeedMachineContest(this);

    internal override ContestRules WithPrize(int perMille) => this with { KnowledgePercent = SimMath.Min(100, Prize.Of(KnowledgePercent, perMille)) };

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(
        mode is { Events.Open: not null, Tiers: not null } && Food.Amount >= 1 && PerTrip >= 1 && AnswerSeconds >= 1 && Jam.Amount >= 1 && Jam.Good != Food.Good && JamSeconds >= 1 && JamRenown >= 0 && KnowledgePercent is > 0 and <= 100, owner);
}

/// <summary>What a <see cref="FeedMachine"/> does.</summary>
public enum MachinePhase
{
    Waits = 0,
    Thinks = 1,
    Jammed = 2,
    Sleeps = 3,
}

/// <summary>Its parts are the dial, with what it explains in place of a Good and whom it works for, and the two funnels, for food and for what jams it. A Side's score is how much it put in, and what it said, that it knows the answer.</summary>
internal sealed class FeedMachineContest(FeedMachine rules) : FieldContest, ITakesDeliveries
{
    private const int Waits = (int)MachinePhase.Waits;
    private const int Thinks = (int)MachinePhase.Thinks;
    private const int Jammed = (int)MachinePhase.Jammed;
    private const int Sleeps = (int)MachinePhase.Sleeps;

    private const int Dial = 0;
    private const int Funnel = 1;
    private const int Knows = 1;

    /// <summary>Who began to feed it, in that order, as long as it hasn't answered them.</summary>
    private readonly List<SideId> _queue = [];
    private readonly int[] _stones = new int[(int)SideId.Neutral];

    public override bool IsDecided => Phase == Sleeps;

    public int PerTrip => rules.PerTrip;

    private DefinitionId? Idea => Parts[Dial].Good;

    public override void Open(IEventHost host)
    {
        IReadOnlyList<DefinitionId> ideas = host.IdeasToLearn;
        Vector3 place = host.Places[0];
        Parts.Add(new FieldPart(place, Good: ideas.Count > 0 ? ideas[host.Random.Next(0, ideas.Count)] : null));
        Parts.Add(new FieldPart(place, Good: rules.Food.Good));
        Parts.Add(new FieldPart(place, Good: rules.Jam.Good));
        if (ideas.Count == 0)
        {
            Begin(host, Sleeps);
        }
    }

    public bool Wants(IEventHost host, DefinitionId good) => good == rules.Food.Good || good == rules.Jam.Good;

    public int RoomFor(IEventHost host, SideId side, DefinitionId good) => Phase == Sleeps || Idea is not DefinitionId idea ? 0
        : good == rules.Food.Good ? (CanLearn(host, side, idea) ? rules.Food.Amount - Of(side).Score : 0)
        : Phase == Jammed ? 0 : rules.Jam.Amount - _stones[(int)side];

    public void Take(IEventHost host, SideId side, DefinitionId good, int amount)
    {
        if (good == rules.Food.Good)
        {
            Score(side, amount);
            if (!_queue.Contains(side))
            {
                _queue.Add(side);
            }

            return;
        }

        _stones[(int)side] += amount;
        if (_stones[(int)side] >= rules.Jam.Amount)
        {
            // Whoever it was working for waits, and gets the whole answer afterwards.
            System.Array.Clear(_stones);
            Begin(host, Jammed, rules.JamSeconds);
            Parts[Dial] = Parts[Dial] with { State = Jammed, Side = side };
            Honour(host, side, -rules.JamRenown);
            host.NoteOffence(side, OffenceKind.JammedMachine);
        }
    }

    public override void Tick(IEventHost host)
    {
        if (Phase == Sleeps || Idea is not DefinitionId idea)
        {
            return;
        }

        _queue.RemoveAll(side => host.IsOut(side) || !CanLearn(host, side, idea));
        SideId? next = _queue.Exists(side => Of(side).Score >= rules.Food.Amount) ? _queue.Find(side => Of(side).Score >= rules.Food.Amount) : null;
        if (Phase == Jammed && !IsPhaseOver(host))
        {
            return;
        }

        if (Phase == Thinks && IsPhaseOver(host) && Parts[Dial].Side is SideId answered && _queue.Contains(answered))
        {
            host.Teach(answered, idea, rules.KnowledgePercent);
            Set(Of(answered) with { Said = Knows });
            _queue.Remove(answered);
            next = null;
        }

        if (Phase != Thinks || IsPhaseOver(host))
        {
            bool isAllKnown = !host.Sides.Any(side => !host.IsOut(side) && CanLearn(host, side, idea));
            Begin(host, isAllKnown ? Sleeps : next != null ? Thinks : Waits, next != null ? rules.AnswerSeconds : 0);
            Parts[Dial] = Parts[Dial] with { State = Phase, Side = next };
        }

        Parts[Funnel] = Parts[Funnel] with { Side = _queue.Count > 0 ? _queue[0] : null };
    }

    /// <summary>It explains it once to each Side, which may lack some of the Knowledge afterwards.</summary>
    private bool CanLearn(IEventHost host, SideId side, DefinitionId idea) => Of(side).Said != Knows && host.CanLearn(side, idea);

    protected override void WalkMore(IStateWalker walker)
    {
        Match.WalkList<SideId>(walker, _queue, queued =>
        {
            walker.Walk(ref queued);
            return queued;
        });
        for (int i = 0; i < _stones.Length; i++)
        {
            walker.Walk(ref _stones[i]);
        }
    }
}
