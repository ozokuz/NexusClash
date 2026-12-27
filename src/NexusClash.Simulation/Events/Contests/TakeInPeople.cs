using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Peoples;

namespace NexusClash.Simulation.Events.Contests;

/// <summary>
/// <paramref name="Count"/> people camp here and ask everybody to take some in. A Side says in public how many, and may only raise that. For each it brings <paramref name="Clothes"/> and <paramref name="Food"/> to the camp, and
/// has a free bed at the Close. Whoever has both arrives: 1 Renown for every <paramref name="PeoplePerRenown"/>, a <paramref name="Gift"/> from each on the ground before the HQ, and the next arrival at each home at once. For
/// those who were promised a place and have none the Side loses <paramref name="BrokenTimes"/> times what they would have brought.
/// </summary>
/// <param name="Folk">Who walks about in the camp; it is no more than a sight.</param>
/// <param name="FolkCount">How many of them.</param>
/// <param name="CampRadius">How far from its middle they go, in metres.</param>
public sealed record TakeInPeople(
    int Count, int PeoplePerRenown, int BrokenTimes, GoodAmount Clothes, GoodAmount Food, int PerTrip, GoodAmount Gift, ValueList<DefinitionId> Folk, int FolkCount, float CampRadius) : ContestRules
{
    /// <summary>What the Host makes of its prize, in thousandths: it is counted out only once it is known how much it is.</summary>
    public int PrizePerMille { get; init; } = 1000;

    internal override IEnumerable<DefinitionId> Walkers => Folk;

    internal override IEnumerable<GoodAmount> Goods => [Gift];

    internal override bool CanBeMet(IReadOnlySet<DefinitionId> goods) => goods.Contains(Clothes.Good) && goods.Contains(Food.Good);

    internal override Contest Create() => new TakeInPeopleContest(this);

    internal override ContestRules WithPrize(int perMille) => this with { PrizePerMille = perMille };

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(
        mode.Events?.Open != null && Count >= 1 && PeoplePerRenown >= 1 && BrokenTimes >= 0 && Clothes.Amount >= 1 && Food.Amount >= 1 && Clothes.Good != Food.Good && PerTrip >= 1 && Gift.Amount >= 0
        && FolkCount >= 0 && (FolkCount == 0 || Folk.Count > 0) && CampRadius > 0f, owner);
}

/// <summary>Its parts are the camp, with those who have a promise of all, and the two Goods, with what was brought of what the promises need. A Side said how many it takes, and its score is how many of those have what they need.</summary>
internal sealed class TakeInPeopleContest(TakeInPeople rules) : FieldContest, ITakesDeliveries, ITakesChoices
{
    private const int WentOn = 1;

    /// <summary>How far before an HQ the gifts lie, in metres.</summary>
    private const float BeforeHq = 5f;

    /// <summary>What each Side brought of the two Goods, by its number.</summary>
    private readonly int[] _clothes = new int[(int)SideId.Neutral];
    private readonly int[] _food = new int[(int)SideId.Neutral];

    public int PerTrip => rules.PerTrip;

    public override void Open(IEventHost host)
    {
        Vector3 place = host.Places[0];
        Parts.Add(new FieldPart(place, Most: rules.Count));
        Parts.Add(new FieldPart(place));
        Parts.Add(new FieldPart(place));
        for (int i = 0; i < rules.FolkCount; i++)
        {
            float turn = (float)(i * 2f * SimMath.Pi / rules.FolkCount);
            Vector3 spot = place + (new Vector3((float)SimMath.Cos(turn), 0f, (float)SimMath.Sin(turn)) * rules.CampRadius);
            host.Direct(host.SendOut(rules.Folk[i % rules.Folk.Count], spot), NeutralGoal.Wander(rules.CampRadius, 4f, place));
        }
    }

    private int PromisedBy(SideId side) => SimMath.Max(0, Of(side).Said);

    private int Promised => Sides.Sum(side => PromisedBy(side.Side));

    public OrderRejection MayChoose(IEventHost host, SideId side, int choice, Vector3 point) =>
        choice > PromisedBy(side) && choice - PromisedBy(side) <= rules.Count - Promised ? OrderRejection.None : OrderRejection.NotAChoiceThere;

    public void Choose(IEventHost host, SideId side, int choice, Vector3 point)
    {
        Set(Of(side) with { Said = choice });
        Count();
    }

    public bool Wants(IEventHost host, DefinitionId good) => good == rules.Clothes.Good || good == rules.Food.Good;

    public int RoomFor(IEventHost host, SideId side, DefinitionId good) =>
        good == rules.Clothes.Good ? (PromisedBy(side) * rules.Clothes.Amount) - _clothes[(int)side] : (PromisedBy(side) * rules.Food.Amount) - _food[(int)side];

    public void Take(IEventHost host, SideId side, DefinitionId good, int amount)
    {
        (good == rules.Clothes.Good ? _clothes : _food)[(int)side] += amount;
        Set(Of(side) with { Score = SimMath.Min(_clothes[(int)side] / rules.Clothes.Amount, _food[(int)side] / rules.Food.Amount) });
        Count();
    }

    /// <summary>Nobody goes to a Side that is out: others may take in those it promised a place.</summary>
    public override void Leave(IEventHost host, SideId side)
    {
        if (host.IsOut(side) && PromisedBy(side) > 0)
        {
            Set(Of(side) with { Score = 0, Said = 0 });
            Count();
        }
    }

    private void Count()
    {
        Parts[0] = Parts[0] with { Count = Promised };
        Parts[1] = Parts[1] with { Good = rules.Clothes.Good, Count = _clothes.Sum(), Most = Promised * rules.Clothes.Amount };
        Parts[2] = Parts[2] with { Good = rules.Food.Good, Count = _food.Sum(), Most = Promised * rules.Food.Amount };
    }

    public override void Close(IEventHost host)
    {
        Begin(host, WentOn);
        foreach (FieldSide side in Sides.Where(side => side.Said > 0 && !host.IsOut(side.Side)).ToArray())
        {
            int arrive = SimMath.Min(side.Score, host.FreeBedsOf(side.Side));
            int missing = side.Said - arrive;
            Set(side with { Score = arrive });
            int broken = Prize.Of((missing + rules.PeoplePerRenown - 1) / rules.PeoplePerRenown, rules.PrizePerMille);
            Honour(host, side.Side, Prize.Of(arrive / rules.PeoplePerRenown, rules.PrizePerMille) - (rules.BrokenTimes * broken));
            if (missing > 0)
            {
                host.NoteOffence(side.Side, OffenceKind.BrokePromise);
            }

            if (arrive > 0)
            {
                host.HurryArrivals(side.Side);
                if (rules.Gift.Amount > 0 && host.HomeOf(side.Side) is Vector3 home)
                {
                    host.Lay([rules.Gift with { Amount = Prize.Of(rules.Gift.Amount * arrive, rules.PrizePerMille) }], host.OpenPlaceNear(home + new Vector3(0f, 0f, BeforeHq)));
                }
            }
        }
    }

    /// <summary>Whoever promised anything has answered them, also one that kept nothing of it.</summary>
    public override ContestResult Result(IEventHost host) => new(ContestResult.Rank(host, Sides.Where(side => side.Said > 0).ToDictionary(side => side.Side, side => SimMath.Max(1, side.Score))));

    protected override void WalkMore(IStateWalker walker)
    {
        for (int i = 0; i < _clothes.Length; i++)
        {
            walker.Walk(ref _clothes[i]);
            walker.Walk(ref _food[i]);
        }
    }
}
