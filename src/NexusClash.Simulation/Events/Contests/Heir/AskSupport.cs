using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Stories;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Events.Contests.Heir;

/// <summary>
/// The Heir asks every Side for support: <paramref name="Clothes"/> and <paramref name="Steel"/>, brought in public. One can call them a fraud in place of that. Three clues lie on the Map, their suitcase, their hen and an old
/// <paramref name="Nurse"/>: a Worker looks at one for <paramref name="ClueSeconds"/>, and then its Side alone knows what it says. One of the three is wrong.
/// </summary>
/// <param name="ClueDistance">How far the suitcase and the hen are from the Heir, in metres.</param>
public sealed record AskSupport(GoodAmount Clothes, GoodAmount Steel, int PerTrip, DefinitionId Nurse, int ClueSeconds, float ClueDistance) : ContestRules
{
    internal override IEnumerable<DefinitionId> Walkers => [Nurse];

    internal override bool CanBeMet(IReadOnlySet<DefinitionId> goods) => goods.Contains(Clothes.Good) && goods.Contains(Steel.Good);

    /// <summary>The first of its parts that is a clue.</summary>
    public const int FirstClue = 2;

    internal override Contest Create() => new AskSupportContest(this);

    internal override void RequireSane(string owner, MatchModeRecord mode) =>
        Require(mode.Events?.Open != null && Clothes.Amount >= 1 && Steel.Amount >= 1 && Clothes.Good != Steel.Good && PerTrip >= 1 && ClueSeconds >= 1 && ClueDistance > 0f, owner);
}

/// <summary>What a clue of an <see cref="AskSupport"/> says to whoever looked at it.</summary>
public enum ClueState
{
    Unread = 0,
    SaysReal = 1,
    SaysFraud = 2,
}

/// <summary>
/// Its parts are the two Goods with what the viewer brought of them, and the three clues with how long the viewer has looked at them and, once that is done, what they say. A Side's score is what it brought, and it said whether it
/// supports them or calls them a fraud.
/// </summary>
internal sealed class AskSupportContest(AskSupport rules) : FieldContest, ITakesDeliveries, ITakesChoices, IHasSpots
{
    /// <summary>What a Side can say. The other is said by bringing everything.</summary>
    public const int Fraud = 0;
    public const int Supports = 1;

    /// <summary>What a clue says to whoever looked at it: its state in the view.</summary>
    public const int Unread = (int)ClueState.Unread;
    public const int SaysReal = (int)ClueState.SaysReal;
    public const int SaysFraud = (int)ClueState.SaysFraud;

    private const int Clues = 3;
    private const int Over = 1;

    private readonly int[] _clothes = new int[(int)SideId.Neutral];
    private readonly int[] _steel = new int[(int)SideId.Neutral];

    /// <summary>For how many ticks each Side looked at each clue.</summary>
    private readonly int[] _looked = new int[(int)SideId.Neutral * Clues];

    /// <summary>In the order in which they had brought everything.</summary>
    private readonly List<SideId> _supporters = [];

    private int LookTicks => rules.ClueSeconds * TickRate.TicksPerSecond;

    public int PerTrip => rules.PerTrip;

    public override bool IsDecided => Phase == Over;

    public override void Open(IEventHost host)
    {
        Vector3 place = host.Places[0];
        Parts.Add(new FieldPart(place, Good: rules.Clothes.Good, Most: rules.Clothes.Amount));
        Parts.Add(new FieldPart(place, Good: rules.Steel.Good, Most: rules.Steel.Amount));

        // On the way across the Map that passes every home alike, one on each side.
        IReadOnlyList<Vector3> way = host.WayAcross(place);
        Vector3 suitcase = AlongFrom(host, place, way[0]);
        Vector3 hen = AlongFrom(host, place, way[^1]);
        Vector3 nurse = host.PlaceWithinReach(host.FairestSettlement ?? hen + (hen - place), place);
        Parts.AddRange([new FieldPart(suitcase), new FieldPart(hen), new FieldPart(nurse)]);
        host.StoryAs<HeirStory>().Arrive(host, place, hen);
        host.SendOut(rules.Nurse, nurse);
    }

    private Vector3 AlongFrom(IEventHost host, Vector3 place, Vector3 end)
    {
        Vector3 way = end - place;
        float length = way.Length();
        return host.PlaceWithinReach(length < 1f ? place : place + (way * SimMath.Min(1f, rules.ClueDistance / length)), place);
    }

    public OrderRejection MayChoose(IEventHost host, SideId side, int choice, Vector3 point) =>
        !IsDecided && choice == Fraud && Of(side).Said < 0 ? OrderRejection.None : OrderRejection.NotAChoiceThere;

    public void Choose(IEventHost host, SideId side, int choice, Vector3 point)
    {
        Set(Of(side) with { Said = Fraud });
        host.StoryAs<HeirStory>().Note(host.Event, StoryDeed.HeirCalledFraud, side);
    }

    public bool Wants(IEventHost host, DefinitionId good) => good == rules.Clothes.Good || good == rules.Steel.Good;

    public int RoomFor(IEventHost host, SideId side, DefinitionId good) =>
        IsDecided || Of(side).Said == Fraud ? 0 : good == rules.Clothes.Good ? rules.Clothes.Amount - _clothes[(int)side] : rules.Steel.Amount - _steel[(int)side];

    public void Take(IEventHost host, SideId side, DefinitionId good, int amount)
    {
        (good == rules.Clothes.Good ? _clothes : _steel)[(int)side] += amount;
        Score(side, amount);
        if (_clothes[(int)side] >= rules.Clothes.Amount && _steel[(int)side] >= rules.Steel.Amount && Of(side).Said != Supports)
        {
            Set(Of(side) with { Said = Supports });
            _supporters.Add(side);
            host.StoryAs<HeirStory>().Note(host.Event, StoryDeed.HeirSupported, side);
        }
    }

    private static int IndexOf(SideId side, int clue) => ((int)side * Clues) + clue;

    private bool HasRead(SideId side, int clue) => _looked[IndexOf(side, clue)] >= LookTicks;

    public OrderRejection MayGoTo(IEventHost host, SideId side, int spot) =>
        spot is < AskSupport.FirstClue or >= AskSupport.FirstClue + Clues || HasRead(side, spot - AskSupport.FirstClue) ? OrderRejection.InvalidOrder : OrderRejection.None;

    public Vector3? PlaceFor(IEventHost host, EventPost post) => HasRead(post.Side, post.Spot - AskSupport.FirstClue) ? null : Parts[post.Spot].Place;

    public override void Tick(IEventHost host)
    {
        for (int clue = 0; clue < Clues; clue++)
        {
            // Two pairs of eyes don't read faster than one.
            foreach (SideId side in host.PostsAt(AskSupport.FirstClue + clue).Where(post => post.IsThere).Select(post => post.Side).Distinct())
            {
                _looked[IndexOf(side, clue)] = SimMath.Min(LookTicks, _looked[IndexOf(side, clue)] + 1);
            }
        }

        if (host.Sides.All(side => host.IsOut(side) || Of(side).Said >= 0))
        {
            Close(host);
        }
    }

    public override void Leave(IEventHost host, SideId side)
    {
        if (host.IsOut(side))
        {
            _supporters.Remove(side);
            Sides.RemoveAll(each => each.Side == side);
        }
    }

    public override void Close(IEventHost host)
    {
        if (IsDecided)
        {
            return;
        }

        // Who didn't bring everything gave no support, and what they brought lies there again.
        int clothes = _clothes.Sum();
        int steel = _steel.Sum();
        GoodAmount[] left = [.. new[] { rules.Clothes with { Amount = clothes - (_supporters.Count * rules.Clothes.Amount) }, rules.Steel with { Amount = steel - (_supporters.Count * rules.Steel.Amount) } }.Where(each => each.Amount > 0)];
        if (left.Length > 0)
        {
            host.Lay([.. left], Parts[0].Place);
        }

        int there = host.Sides.Count(side => !host.IsOut(side));
        host.StoryAs<HeirStory>().Decide(host, _supporters, [.. Sides.Where(side => side.Said == Fraud).Select(side => side.Side)], _supporters.Count > 0 && _supporters.Count * 2 >= there, [rules.Clothes, rules.Steel]);
        Begin(host, Over);
    }

    public override ContestResult Result(IEventHost host) => new(ContestResult.Rank(host, Sides.Where(side => side.Said == Supports).ToDictionary(side => side.Side, side => side.Score)));

    /// <summary>What a clue says goes to nobody but the Side that looked: a Spectator might talk, and what everybody is told at the Close is the same as that.</summary>
    public override ContestView View(IEventHost host, SideId? seat)
    {
        var view = (FieldView)base.View(host, seat);
        if (seat is not SideId side)
        {
            return view;
        }

        FieldPart[] parts = [.. view.Parts];
        parts[0] = parts[0] with { Count = _clothes[(int)side] };
        parts[1] = parts[1] with { Count = _steel[(int)side] };
        for (int clue = 0; clue < Clues; clue++)
        {
            parts[AskSupport.FirstClue + clue] = parts[AskSupport.FirstClue + clue] with
            {
                State = !HasRead(side, clue) ? Unread : host.StoryAs<HeirStory>().SaysReal(clue) ? SaysReal : SaysFraud,
                Count = _looked[IndexOf(side, clue)] / TickRate.TicksPerSecond,
                Most = rules.ClueSeconds,
            };
        }

        return view with { Parts = [.. parts] };
    }

    protected override void WalkMore(IStateWalker walker)
    {
        for (int i = 0; i < _clothes.Length; i++)
        {
            walker.Walk(ref _clothes[i]);
            walker.Walk(ref _steel[i]);
        }

        for (int i = 0; i < _looked.Length; i++)
        {
            walker.Walk(ref _looked[i]);
        }

        Story.WalkSides(walker, _supporters);
    }
}
