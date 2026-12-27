using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Events;

/// <summary>A thing of a contest in open country: a wagon, a lock, a stall, a crack.</summary>
/// <param name="State">What has become of it, as its contest counts that; 0 at first.</param>
/// <param name="Side">Whose it is or who did it; null for nobody.</param>
/// <param name="Good">What it takes or gives.</param>
/// <param name="Count">How much of that, of <paramref name="Most"/>.</param>
public readonly record struct FieldPart(Vector3 Place, int State = 0, SideId? Side = null, DefinitionId? Good = null, int Count = 0, int Most = 0)
{
    internal static FieldPart Walk(IStateWalker walker, FieldPart part)
    {
        (Vector3 place, int state, SideId? side, DefinitionId? good, int count, int most) = part;
        int owner = side is SideId known ? (int)known : -100;
        walker.Walk(ref place);
        walker.Walk(ref state);
        walker.Walk(ref owner);
        walker.Walk(ref good);
        walker.Walk(ref count);
        walker.Walk(ref most);
        return new FieldPart(place, state, owner == -100 ? null : (SideId)owner, good, count, most);
    }
}

/// <summary>How a Side stands in such a contest.</summary>
/// <param name="Score">What it did, in whatever the contest counts.</param>
/// <param name="Renown">What that has brought it so far.</param>
/// <param name="Said">What it promised or chose; negative before that, and as long as it is a secret.</param>
public readonly record struct FieldSide(SideId Side, int Score = 0, int Renown = 0, int Said = -1)
{
    internal static FieldSide Walk(IStateWalker walker, FieldSide each)
    {
        (SideId side, int score, int renown, int said) = each;
        walker.Walk(ref side);
        walker.Walk(ref score);
        walker.Walk(ref renown);
        walker.Walk(ref said);
        return new FieldSide(side, score, renown, said);
    }
}

/// <summary>
/// What everybody sees of a contest in open country. All of them are shown the same way: what the numbers of <paramref name="Phase"/> and of a part's state mean stands with the event in the game.
/// </summary>
/// <param name="Seconds">How long the phase still lasts; 0 for one without an end of its own.</param>
/// <param name="Way">The way that something takes, from its beginning; empty when nothing does.</param>
public sealed record FieldView(int Phase, int Seconds, ValueList<FieldPart> Parts, ValueList<FieldSide> Sides, ValueList<Vector3> Way) : ContestView
{
    internal static FieldView Walk(IStateWalker walker, FieldView? view)
    {
        int phase = view?.Phase ?? 0;
        int seconds = view?.Seconds ?? 0;
        walker.Walk(ref phase);
        walker.Walk(ref seconds);
        return new FieldView(phase, seconds, walker.WalkAll(view?.Parts, part => FieldPart.Walk(walker, part)), walker.WalkAll(view?.Sides, side => FieldSide.Walk(walker, side)), walker.WalkAll(view?.Way, point =>
        {
            walker.Walk(ref point);
            return point;
        }));
    }
}

/// <summary>
/// What the contests of Long Combined have in common: things on the ground, a phase with a clock, a way, and for each Side a score, the Renown it won and what it said. A kind of contest keeps the rest itself.
/// </summary>
internal abstract class FieldContest : Contest
{
    private long _phaseEndsAt;
    private int _phase;

    protected List<FieldPart> Parts { get; } = [];

    protected List<FieldSide> Sides { get; } = [];

    protected List<Vector3> Way { get; } = [];

    protected int Phase => _phase;

    /// <summary>Begins phase <paramref name="phase"/>, which lasts <paramref name="seconds"/>; 0 for one that lasts until something happens.</summary>
    protected void Begin(IEventHost host, int phase, int seconds = 0) => (_phase, _phaseEndsAt) = (phase, seconds > 0 ? host.Tick + (seconds * TickRate.TicksPerSecond) : 0);

    protected bool IsPhaseOver(IEventHost host) => _phaseEndsAt > 0 && host.Tick >= _phaseEndsAt;

    protected FieldSide Of(SideId side)
    {
        int index = Sides.FindIndex(each => each.Side == side);
        return index < 0 ? new FieldSide(side) : Sides[index];
    }

    protected void Set(FieldSide side)
    {
        int index = Sides.FindIndex(each => each.Side == side.Side);
        if (index >= 0)
        {
            Sides[index] = side;
            return;
        }

        Sides.Add(side);
        Sides.Sort((a, b) => a.Side.CompareTo(b.Side));
    }

    protected void Score(SideId side, int more) => Set(Of(side) with { Score = Of(side).Score + more });

    protected void Honour(IEventHost host, SideId side, int renown)
    {
        host.GiveRenown(side, renown);
        Set(Of(side) with { Renown = Of(side).Renown + renown });
    }

    /// <summary>What a Side that will help has said (<see cref="IAsksForHelp"/>). A contest that asks for help lets Sides say nothing else.</summary>
    public const int WillHelp = 1;

    /// <summary>What one has said that broke its word.</summary>
    public const int BrokeWord = 2;

    public bool HasPromised(SideId side) => Of(side).Said == WillHelp;

    public void Promise(SideId side) => Set(Of(side) with { Said = WillHelp });

    /// <summary>Whoever has a point has helped.</summary>
    public void Settle(IEventHost host, int cost)
    {
        foreach (FieldSide side in Sides.ToArray())
        {
            if (side is { Said: WillHelp, Score: 0 } && !host.IsOut(side.Side))
            {
                Honour(host, side.Side, -cost);
                host.NoteOffence(side.Side, OffenceKind.BrokePromise);
                Set(Of(side.Side) with { Said = BrokeWord });
            }
        }
    }

    public override int RenownOf(SideId side) => Of(side).Renown;

    /// <summary>By default whoever scored takes part, and the most points come first.</summary>
    public override ContestResult Result(IEventHost host) => new(ContestResult.Rank(host, Sides.ToDictionary(side => side.Side, side => side.Score)));

    public override ContestView View(IEventHost host, SideId? seat) =>
        new FieldView(_phase, _phaseEndsAt == 0 ? 0 : (int)SimMath.Max(0, (_phaseEndsAt - host.Tick + TickRate.TicksPerSecond - 1) / TickRate.TicksPerSecond), [.. Parts], [.. Sides.Select(side => ShownTo(host, side, seat))], [.. Way]);

    /// <summary>What <paramref name="seat"/> may know of how <paramref name="side"/> stands; all of it where nothing is secret.</summary>
    protected virtual FieldSide ShownTo(IEventHost host, FieldSide side, SideId? seat) => side;

    /// <summary>What a kind of contest holds beyond what they have in common.</summary>
    protected abstract void WalkMore(IStateWalker walker);

    public sealed override void Walk(IStateWalker walker)
    {
        walker.Walk(ref _phase);
        walker.Walk(ref _phaseEndsAt);
        Match.WalkList<FieldPart>(walker, Parts, part => FieldPart.Walk(walker, part));
        Match.WalkList<FieldSide>(walker, Sides, side => FieldSide.Walk(walker, side));
        Match.WalkList<Vector3>(walker, Way, point =>
        {
            walker.Walk(ref point);
            return point;
        });
        WalkMore(walker);
    }

    protected static void WalkIds(IStateWalker walker, List<EntityId> ids) => Match.WalkList<EntityId>(walker, ids, id =>
    {
        walker.Walk(ref id);
        return id;
    });
}
