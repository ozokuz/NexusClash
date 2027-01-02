using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Events.Contests;

/// <summary>
/// A town that lay under a dune, for as long as the dune is elsewhere: one row of <paramref name="PerRow"/> houses for each of <paramref name="Finds"/>, the best last. A Worker searches a house in <paramref name="SearchSeconds"/>,
/// and what was in it lies before it, for whoever carries it home. One house, which nobody knows, has Knowledge too: <paramref name="KnowledgePercent"/> of an idea for the Side that searched it. After <paramref name="FirstSeconds"/> the sand
/// comes back over the last row, and every <paramref name="RowSeconds"/> over the next. Whoever is still there then digs themselves out for <paramref name="CaughtSeconds"/>, at <paramref name="CaughtFactor"/> of their pace.
/// </summary>
/// <param name="Apart">How far one house is from the next, in metres.</param>
public sealed record SearchTown(ValueList<GoodAmount> Finds, int PerRow, float Apart, int SearchSeconds, int FirstSeconds, int RowSeconds, int CaughtSeconds, float CaughtFactor, int KnowledgePercent) : ContestRules
{
    internal override IEnumerable<GoodAmount> Goods => Finds;

    internal override Contest Create() => new SearchTownContest(this);

    internal override ContestRules WithPrize(int perMille) => this with
    {
        Finds = [.. Finds.Select(find => find with { Amount = Prize.Of(find.Amount, perMille) })],
        KnowledgePercent = SimMath.Min(100, Prize.Of(KnowledgePercent, perMille)),
    };

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(
        mode.Events?.Open != null && Finds.Count > 0 && Finds.All(find => find.Amount >= 1) && PerRow >= 2 && Apart > 0f && SearchSeconds >= 1 && FirstSeconds >= 1 && RowSeconds >= 1 && CaughtSeconds >= 1
        && CaughtFactor is > 0f and <= 1f && KnowledgePercent is >= 0 and <= 100, owner);
}

/// <summary>What has become of a house: the state of its part.</summary>
public enum HouseState
{
    Closed = 0,
    Searched = 1,
    Buried = 2,
}

/// <summary>Its parts are the houses, row by row from the near end, and the count of each is how long it has been searched. The phase is how many rows are under the sand, and where the Knowledge is never leaves the Host.</summary>
internal sealed class SearchTownContest(SearchTown rules) : FieldContest, IHasSpots
{
    /// <summary>How near a house somebody is caught by the sand, in metres, as a share of how far the houses are apart.</summary>
    private const float CaughtWithin = 0.6f;

    private int _learned = -1;
    private DefinitionId? _idea;

    private int Rows => rules.Finds.Count;

    public override bool IsDecided => Parts.Count > 0 && Parts.TrueForAll(part => part.State != (int)HouseState.Closed);

    public override void Open(IEventHost host)
    {
        Vector3 along = SimMath.Direction(host.Random.Next(0, 4) * SimMath.Pi * 0.5f);
        Vector3 beside = new(-along.Z, 0f, along.X);
        for (int row = 0; row < Rows; row++)
        {
            for (int i = 0; i < rules.PerRow; i++)
            {
                Vector3 place = host.Places[0] + (along * (rules.Apart * (row - ((Rows - 1) * 0.5f)))) + (beside * (rules.Apart * (i - ((rules.PerRow - 1) * 0.5f))));
                Parts.Add(new FieldPart(host.OpenPlaceNear(place), Good: rules.Finds[row].Good, Most: rules.SearchSeconds));
            }
        }

        _learned = host.Random.Next(0, Parts.Count);
        IReadOnlyList<DefinitionId> ideas = host.IdeasToLearn;
        _idea = ideas.Count > 0 ? ideas[host.Random.Next(0, ideas.Count)] : null;
        Begin(host, 0, rules.FirstSeconds);
    }

    public OrderRejection MayGoTo(IEventHost host, SideId side, int spot) => spot >= 0 && spot < Parts.Count && Parts[spot].State == (int)HouseState.Closed ? OrderRejection.None : OrderRejection.NothingLeftThere;

    public Vector3? PlaceFor(IEventHost host, EventPost post) => Parts[post.Spot].State == (int)HouseState.Closed ? Parts[post.Spot].Place : null;

    public override void Tick(IEventHost host)
    {
        if (IsDecided || host.Tick % TickRate.TicksPerSecond != 0)
        {
            return;
        }

        for (int i = 0; i < Parts.Count; i++)
        {
            if (Parts[i].State == (int)HouseState.Closed)
            {
                Search(host, i);
            }
        }

        if (IsPhaseOver(host))
        {
            Bury(host, Rows - 1 - Phase);
            Begin(host, Phase + 1, rules.RowSeconds);
        }
    }

    /// <summary>One Side searches a house at a time: whoever came first, until nobody of it is there any more.</summary>
    private void Search(IEventHost host, int house)
    {
        EventPost[] there = [.. host.PostsAt(house).Where(post => post.IsThere)];
        if (there.Length == 0)
        {
            return;
        }

        FieldPart part = Parts[house];
        SideId by = part.Side is SideId at && there.Any(post => post.Side == at) ? at : there[0].Side;
        int searched = (part.Side == by ? part.Count : 0) + 1;
        bool isDone = searched >= rules.SearchSeconds;
        Parts[house] = part with { Side = by, Count = searched, State = (int)(isDone ? HouseState.Searched : HouseState.Closed) };
        if (!isDone)
        {
            return;
        }

        Score(by, 1);
        host.Lay([rules.Finds[house / rules.PerRow]], host.OpenPlaceNear(part.Place));
        if (house == _learned && rules.KnowledgePercent > 0 && _idea is DefinitionId idea && host.CanLearn(by, idea))
        {
            host.Teach(by, idea, rules.KnowledgePercent);
        }
    }

    /// <summary>The sand is back over <paramref name="row"/>, and over whoever is in it.</summary>
    private void Bury(IEventHost host, int row)
    {
        if (row < 0)
        {
            return;
        }

        FieldPart[] houses = [.. Parts.Skip(row * rules.PerRow).Take(rules.PerRow)];
        for (int i = 0; i < houses.Length; i++)
        {
            Parts[(row * rules.PerRow) + i] = houses[i] with { State = (int)HouseState.Buried };
        }

        host.SlowPeople([.. houses.Select(house => house.Place)], rules.Apart * CaughtWithin, rules.CaughtFactor, rules.CaughtSeconds);
    }

    public override void Close(IEventHost host)
    {
        for (int row = Rows - 1 - Phase; row >= 0; row--)
        {
            Bury(host, row);
        }

        Begin(host, Rows);
    }

    protected override void WalkMore(IStateWalker walker)
    {
        walker.Walk(ref _learned);
        walker.Walk(ref _idea);
    }
}
